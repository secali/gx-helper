using GHelper.Gpu.AMD;
using GHelper.Helpers;

namespace GHelper.Mode
{
    public class AutoTDPControl
    {
        public static AmdGpuControl amdControl = new AmdGpuControl();

        static System.Timers.Timer timer = default!;

        static bool isAlly = AppConfig.IsAlly();
        static bool isXboxAlly = AppConfig.IsXboxAlly();
        public static bool isAutoTDP = AppConfig.IsAutoTDP();

        SettingsForm settings;

        static int tdpCurrent = -1;
        static bool autoTDP = false;
        static int fpsLimit = -1;

        static int _upCount = 0;
        static int _downCount = 0;
        static int _stableSampleTicks = 0;
        static string _lastLearnedProcess = "";

        public static bool IsActive => autoTDP;
        public static int CurrentFPSLimit => fpsLimit;
        public static int CurrentTDP => tdpCurrent;

        public AutoTDPControl(SettingsForm settingsForm)
        {
            settings = settingsForm;

            if (timer is null)
            {
                timer = new System.Timers.Timer(300);
                timer.Elapsed += Timer_Elapsed;
            }
        }

        public void Init()
        {
            if (!isAutoTDP) return;

            settings.VisualiseAutoTDPPanel();

            fpsLimit = amdControl.GetFPSLimit();
            settings.VisualiseFPSLimit(fpsLimit);
        }

        private int GetMaxTDP()
        {
            int tdp = AppConfig.GetMode("limit_total");
            if (tdp > 0) return tdp;

            switch (Modes.GetCurrentBase())
            {
                case 1:
                    return isXboxAlly ? 35 : isAlly ? 25 : 90;
                case 2:
                    return isXboxAlly ? 13 : isAlly ? 10 : 30;
                default:
                    return isXboxAlly ? 17 : isAlly ? 15 : 40;
            }
        }

        private int GetTDP()
        {
            if (tdpCurrent < 0) tdpCurrent = GetMaxTDP();
            return tdpCurrent;
        }

        private void SetTDP(int tdp, string log)
        {
            int minTdp = Math.Max(5, TuningConfig.Current.AutoTdp.MinTdp);
            if (tdp < minTdp) tdp = minTdp;

            int max = GetMaxTDP();
            if (tdp > max) tdp = max;

            if (tdp == tdpCurrent) return;
            if (!autoTDP) return;

            Program.acpi.DeviceSet(AsusACPI.PPT_APUA0, tdp, log);
            Program.acpi.DeviceSet(AsusACPI.PPT_APUA3, tdp, null);
            Program.acpi.DeviceSet(AsusACPI.PPT_APUC1, tdp, null);

            tdpCurrent = tdp;
        }

        private void Timer_Elapsed(object? sender, System.Timers.ElapsedEventArgs e)
        {
            if (!autoTDP || fpsLimit <= 0 || fpsLimit > 120) return;

            var cfg = TuningConfig.Current.AutoTdp;
            float fps = amdControl.GetFPS();
            int power = amdControl.GetiGpuPower();

            if (fps <= Math.Min(fpsLimit * 0.9, fpsLimit - 4)) _upCount++;
            else _upCount = 0;

            if (fps >= Math.Min(fpsLimit * 0.95, fpsLimit - 2))
            {
                _downCount++;
                _stableSampleTicks++;
            }
            else
            {
                _downCount = 0;
                _stableSampleTicks = 0;
            }

            string fgProc = PowerOptimizer.GetForegroundProcessName();
            if (TuningConfig.Current.Optimizer.AutoTdpLearningEnabled && !string.IsNullOrEmpty(fgProc) && fgProc != _lastLearnedProcess)
            {
                _lastLearnedProcess = fgProc;
                _stableSampleTicks = 0;
                int? learned = AutoTdpLearning.GetLearnedTdp(fgProc);
                if (learned.HasValue) SetTDP(learned.Value, $"AutoTDP-Learn [{fgProc}]");
            }

            var tdp = GetTDP();
            if (_upCount >= Math.Max(1, cfg.UpTicks))
            {
                _downCount = 0;
                _upCount = 0;
                _stableSampleTicks = 0;
                int step = cfg.StepWatts > 0 ? cfg.StepWatts : Math.Max(1, GetMaxTDP() / 30);
                SetTDP(tdp + step, $"AutoTDP+ [{power}]{fps}");
            }

            if (_downCount >= Math.Max(1, cfg.DownTicks) && power < tdp)
            {
                _upCount = 0;
                _downCount--;
                SetTDP(tdp - 1, $"AutoTDP- [{power}]{fps}");
            }

            if (TuningConfig.Current.Optimizer.AutoTdpLearningEnabled && _stableSampleTicks >= 20 && tdpCurrent > 0)
            {
                _stableSampleTicks = 0;
                AutoTdpLearning.RecordSample(fgProc, tdpCurrent);
            }
        }

        public void ToggleAutoTDP()
        {
            autoTDP = !autoTDP;
            tdpCurrent = -1;
            _stableSampleTicks = 0;
            _lastLearnedProcess = "";

            if (autoTDP)
            {
                if (TuningConfig.Current.Optimizer.AutoTdpLearningEnabled)
                {
                    string fgProc = PowerOptimizer.GetForegroundProcessName();
                    _lastLearnedProcess = fgProc;
                    int? learned = AutoTdpLearning.GetLearnedTdp(fgProc);
                    if (learned.HasValue) SetTDP(learned.Value, $"AutoTDP-Learn [{fgProc}]");
                }
                if (!isAlly) amdControl.StartFPS();
                timer.Start();
            }
            else
            {
                timer.Stop();
                if (!isAlly) amdControl.StopFPS();
                Program.modeControl.SetPerformanceMode();
            }

            settings.VisualiseAutoTDP(autoTDP);
        }

        public int SetFPSLimit(int limit)
        {
            fpsLimit = (limit <= 0 || limit > 120) ? -1 : limit;
            int result = (fpsLimit > 0) ? amdControl.SetFPSLimit(fpsLimit) : amdControl.ResetFPSLimit();
            Logger.WriteLine($"FPS Limit {fpsLimit}: {result}");
            settings.VisualiseFPSLimit(fpsLimit);
            return result;
        }

        public void ToggleFPSLimit(bool toast = false)
        {
            switch (fpsLimit)
            {
                case 30:
                    fpsLimit = 40;
                    break;
                case 40:
                    fpsLimit = 45;
                    break;
                case 45:
                    fpsLimit = 50;
                    break;
                case 50:
                    fpsLimit = 60;
                    break;
                case 60:
                    fpsLimit = 75;
                    break;
                case 75:
                    fpsLimit = 90;
                    break;
                case 90:
                    fpsLimit = 120;
                    break;
                case 120:
                    fpsLimit = -1;
                    break;
                default:
                    fpsLimit = 30;
                    break;
            }

            int result = (fpsLimit > 0) ? amdControl.SetFPSLimit(fpsLimit) : amdControl.ResetFPSLimit();
            Logger.WriteLine($"FPS Limit {fpsLimit}: {result}");

            settings.VisualiseFPSLimit(fpsLimit);
            if (toast) Program.toast.RunToast("Límite FPS: " + ((fpsLimit > 0 && fpsLimit <= 120) ? fpsLimit : "No"));
        }
    }
}
