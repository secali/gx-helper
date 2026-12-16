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

        [JsonPropertyName("quick_tdp_slider")]
        public bool QuickTdpSlider { get; set; } = true;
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
