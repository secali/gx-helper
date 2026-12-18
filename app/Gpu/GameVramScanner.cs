using Microsoft.Win32;
using System.Text.RegularExpressions;

namespace GHelper.Gpu
{
    public enum VramCompatStatus
    {
        Compatible,
        AntiCheatWithFlag,
        IncompatibleAntiCheat
    }

    public sealed record GameVramEntry(
        string Name,
        string AppId,
        string InstallPath,
        string Engine,
        string? AntiCheat,
        string? SafeLaunchFlag,
        VramCompatStatus Status,
        string StatusLabel,
        string Recommendation
    );

    public static class GameVramScanner
    {
        private static readonly (string Pattern, string Label)[] AntiCheatSignatures =
        [
            ("EasyAntiCheat", "EasyAntiCheat"),
            ("BattlEye", "BattlEye"),
            ("EAAntiCheat", "EA AntiCheat"),
            ("Randgrid", "Ricochet"),
            ("vgc.exe", "Vanguard"),
            ("GameGuard", "nProtect GameGuard"),
            ("mhyprot", "HoYoverse AC"),
            ("HoYoKProtect", "HoYoverse AC"),
            ("ACE-Guard", "Anti-Cheat Expert"),
            ("PunkBuster", "PunkBuster"),
            ("pbsvc", "PunkBuster"),
            ("nProtect", "nProtect")
        ];

        private static readonly HashSet<string> IgnoredSteamAppIds = new(StringComparer.OrdinalIgnoreCase)
        {
            "228980", // Steamworks Common Redistributables
            "1070560", "1391110", "1628350", "1493710", "2348590" // Steam Linux Runtime / Proton
        };

        public static List<GameVramEntry> ScanInstalledSteamGames()
        {
            var results = new List<GameVramEntry>();
            var libraries = DiscoverSteamLibraries();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string lib in libraries)
            {
                string steamApps = Path.Combine(lib, "steamapps");
                if (!Directory.Exists(steamApps)) continue;

                string[] manifests;
                try { manifests = Directory.GetFiles(steamApps, "appmanifest_*.acf"); }
                catch { continue; }

                foreach (string manifest in manifests)
                {
                    try
                    {
                        string content = File.ReadAllText(manifest);
                        string appId = ExtractAcfField(content, "appid");
                        string name = ExtractAcfField(content, "name");
                        string installDir = ExtractAcfField(content, "installdir");

                        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(installDir))
                            continue;
                        if (IgnoredSteamAppIds.Contains(appId))
                            continue;

                        string fullPath = Path.Combine(steamApps, "common", installDir);
                        if (!Directory.Exists(fullPath) || !seenPaths.Add(fullPath))
                            continue;

                        results.Add(AnalyzeGameDirectory(name, appId, fullPath));
                    }
                    catch { }
                }
            }

            return results
                .OrderBy(r => r.Status)
                .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static List<string> DiscoverSteamLibraries()
        {
            var libs = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string? steamRoot = null;
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                steamRoot = key?.GetValue("SteamPath") as string;
            }
            catch { }

            if (string.IsNullOrWhiteSpace(steamRoot))
                steamRoot = @"C:\Program Files (x86)\Steam";

            steamRoot = steamRoot.Replace('/', '\\');
            if (Directory.Exists(steamRoot) && seen.Add(steamRoot))
                libs.Add(steamRoot);

            string vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
            {
                try
                {
                    string text = File.ReadAllText(vdf);
                    foreach (Match m in Regex.Matches(text, "\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase))
                    {
                        string p = m.Groups[1].Value.Replace(@"\\", @"\").Replace('/', '\\');
                        if (Directory.Exists(p) && seen.Add(p))
                            libs.Add(p);
                    }
                }
                catch { }
            }

            return libs;
        }

        private static string ExtractAcfField(string content, string field)
        {
            var m = Regex.Match(content, $"\"{Regex.Escape(field)}\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        private static GameVramEntry AnalyzeGameDirectory(string name, string appId, string dir)
        {
            string? antiCheat = DetectAntiCheat(dir);
            (string engine, string? safeFlag) = DetectEngineAndFlag(dir);

            VramCompatStatus status;
            string statusLabel;
            string recommendation;

            if (antiCheat is null)
            {
                status = VramCompatStatus.Compatible;
                statusLabel = "Compatible VRAM";
                recommendation = safeFlag is not null
                    ? $"Sin anti-cheat ({engine}). Parámetro oficial opcional: {safeFlag}"
                    : $"Sin anti-cheat detectado ({engine}). Compatible con Watchdog VRAM Auto.";
            }
            else if (safeFlag is not null)
            {
                status = VramCompatStatus.AntiCheatWithFlag;
                statusLabel = $"Anti-Cheat ({antiCheat}) · Flag seguro";
                recommendation = $"Usa el parámetro oficial de {engine} ({safeFlag}) en Steam. No usar DLL externas.";
            }
            else
            {
                status = VramCompatStatus.IncompatibleAntiCheat;
                statusLabel = $"No compatible ({antiCheat})";
                recommendation = $"Anti-cheat {antiCheat} sin parámetro de VRAM. Usa Watchdog o VRAM Manual 6-8 GB si falla en Auto.";
            }

            return new GameVramEntry(
                name,
                appId,
                dir,
                engine,
                antiCheat,
                safeFlag,
                status,
                statusLabel,
                recommendation
            );
        }

        private static string? DetectAntiCheat(string rootDir)
        {
            try
            {
                foreach (string entry in EnumerateShallow(rootDir, maxDepth: 2))
                {
                    string leaf = Path.GetFileName(entry);
                    foreach (var (pattern, label) in AntiCheatSignatures)
                    {
                        if (leaf.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                            return label;
                    }
                }
            }
            catch { }
            return null;
        }

        private static (string engine, string? safeFlag) DetectEngineAndFlag(string rootDir)
        {
            try
            {
                if (File.Exists(Path.Combine(rootDir, "GTAIV.exe")))
                    return ("RAGE (GTA IV)", "-nomemrestrict -norestrictions");

                if (File.Exists(Path.Combine(rootDir, "GTA5.exe")) || File.Exists(Path.Combine(rootDir, "RDR2.exe")))
                    return ("RAGE (Rockstar)", "-ignoreDifferentVideoCard");

                if (File.Exists(Path.Combine(rootDir, "UnityPlayer.dll")))
                    return ("Unity", "-force-d3d12");

                if (Directory.Exists(Path.Combine(rootDir, "Engine", "Binaries")))
                    return ("Unreal Engine", "-dx12");

                foreach (string entry in EnumerateShallow(rootDir, maxDepth: 2))
                {
                    string leaf = Path.GetFileName(entry);
                    if (leaf.Equals("UnityPlayer.dll", StringComparison.OrdinalIgnoreCase))
                        return ("Unity", "-force-d3d12");
                    if (leaf.EndsWith("-Win64-Shipping.exe", StringComparison.OrdinalIgnoreCase))
                        return ("Unreal Engine", "-dx12");
                }
            }
            catch { }

            return ("Propio / Desconocido", null);
        }

        private static IEnumerable<string> EnumerateShallow(string rootDir, int maxDepth)
        {
            var queue = new Queue<(string path, int depth)>();
            queue.Enqueue((rootDir, 0));

            while (queue.Count > 0)
            {
                var (current, depth) = queue.Dequeue();

                string[] files;
                try { files = Directory.GetFiles(current); }
                catch { files = []; }

                foreach (string f in files)
                    yield return f;

                string[] dirs;
                try { dirs = Directory.GetDirectories(current); }
                catch { dirs = []; }

                foreach (string d in dirs)
                {
                    yield return d;
                    if (depth < maxDepth)
                        queue.Enqueue((d, depth + 1));
                }
            }
        }
    }
}
