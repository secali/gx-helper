using GHelper.Ally;
using GHelper.Gpu;
using GHelper.Helpers;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GHelper.Mode
{
    public static class PowerOptimizer
    {
        private const int TickIntervalMs = 2000;
        private const int MaxOvershootRecoveries = 30;
        private static readonly int[] CooldownSeconds = [60, 180, 600];

        private static readonly HashSet<string> _transientOverlayProcesses = new(StringComparer.OrdinalIgnoreCase)
        {
            "", "GHelper", "GameBar", "XboxGameBarWidgets"
        };

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

        private static System.Timers.Timer? _timer;
        private static int _inTick;

        private static IntPtr _lastFgHwnd;
        private static string _lastFgName = "";

        // Anti-overshoot state
        private static int _overshootTicks;
        private static int _severeTicks;
        private static int _recoverCleanTicks;
        private static int _stage; // 0 = rewrite, 1 = nudge
        private static int _cooldownIndex;
        private static long _cooldownUntilMs;
        private static long _verifyAfterMs;

        // Per-game profile state
        private static int _nonProfileTicks;
        private static string _activeProfileProcess = "";
        private static BaselineSnapshot? _baseline;

        public static string ActiveGameProfile => _activeProfileProcess;
        public static int OvershootRecoveries { get; private set; }
        public static string LastOvershootEvent { get; private set; } = "";
        public static int LastMeasuredPowerW { get; private set; }

        // VRAM Auto watchdog state
        private static int _vramTickCounter;
        private static string _lastTrimmedGame = "";
        private static long _lastGameTrimMs;
        private static long _lastCommitTrimMs;

        public static int VramTrimCount { get; private set; }
        public static long VramLastFreedMb { get; private set; }
        public static string LastVramEvent { get; private set; } = "";

        private sealed class BaselineSnapshot
        {
            public int TdpTotal;
            public int TdpSlow;
            public int TdpFast;
            public int AutoApplyPower;
            public int FpsLimit;
            public int CpuMaxMhz;
            public int CpuBoost;
            public ControllerMode ControllerMode;
        }

        public static void Start()
        {
            if (_timer is not null) return;
            TuningConfig.OnChanged -= OnTuningChanged;
            TuningConfig.OnChanged += OnTuningChanged;

            _timer = new System.Timers.Timer(TickIntervalMs) { AutoReset = true };
            _timer.Elapsed += (_, _) => OnTick();
            _timer.Start();
            Logger.WriteLine("PowerOptimizer started");
        }

        public static void Stop()
        {
            TuningConfig.OnChanged -= OnTuningChanged;
            _timer?.Stop();
            _timer?.Dispose();
            _timer = null;

            if (!string.IsNullOrEmpty(_activeProfileProcess))
            {
                try { RestoreBaseline(); } catch { }
            }
        }

        private static void OnTuningChanged()
        {
            if (string.IsNullOrEmpty(_activeProfileProcess)) return;
            var cfg = TuningConfig.Current;
            if (!cfg.Optimizer.GameProfilesEnabled || !cfg.GameProfiles.TryGetValue(_activeProfileProcess, out var prof))
            {
                RestoreBaseline();
                return;
            }
            ApplyGameProfile(_activeProfileProcess, prof);
        }

        public static string GetForegroundProcessName()
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return "";
            if (hwnd == _lastFgHwnd) return _lastFgName;

            string name = "";
            try
            {
                GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid != 0)
                {
                    using var proc = Process.GetProcessById((int)pid);
                    name = proc.ProcessName;
                }
            }
            catch { }

            _lastFgHwnd = hwnd;
            _lastFgName = name;
            return name;
        }

        private static void OnTick()
        {
            if (Interlocked.Exchange(ref _inTick, 1) == 1) return;
            try
            {
                CheckGameProfiles();
                CheckAntiOvershoot();
                CheckVramWatchdog();
            }
            catch (Exception ex)
            {
                Logger.WriteLine($"PowerOptimizer tick error: {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref _inTick, 0);
            }
        }

        private static void RunOnUi(Action action)
        {
            var form = Program.settingsForm;
            if (form is not null && form.IsHandleCreated && !form.IsDisposed && form.InvokeRequired)
                form.Invoke(action);
            else
                action();
        }

        private static void CheckGameProfiles()
        {
            var cfg = TuningConfig.Current;
            if (!cfg.Optimizer.GameProfilesEnabled || cfg.GameProfiles.Count == 0)
            {
                if (!string.IsNullOrEmpty(_activeProfileProcess))
                    RestoreBaseline();
                return;
            }

            string fg = GetForegroundProcessName();
            if (_transientOverlayProcesses.Contains(fg)) return;

            if (cfg.GameProfiles.TryGetValue(fg, out var profile))
            {
                _nonProfileTicks = 0;
                if (!string.Equals(_activeProfileProcess, fg, StringComparison.OrdinalIgnoreCase))
                {
                    if (string.IsNullOrEmpty(_activeProfileProcess))
                        CaptureBaseline();
                    _activeProfileProcess = fg;
                    ApplyGameProfile(fg, profile);
                }
            }
            else if (!string.IsNullOrEmpty(_activeProfileProcess))
            {
                _nonProfileTicks++;
                if (_nonProfileTicks >= 2)
                {
                    _nonProfileTicks = 0;
                    RestoreBaseline();
                }
            }
        }

        private static void CaptureBaseline()
        {
            _baseline = new BaselineSnapshot
            {
                TdpTotal = AppConfig.GetMode("limit_total"),
                TdpSlow = AppConfig.GetMode("limit_slow"),
                TdpFast = AppConfig.GetMode("limit_fast"),
                AutoApplyPower = AppConfig.GetMode("auto_apply_power"),
                FpsLimit = AutoTDPControl.CurrentFPSLimit,
                CpuMaxMhz = PowerNative.GetCPUMaxFreq(),
                CpuBoost = PowerNative.GetCPUBoost(),
                ControllerMode = AllyControl.CurrentMode
            };
        }

        private static void ApplyGameProfile(string procName, GameProfile p)
        {
            Logger.WriteLine($"Applying game profile for {procName}");

            if (p.TdpTotal.HasValue)
            {
                int total = Math.Clamp(p.TdpTotal.Value, AsusACPI.MinTotal, AsusACPI.MaxTotal);
                int slow = Math.Clamp(p.TdpSlow ?? total, AsusACPI.MinTotal, AsusACPI.MaxTotal);
                int fast = Math.Clamp(p.TdpFast ?? slow, AsusACPI.MinTotal, AsusACPI.MaxTotal);
                AppConfig.SetMode("limit_total", total);
                AppConfig.SetMode("limit_slow", slow);
                AppConfig.SetMode("limit_fast", fast);
                AppConfig.SetMode("auto_apply_power", 1);
                RunOnUi(() => Program.modeControl.SetPower());
            }

            if (p.FpsLimit.HasValue)
                RunOnUi(() => Program.settingsForm.autoTDPControl.SetFPSLimit(p.FpsLimit.Value));

            if (p.CpuMaxMhz.HasValue)
                PowerNative.SetCPUMaxFreq(p.CpuMaxMhz.Value);

            if (p.CpuBoost.HasValue)
                PowerNative.SetCPUBoost(p.CpuBoost.Value);

            if (!string.IsNullOrWhiteSpace(p.ControllerMode) && Enum.TryParse<ControllerMode>(p.ControllerMode, true, out var cm))
                RunOnUi(() => Program.settingsForm.allyControl.SetControllerMode(cm));
        }

        private static void RestoreBaseline()
        {
            string prev = _activeProfileProcess;
            _activeProfileProcess = "";
            var b = _baseline;
            _baseline = null;
            if (b is null) return;

            Logger.WriteLine($"Restoring baseline after {prev}");

            if (b.TdpTotal > 0) AppConfig.SetMode("limit_total", b.TdpTotal); else AppConfig.RemoveMode("limit_total");
            if (b.TdpSlow > 0) AppConfig.SetMode("limit_slow", b.TdpSlow); else AppConfig.RemoveMode("limit_slow");
            if (b.TdpFast > 0) AppConfig.SetMode("limit_fast", b.TdpFast); else AppConfig.RemoveMode("limit_fast");
            if (b.AutoApplyPower >= 0) AppConfig.SetMode("auto_apply_power", b.AutoApplyPower);

            RunOnUi(() =>
            {
                Program.modeControl.SetPerformanceMode();
                Program.settingsForm.autoTDPControl.SetFPSLimit(b.FpsLimit);
                Program.settingsForm.allyControl.SetControllerMode(b.ControllerMode);
            });

            PowerNative.SetCPUMaxFreq(b.CpuMaxMhz);
            if (b.CpuBoost >= 0) PowerNative.SetCPUBoost(b.CpuBoost);
        }

        private static void CheckAntiOvershoot()
        {
            var cfg = TuningConfig.Current.Optimizer;
            if (!cfg.AntiOvershootEnabled || AutoTDPControl.IsActive || !AppConfig.IsApplyPower())
            {
                ResetOvershootState();
                return;
            }

            int target = AppConfig.GetMode("limit_total");
            if (target < 10)
            {
                ResetOvershootState();
                return;
            }

            int power = AutoTDPControl.amdControl.GetiGpuPower();
            LastMeasuredPowerW = power;
            if (power <= 0)
            {
                _overshootTicks = 0;
                _severeTicks = 0;
                return;
            }

            double threshold = target + Math.Max(cfg.OvershootMarginW, target * cfg.OvershootMarginRatio);
            double severeThreshold = target * cfg.OvershootSevereRatio;

            if (power <= threshold)
            {
                _overshootTicks = 0;
                _severeTicks = 0;
                if (_stage > 0 || _cooldownIndex > 0)
                {
                    _recoverCleanTicks++;
                    if (_recoverCleanTicks >= 2)
                    {
                        _stage = 0;
                        _cooldownIndex = 0;
                        _recoverCleanTicks = 0;
                    }
                }
                return;
            }

            _recoverCleanTicks = 0;
            _overshootTicks++;
            if (power >= severeThreshold) _severeTicks++;
            else _severeTicks = 0;

            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (nowMs < _cooldownUntilMs || nowMs < _verifyAfterMs) return;
            if (OvershootRecoveries >= MaxOvershootRecoveries) return;

            bool sustained = (_overshootTicks * 2 >= cfg.OvershootSustainS) || (_severeTicks * 2 >= cfg.OvershootSevereSustainS);
            if (!sustained) return;

            int slow = Math.Clamp(AppConfig.GetMode("limit_slow", target), AsusACPI.MinTotal, AsusACPI.MaxTotal);
            int fast = Math.Clamp(AppConfig.GetMode("limit_fast", slow), AsusACPI.MinTotal, AsusACPI.MaxTotal);

            if (_stage == 0)
            {
                Program.acpi.DeviceSet(AsusACPI.PPT_APUA3, target, "Overshoot rewrite A3");
                Program.acpi.DeviceSet(AsusACPI.PPT_APUA0, slow, "Overshoot rewrite A0");
                if (Program.acpi.IsSupported(AsusACPI.PPT_APUC1))
                    Program.acpi.DeviceSet(AsusACPI.PPT_APUC1, fast, "Overshoot rewrite C1");

                _stage = 1;
                _verifyAfterMs = nowMs + 10_000;
                OvershootRecoveries++;
                LastOvershootEvent = $"{DateTime.Now:HH:mm:ss} rewrite ({power}W > {target}W)";
                Logger.WriteLine($"TDP Anti-Overshoot: {LastOvershootEvent}");
            }
            else
            {
                int nudge = Math.Max(AsusACPI.MinTotal, target - 1);
                Program.acpi.DeviceSet(AsusACPI.PPT_APUA3, nudge, "Overshoot nudge A3");
                Program.acpi.DeviceSet(AsusACPI.PPT_APUA3, target, "Overshoot restore A3");
                Program.acpi.DeviceSet(AsusACPI.PPT_APUA0, slow, "Overshoot restore A0");
                if (Program.acpi.IsSupported(AsusACPI.PPT_APUC1))
                    Program.acpi.DeviceSet(AsusACPI.PPT_APUC1, fast, "Overshoot restore C1");

                int cdSec = CooldownSeconds[Math.Min(_cooldownIndex, CooldownSeconds.Length - 1)];
                _cooldownUntilMs = nowMs + cdSec * 1000L;
                _cooldownIndex = Math.Min(_cooldownIndex + 1, CooldownSeconds.Length - 1);
                _overshootTicks = 0;
                _severeTicks = 0;
                OvershootRecoveries++;
                LastOvershootEvent = $"{DateTime.Now:HH:mm:ss} nudge ({power}W > {target}W, cooldown {cdSec}s)";
                Logger.WriteLine($"TDP Anti-Overshoot: {LastOvershootEvent}");
            }
        }

        private static void ResetOvershootState()
        {
            _overshootTicks = 0;
            _severeTicks = 0;
            _recoverCleanTicks = 0;
            _stage = 0;
            _cooldownIndex = 0;
        }

        private static void CheckVramWatchdog()
        {
            var cfg = TuningConfig.Current.VramAuto;
            if (!cfg.Enabled) return;

            _vramTickCounter++;
            if (_vramTickCounter < 3) return; // ~6 seconds
            _vramTickCounter = 0;

            var snap = VramDiagnostics.Capture();
            if (cfg.OnlyInAutoMode && !snap.IsAutoVram) return;

            long nowMs = Environment.TickCount64;
            string fg = GetForegroundProcessName();

            // 1. Emergency trim on high commit
            if (snap.CommitUsedPct >= cfg.CommitThresholdPct && nowMs - _lastCommitTrimMs >= 120_000)
            {
                _lastCommitTrimMs = nowMs;
                var (count, freedMb) = VramDiagnostics.TrimBackgroundProcesses(cfg.BackgroundWhitelist, fg);
                VramTrimCount++;
                VramLastFreedMb = freedMb;
                LastVramEvent = $"{DateTime.Now:HH:mm:ss} commit {snap.CommitUsedPct}% → -{freedMb} MB ({count} apps)";
                Logger.WriteLine($"VRAM Watchdog: {LastVramEvent}");

                if (cfg.ToastOnHighCommit)
                    RunOnUi(() => Program.toast?.RunToast($"Commit {snap.CommitUsedPct}% · Liberados {freedMb} MB", ToastIcon.Battery));
                return;
            }

            // 2. Trim background apps when a game starts
            if (!cfg.TrimOnGameStart || string.IsNullOrEmpty(fg) || _transientOverlayProcesses.Contains(fg))
                return;

            if (string.Equals(fg, _lastTrimmedGame, StringComparison.OrdinalIgnoreCase))
                return;

            bool isGame = !string.IsNullOrEmpty(_activeProfileProcess) &&
                          string.Equals(_activeProfileProcess, fg, StringComparison.OrdinalIgnoreCase);

            if (!isGame)
            {
                int gpuUse = (HardwareControl.GpuControl as GHelper.Gpu.AMD.AmdGpuControl)?.GetiGpuUse()
                             ?? HardwareControl.GpuControl?.GetGpuUse()
                             ?? 0;
                if (gpuUse >= 25 &&
                    !string.Equals(fg, "explorer", StringComparison.OrdinalIgnoreCase) &&
                    !cfg.BackgroundWhitelist.Contains(fg, StringComparer.OrdinalIgnoreCase))
                {
                    isGame = true;
                }
            }

            if (isGame && nowMs - _lastGameTrimMs >= 60_000)
            {
                _lastTrimmedGame = fg;
                _lastGameTrimMs = nowMs;
                var (count, freedMb) = VramDiagnostics.TrimBackgroundProcesses(cfg.BackgroundWhitelist, fg);
                if (count > 0)
                {
                    VramTrimCount++;
                    VramLastFreedMb = freedMb;
                    LastVramEvent = $"{DateTime.Now:HH:mm:ss} inicio {fg} → -{freedMb} MB ({count} apps)";
                    Logger.WriteLine($"VRAM Watchdog: {LastVramEvent}");
                }
            }
        }
    }
}
