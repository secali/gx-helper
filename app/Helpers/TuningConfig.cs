using System.Text.Json;
using System.Text.Json.Serialization;

namespace GHelper.Helpers
{
    public sealed class TuningData
    {
        [JsonPropertyName("api")]
        public ApiSettings Api { get; set; } = new();

        [JsonPropertyName("ally_auto")]
        public AllyAutoSettings AllyAuto { get; set; } = new();

        [JsonPropertyName("aura")]
        public AuraSettings Aura { get; set; } = new();

        [JsonPropertyName("ui")]
        public UiSettings Ui { get; set; } = new();

        [JsonPropertyName("auto_tdp")]
        public AutoTdpSettings AutoTdp { get; set; } = new();

        [JsonPropertyName("optimizer")]
        public OptimizerSettings Optimizer { get; set; } = new();

        [JsonPropertyName("vram_auto")]
        public VramAutoSettings VramAuto { get; set; } = new();

        [JsonPropertyName("game_profiles")]
        public Dictionary<string, GameProfile> GameProfiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class ApiSettings
    {
        [JsonPropertyName("enabled")]
        public bool Enabled { get; set; } = true;

        [JsonPropertyName("port")]
        public int Port { get; set; } = 48484;

        [JsonPropertyName("enable_mcp")]
        public bool EnableMcp { get; set; } = true;

        [JsonPropertyName("allow_raw_hid")]
        public bool AllowRawHid { get; set; } = false;

        [JsonPropertyName("token")]
        public string Token { get; set; } = "";
    }

    public sealed class AllyAutoSettings
    {
        [JsonPropertyName("enable_fse_detection")]
        public bool EnableFseDetection { get; set; } = true;

        [JsonPropertyName("gamepad_apps")]
        public List<string> GamepadApps { get; set; } =
        [
            "XboxPcApp",
            "XboxPcAppFT",
            "Playnite.FullscreenApp"
        ];

        [JsonPropertyName("enter_gpu_usage")]
        public int EnterGpuUsage { get; set; } = 15;

        [JsonPropertyName("stay_gpu_usage")]
        public int StayGpuUsage { get; set; } = 5;

        [JsonPropertyName("ticks_to_gamepad")]
        public int TicksToGamepad { get; set; } = 3;

        [JsonPropertyName("ticks_to_mouse")]
        public int TicksToMouse { get; set; } = 10;
    }

    public sealed class AuraSettings
    {
        // "default", "post_apply", "write_5d", "feature_5a", "both_5a_5d"
        [JsonPropertyName("ally_brightness_mode")]
        public string AllyBrightnessMode { get; set; } = "default";
    }

    public sealed class UiSettings
    {
        [JsonPropertyName("no_activate_window")]
        public bool NoActivateWindow { get; set; } = false;

        [JsonPropertyName("ally_nav_enabled")]
        public bool AllyNavEnabled { get; set; } = true;

        [JsonPropertyName("ally_nav_dock_fullscreen")]
        public bool AllyNavDockFullscreen { get; set; } = false;

        [JsonPropertyName("theme_preset")]
        public string ThemePreset { get; set; } = "violet";
    }

    public sealed class AutoTdpSettings
    {
        [JsonPropertyName("min_tdp")]
        public int MinTdp { get; set; } = 6;

        [JsonPropertyName("up_ticks")]
        public int UpTicks { get; set; } = 1;

        [JsonPropertyName("down_ticks")]
        public int DownTicks { get; set; } = 8;

        [JsonPropertyName("step_watts")]
        public int StepWatts { get; set; } = 0;
    }

    public sealed class OptimizerSettings
    {
        [JsonPropertyName("anti_overshoot_enabled")]
        public bool AntiOvershootEnabled { get; set; } = true;

        [JsonPropertyName("overshoot_margin_w")]
        public double OvershootMarginW { get; set; } = 3.0;

        [JsonPropertyName("overshoot_margin_ratio")]
        public double OvershootMarginRatio { get; set; } = 0.10;

        [JsonPropertyName("overshoot_sustain_s")]
        public int OvershootSustainS { get; set; } = 20;

        [JsonPropertyName("overshoot_severe_ratio")]
        public double OvershootSevereRatio { get; set; } = 1.5;

        [JsonPropertyName("overshoot_severe_sustain_s")]
        public int OvershootSevereSustainS { get; set; } = 6;

        [JsonPropertyName("autotdp_learning_enabled")]
        public bool AutoTdpLearningEnabled { get; set; } = true;

        [JsonPropertyName("game_profiles_enabled")]
        public bool GameProfilesEnabled { get; set; } = true;
    }

    public sealed class VramAutoSettings
    {
        [JsonPropertyName("enabled")]
        public bool Enabled { get; set; } = true;

        [JsonPropertyName("only_in_auto_mode")]
        public bool OnlyInAutoMode { get; set; } = true;

        [JsonPropertyName("trim_on_game_start")]
        public bool TrimOnGameStart { get; set; } = true;

        [JsonPropertyName("toast_on_high_commit")]
        public bool ToastOnHighCommit { get; set; } = true;

        [JsonPropertyName("commit_threshold_pct")]
        public int CommitThresholdPct { get; set; } = 90;

        [JsonPropertyName("auto_pagefile_enabled")]
        public bool AutoPagefileEnabled { get; set; } = false;

        [JsonPropertyName("background_whitelist")]
        public List<string> BackgroundWhitelist { get; set; } =
        [
            "chrome",
            "msedge",
            "firefox",
            "brave",
            "opera",
            "discord",
            "spotify",
            "teams",
            "ms-teams",
            "slack",
            "steamwebhelper",
            "epicwebhelper"
        ];
    }

    public sealed class GameProfile
    {
        [JsonPropertyName("tdp_total")]
        public int? TdpTotal { get; set; }

        [JsonPropertyName("tdp_slow")]
        public int? TdpSlow { get; set; }

        [JsonPropertyName("tdp_fast")]
        public int? TdpFast { get; set; }

        [JsonPropertyName("fps_limit")]
        public int? FpsLimit { get; set; }

        [JsonPropertyName("cpu_max_mhz")]
        public int? CpuMaxMhz { get; set; }

        [JsonPropertyName("cpu_boost")]
        public int? CpuBoost { get; set; }

        [JsonPropertyName("controller_mode")]
        public string? ControllerMode { get; set; }
    }

    public static class TuningConfig
    {
        private static readonly object _lock = new();
        private static readonly JsonSerializerOptions _readOptions = new()
        {
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            PropertyNameCaseInsensitive = true
        };
        private static readonly JsonSerializerOptions _writeOptions = new()
        {
            WriteIndented = true
        };

        private static FileSystemWatcher? _watcher;
        private static System.Timers.Timer? _debounceTimer;
        private static long _suppressUntilTicks;

        public static string FilePath { get; private set; } = "";
        public static TuningData Current { get; private set; } = new();

        public static event Action? OnChanged;

        public static void Init()
        {
            string dir = AppConfig.GetConfigDirectory();
            Directory.CreateDirectory(dir);
            FilePath = Path.Combine(dir, "ghelper_tuning.json");

            if (!File.Exists(FilePath))
                Save(new TuningData());
            else
                Reload();

            _debounceTimer = new System.Timers.Timer(300) { AutoReset = false };
            _debounceTimer.Elapsed += (_, _) => Reload();

            _watcher = new FileSystemWatcher(dir, "ghelper_tuning.json")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _watcher.Changed += OnWatcherEvent;
            _watcher.Created += OnWatcherEvent;
        }

        private static void OnWatcherEvent(object sender, FileSystemEventArgs e)
        {
            if (Environment.TickCount64 < Interlocked.Read(ref _suppressUntilTicks)) return;
            _debounceTimer?.Stop();
            _debounceTimer?.Start();
        }

        public static bool Reload()
        {
            if (string.IsNullOrEmpty(FilePath) || !File.Exists(FilePath)) return false;

            lock (_lock)
            {
                try
                {
                    using var stream = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var reader = new StreamReader(stream);
                    var data = JsonSerializer.Deserialize<TuningData>(reader.ReadToEnd(), _readOptions);
                    if (data is null) return false;

                    Normalize(data);
                    Current = data;
                    Logger.WriteLine($"TuningConfig loaded from {FilePath}");
                }
                catch (Exception ex)
                {
                    Logger.WriteLine($"TuningConfig reload error: {ex.Message}");
                    return false;
                }
            }

            OnChanged?.Invoke();
            return true;
        }

        public static void Save(TuningData data)
        {
            Normalize(data);
            lock (_lock)
            {
                Interlocked.Exchange(ref _suppressUntilTicks, Environment.TickCount64 + 800);
                string json = JsonSerializer.Serialize(data, _writeOptions);
                File.WriteAllText(FilePath, json);
                Current = data;
            }

            OnChanged?.Invoke();
        }

        private static void Normalize(TuningData data)
        {
            data.Api ??= new ApiSettings();
            data.AllyAuto ??= new AllyAutoSettings();
            data.AllyAuto.GamepadApps ??= [];
            data.AllyAuto.TicksToGamepad = Math.Max(1, data.AllyAuto.TicksToGamepad);
            data.AllyAuto.TicksToMouse = Math.Max(1, data.AllyAuto.TicksToMouse);
            data.Aura ??= new AuraSettings();
            if (string.IsNullOrWhiteSpace(data.Aura.AllyBrightnessMode))
                data.Aura.AllyBrightnessMode = "default";
            data.Ui ??= new UiSettings();
            if (string.IsNullOrWhiteSpace(data.Ui.ThemePreset))
                data.Ui.ThemePreset = "violet";
            data.AutoTdp ??= new AutoTdpSettings();
            data.AutoTdp.MinTdp = Math.Max(5, data.AutoTdp.MinTdp);
            data.AutoTdp.UpTicks = Math.Max(1, data.AutoTdp.UpTicks);
            data.AutoTdp.DownTicks = Math.Max(1, data.AutoTdp.DownTicks);

            data.Optimizer ??= new OptimizerSettings();
            data.Optimizer.OvershootSustainS = Math.Max(2, data.Optimizer.OvershootSustainS);
            data.Optimizer.OvershootSevereSustainS = Math.Max(2, data.Optimizer.OvershootSevereSustainS);
            data.Optimizer.OvershootMarginW = Math.Max(1.0, data.Optimizer.OvershootMarginW);
            data.Optimizer.OvershootMarginRatio = Math.Clamp(data.Optimizer.OvershootMarginRatio, 0.02, 1.0);
            data.Optimizer.OvershootSevereRatio = Math.Clamp(data.Optimizer.OvershootSevereRatio, 1.1, 3.0);

            data.VramAuto ??= new VramAutoSettings();
            data.VramAuto.CommitThresholdPct = Math.Clamp(data.VramAuto.CommitThresholdPct, 70, 98);
            data.VramAuto.BackgroundWhitelist ??= [];

            var profiles = new Dictionary<string, GameProfile>(StringComparer.OrdinalIgnoreCase);
            if (data.GameProfiles is not null)
            {
                foreach (var kv in data.GameProfiles)
                {
                    if (!string.IsNullOrWhiteSpace(kv.Key) && kv.Value is not null)
                        profiles[kv.Key.Trim()] = kv.Value;
                }
            }
            data.GameProfiles = profiles;
        }

        public static void Stop()
        {
            _watcher?.Dispose();
            _watcher = null;
            _debounceTimer?.Dispose();
            _debounceTimer = null;
        }
    }
}
