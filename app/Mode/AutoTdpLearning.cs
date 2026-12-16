using System.Text.Json;
using System.Text.Json.Serialization;

namespace GHelper.Mode
{
    public sealed class LearnedGameEntry
    {
        [JsonPropertyName("samples")]
        public List<int> Samples { get; set; } = [];

        [JsonPropertyName("updated_at")]
        public long UpdatedAt { get; set; }
    }

    public static class AutoTdpLearning
    {
        private const int MaxProfiles = 64;
        private const int MaxSamples = 48;

        private static readonly object _lock = new();
        private static readonly JsonSerializerOptions _writeOptions = new() { WriteIndented = true };

        private static readonly HashSet<string> _ignoredProcesses = new(StringComparer.OrdinalIgnoreCase)
        {
            "", "GHelper", "explorer", "SearchHost", "ShellExperienceHost",
            "ApplicationFrameHost", "LockApp", "StartMenuExperienceHost",
            "WindowsTerminal", "XboxPcApp", "XboxPcAppFT", "XboxGameBarWidgets",
            "GameBar", "SystemSettings"
        };

        private static string _filePath = "";
        private static Dictionary<string, LearnedGameEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, long> _lastWriteTicks = new(StringComparer.OrdinalIgnoreCase);

        public static void Init()
        {
            string dir = AppConfig.GetConfigDirectory();
            Directory.CreateDirectory(dir);
            _filePath = Path.Combine(dir, "autotdp_learning.json");
            Load();
        }

        private static void Load()
        {
            lock (_lock)
            {
                _entries = new Dictionary<string, LearnedGameEntry>(StringComparer.OrdinalIgnoreCase);
                if (string.IsNullOrEmpty(_filePath) || !File.Exists(_filePath)) return;
                try
                {
                    var raw = JsonSerializer.Deserialize<Dictionary<string, LearnedGameEntry>>(File.ReadAllText(_filePath));
                    if (raw is null) return;
                    foreach (var kv in raw)
                    {
                        if (string.IsNullOrWhiteSpace(kv.Key) || kv.Value?.Samples is null) continue;
                        var valid = kv.Value.Samples.Where(w => w >= 5 && w <= 100).TakeLast(MaxSamples).ToList();
                        if (valid.Count > 0)
                            _entries[kv.Key.Trim()] = new LearnedGameEntry { Samples = valid, UpdatedAt = kv.Value.UpdatedAt };
                    }
                }
                catch (Exception ex)
                {
                    Logger.WriteLine($"AutoTdpLearning load error: {ex.Message}");
                }
            }
        }

        private static void SaveUnlocked()
        {
            if (string.IsNullOrEmpty(_filePath)) return;
            try
            {
                string tmp = _filePath + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(_entries, _writeOptions));
                File.Move(tmp, _filePath, true);
            }
            catch (Exception ex)
            {
                Logger.WriteLine($"AutoTdpLearning save error: {ex.Message}");
            }
        }

        public static void RecordSample(string? processName, int watts)
        {
            if (string.IsNullOrWhiteSpace(processName) || _ignoredProcesses.Contains(processName)) return;
            if (watts < 5 || watts > 100) return;

            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            lock (_lock)
            {
                if (_lastWriteTicks.TryGetValue(processName, out long prev) && (nowMs - prev) < 30_000)
                    return;

                if (!_entries.TryGetValue(processName, out var entry))
                {
                    if (_entries.Count >= MaxProfiles)
                    {
                        var oldest = _entries.OrderBy(k => k.Value.UpdatedAt).FirstOrDefault().Key;
                        if (!string.IsNullOrEmpty(oldest)) _entries.Remove(oldest);
                    }
                    entry = new LearnedGameEntry();
                    _entries[processName] = entry;
                }

                entry.Samples.Add(watts);
                if (entry.Samples.Count > MaxSamples)
                    entry.Samples.RemoveRange(0, entry.Samples.Count - MaxSamples);
                entry.UpdatedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

                _lastWriteTicks[processName] = nowMs;
                SaveUnlocked();
            }
        }

        public static int? GetLearnedTdp(string? processName, int minSamples = 4)
        {
            if (string.IsNullOrWhiteSpace(processName) || _ignoredProcesses.Contains(processName)) return null;

            lock (_lock)
            {
                if (!_entries.TryGetValue(processName, out var entry) || entry.Samples.Count < minSamples)
                    return null;

                var sorted = entry.Samples.OrderBy(x => x).ToList();
                int idx = Math.Min(sorted.Count - 1, (int)Math.Floor((sorted.Count - 1) * 0.75));
                return sorted[idx] + 1;
            }
        }

        public static Dictionary<string, object> GetSnapshot()
        {
            lock (_lock)
            {
                var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                foreach (var kv in _entries)
                {
                    int? learned = kv.Value.Samples.Count >= 4
                        ? kv.Value.Samples.OrderBy(x => x).ElementAt((int)Math.Floor((kv.Value.Samples.Count - 1) * 0.75)) + 1
                        : null;
                    result[kv.Key] = new
                    {
                        samples = kv.Value.Samples.Count,
                        learned_tdp = learned,
                        updated_at = kv.Value.UpdatedAt
                    };
                }
                return result;
            }
        }

        public static void Clear()
        {
            lock (_lock)
            {
                _entries.Clear();
                _lastWriteTicks.Clear();
                SaveUnlocked();
            }
        }
    }
}
