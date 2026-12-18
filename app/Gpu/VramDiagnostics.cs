using Microsoft.Win32;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GHelper.Gpu
{
    public sealed record VramSnapshot(
        string AdapterName,
        string BiosVramSetting,
        bool IsAutoVram,
        long DedicatedMb,
        long SharedMaxMb,
        long LocalBudgetMb,
        long LocalUsageMb,
        long NonLocalBudgetMb,
        long NonLocalUsageMb,
        long RamTotalMb,
        long RamAvailMb,
        long CommitTotalMb,
        long CommitUsedMb,
        int CommitUsedPct,
        bool PagefileSystemManaged,
        string PagefileDetail,
        int RecommendedPagefileInitMb,
        int RecommendedPagefileMaxMb,
        bool IsPagefileOptimal,
        bool IsHealthy,
        string HealthSummary
    );

    public static class VramDiagnostics
    {
        private static readonly Guid IID_IDXGIFactory1 = new("770aae78-f26f-4dba-a829-253c83d1b387");
        private static readonly Guid IID_IDXGIAdapter3 = new("645967a4-1392-4310-a798-8053ce3e93fd");
        private const uint DXGI_ADAPTER_FLAG_SOFTWARE = 2;
        private const int DXGI_ERROR_NOT_FOUND = unchecked((int)0x887A0002);

        private const uint PROCESS_SET_QUOTA = 0x0100;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        [DllImport("dxgi.dll")]
        private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr ppFactory);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int EnumAdapters1Delegate(IntPtr factory, uint adapter, out IntPtr ppAdapter);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetDesc1Delegate(IntPtr adapter, out DXGI_ADAPTER_DESC1 pDesc);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryVideoMemoryInfoDelegate(IntPtr adapter3, uint nodeIndex, uint memorySegmentGroup, out DXGI_QUERY_VIDEO_MEMORY_INFO pInfo);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DXGI_ADAPTER_DESC1
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
            public string Description;
            public uint VendorId;
            public uint DeviceId;
            public uint SubSysId;
            public uint Revision;
            public nuint DedicatedVideoMemory;
            public nuint DedicatedSystemMemory;
            public nuint SharedSystemMemory;
            public long AdapterLuid;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DXGI_QUERY_VIDEO_MEMORY_INFO
        {
            public ulong Budget;
            public ulong CurrentUsage;
            public ulong AvailableForReservation;
            public ulong CurrentReservation;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("psapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        private static T GetVtableDelegate<T>(IntPtr comPtr, int slotIndex) where T : Delegate
        {
            IntPtr vtable = Marshal.ReadIntPtr(comPtr);
            IntPtr fnPtr = Marshal.ReadIntPtr(vtable, slotIndex * IntPtr.Size);
            return Marshal.GetDelegateForFunctionPointer<T>(fnPtr);
        }

        public static VramSnapshot Capture()
        {
            string adapterName = "Desconocida";
            long dedicatedMb = 0;
            long sharedMaxMb = 0;
            long localBudgetMb = 0;
            long localUsageMb = 0;
            long nonLocalBudgetMb = 0;
            long nonLocalUsageMb = 0;

            QueryDxgi(
                out adapterName,
                out dedicatedMb,
                out sharedMaxMb,
                out localBudgetMb,
                out localUsageMb,
                out nonLocalBudgetMb,
                out nonLocalUsageMb
            );

            long ramTotalMb = 0;
            long ramAvailMb = 0;
            long commitTotalMb = 0;
            long commitUsedMb = 0;
            int commitUsedPct = 0;

            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref mem))
            {
                ramTotalMb = (long)(mem.ullTotalPhys / (1024 * 1024));
                ramAvailMb = (long)(mem.ullAvailPhys / (1024 * 1024));
                commitTotalMb = (long)(mem.ullTotalPageFile / (1024 * 1024));
                long commitAvailMb = (long)(mem.ullAvailPageFile / (1024 * 1024));
                commitUsedMb = Math.Max(0, commitTotalMb - commitAvailMb);
                if (commitTotalMb > 0)
                    commitUsedPct = (int)Math.Clamp(commitUsedMb * 100 / commitTotalMb, 0, 100);
            }

            (bool pfAuto, int pfCurInitMb, int pfCurMaxMb, string pfDetail) = QueryPagefile();
            (int recInitMb, int recMaxMb) = CalculateOptimalPagefile(ramTotalMb);
            bool pfOptimal = !pfAuto && pfCurInitMb >= recInitMb && pfCurMaxMb >= recMaxMb;

            string biosSetting = "Desconocido";
            bool isAutoVram = dedicatedMb > 0 && dedicatedMb <= 2048;
            try
            {
                if (Program.acpi is not null)
                {
                    int[] opts = Program.acpi.GetVramOptions(out int unitMb);
                    if (opts.Length > 0 && unitMb > 0)
                    {
                        int cur = Program.acpi.GetVramMem();
                        if (cur == 0)
                        {
                            biosSetting = "Auto";
                            isAutoVram = true;
                        }
                        else
                        {
                            double gb = (double)cur * unitMb / 1024.0;
                            biosSetting = $"{gb:0.#} GB (Manual)";
                            isAutoVram = false;
                        }
                    }
                }
            }
            catch { }

            bool isHealthy = true;
            string healthSummary;
            if (commitUsedPct >= 90)
            {
                isHealthy = false;
                healthSummary = $"Aviso: Commit alto ({commitUsedPct}%). Libera apps en 2.º plano.";
            }
            else if (pfOptimal)
            {
                healthSummary = $"Óptimo AAA: Pagefile {pfCurInitMb / 1024}–{pfCurMaxMb / 1024} GB · Commit preparado para picos extremos.";
            }
            else if (!pfAuto && pfCurMaxMb < recInitMb)
            {
                isHealthy = false;
                healthSummary = $"Aviso: Pagefile manual pequeño ({pfDetail}). Recomendado {recInitMb / 1024}–{recMaxMb / 1024} GB.";
            }
            else
            {
                healthSummary = $"Pagefile automático ({commitTotalMb / 1024} GB commit). Óptimo AAA: {recInitMb / 1024}–{recMaxMb / 1024} GB.";
            }

            return new VramSnapshot(
                adapterName,
                biosSetting,
                isAutoVram,
                dedicatedMb,
                sharedMaxMb,
                localBudgetMb,
                localUsageMb,
                nonLocalBudgetMb,
                nonLocalUsageMb,
                ramTotalMb,
                ramAvailMb,
                commitTotalMb,
                commitUsedMb,
                commitUsedPct,
                pfAuto,
                pfDetail,
                recInitMb,
                recMaxMb,
                pfOptimal,
                isHealthy,
                healthSummary
            );
        }

        private static void QueryDxgi(
            out string adapterName,
            out long dedicatedMb,
            out long sharedMaxMb,
            out long localBudgetMb,
            out long localUsageMb,
            out long nonLocalBudgetMb,
            out long nonLocalUsageMb)
        {
            adapterName = "Desconocida";
            dedicatedMb = sharedMaxMb = localBudgetMb = localUsageMb = nonLocalBudgetMb = nonLocalUsageMb = 0;

            IntPtr factoryPtr = IntPtr.Zero;
            IntPtr adapterPtr = IntPtr.Zero;
            IntPtr adapter3Ptr = IntPtr.Zero;

            try
            {
                Guid iid = IID_IDXGIFactory1;
                if (CreateDXGIFactory1(ref iid, out factoryPtr) != 0 || factoryPtr == IntPtr.Zero)
                    return;

                var enumAdapters1 = GetVtableDelegate<EnumAdapters1Delegate>(factoryPtr, 12);

                for (uint i = 0; ; i++)
                {
                    int hr = enumAdapters1(factoryPtr, i, out IntPtr cand);
                    if (hr == DXGI_ERROR_NOT_FOUND || hr < 0 || cand == IntPtr.Zero)
                        break;

                    var getDesc1 = GetVtableDelegate<GetDesc1Delegate>(cand, 10);
                    if (getDesc1(cand, out DXGI_ADAPTER_DESC1 desc) == 0 && (desc.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) == 0)
                    {
                        adapterPtr = cand;
                        adapterName = desc.Description?.Trim() ?? "GPU";
                        dedicatedMb = (long)((ulong)desc.DedicatedVideoMemory / (1024 * 1024));
                        sharedMaxMb = (long)((ulong)desc.SharedSystemMemory / (1024 * 1024));
                        break;
                    }

                    Marshal.Release(cand);
                }

                if (adapterPtr != IntPtr.Zero)
                {
                    Guid iid3 = IID_IDXGIAdapter3;
                    if (Marshal.QueryInterface(adapterPtr, in iid3, out adapter3Ptr) == 0 && adapter3Ptr != IntPtr.Zero)
                    {
                        var queryInfo = GetVtableDelegate<QueryVideoMemoryInfoDelegate>(adapter3Ptr, 14);
                        if (queryInfo(adapter3Ptr, 0, 0, out DXGI_QUERY_VIDEO_MEMORY_INFO local) == 0)
                        {
                            localBudgetMb = (long)(local.Budget / (1024 * 1024));
                            localUsageMb = (long)(local.CurrentUsage / (1024 * 1024));
                        }
                        if (queryInfo(adapter3Ptr, 0, 1, out DXGI_QUERY_VIDEO_MEMORY_INFO nonLocal) == 0)
                        {
                            nonLocalBudgetMb = (long)(nonLocal.Budget / (1024 * 1024));
                            nonLocalUsageMb = (long)(nonLocal.CurrentUsage / (1024 * 1024));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.WriteLine($"VramDiagnostics DXGI error: {ex.Message}");
            }
            finally
            {
                if (adapter3Ptr != IntPtr.Zero) Marshal.Release(adapter3Ptr);
                if (adapterPtr != IntPtr.Zero) Marshal.Release(adapterPtr);
                if (factoryPtr != IntPtr.Zero) Marshal.Release(factoryPtr);
            }
        }

        public static (int initMb, int maxMb) CalculateOptimalPagefile(long ramTotalMb)
        {
            // Target >= 36 GB immediate commit and >= 48 GB peak commit for heavy AAA / UE5 / shared GPU memory
            long freeDiskMb = 0;
            try
            {
                var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\");
                freeDiskMb = drive.AvailableFreeSpace / (1024 * 1024);
            }
            catch { }

            int initMb = 16384; // 16 GB initial (avoids runtime expansion stutters)
            int maxMb = 32768;  // 32 GB max (covers extreme UE5/shader/VRAM spikes)

            if (ramTotalMb >= 28000)
            {
                initMb = 12288;
                maxMb = 24576;
            }

            if (freeDiskMb > 0)
            {
                int safeMax = (int)((freeDiskMb * 15 / 100) / 1024) * 1024;
                maxMb = Math.Clamp(Math.Min(maxMb, safeMax), 8192, 32768);
                initMb = Math.Clamp(Math.Min(initMb, maxMb), 4096, 16384);
            }

            return (initMb, maxMb);
        }

        private static (bool isAuto, int curInitMb, int curMaxMb, string detail) QueryPagefile()
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management");
                if (key?.GetValue("PagingFiles") is string[] entries && entries.Length > 0)
                {
                    var nonEmpty = entries.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e.Trim()).ToList();
                    bool auto = nonEmpty.Any(e =>
                        e.StartsWith("?:", StringComparison.OrdinalIgnoreCase) ||
                        e.EndsWith(" 0 0", StringComparison.OrdinalIgnoreCase));

                    if (auto)
                        return (true, 0, 0, "Administrado por el sistema");

                    int initMb = 0, maxMb = 0;
                    foreach (string e in nonEmpty)
                    {
                        string[] parts = e.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 3 && int.TryParse(parts[1], out int i) && int.TryParse(parts[2], out int m))
                        {
                            initMb += i;
                            maxMb += m;
                        }
                    }

                    string label = (initMb > 0 && maxMb > 0)
                        ? $"{initMb / 1024.0:0.#}–{maxMb / 1024.0:0.#} GB"
                        : string.Join(", ", nonEmpty);
                    return (false, initMb, maxMb, label);
                }
            }
            catch { }
            return (true, 0, 0, "Administrado por el sistema");
        }

        public static bool ApplyOptimalPagefile(int initMb, int maxMb)
        {
            string sysDrive = (Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\").TrimEnd('\\');
            string entry = $@"{sysDrive}\pagefile.sys {initMb} {maxMb}";
            return WritePagingFiles([entry]);
        }

        public static bool RevertPagefileToAuto()
        {
            return WritePagingFiles([@"?:\pagefile.sys"]);
        }

        private static bool WritePagingFiles(string[] entries)
        {
            const string regPath = @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(regPath, writable: true);
                if (key is not null)
                {
                    key.SetValue("PagingFiles", entries, RegistryValueKind.MultiString);
                    Logger.WriteLine($"Pagefile updated directly: {string.Join(", ", entries)}");
                    return true;
                }
            }
            catch { }

            // Fallback: elevate cleanly via UAC so GX-Helper does not need to run as Admin
            try
            {
                string psArray = string.Join(",", entries.Select(e => $"'{e.Replace("'", "''")}'"));
                string cmd = $"Set-ItemProperty -Path 'HKLM:\\{regPath}' -Name 'PagingFiles' -Type MultiString -Value @({psArray})";
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -WindowStyle Hidden -Command \"{cmd}\"",
                    UseShellExecute = true,
                    Verb = "runas"
                };
                using var proc = Process.Start(psi);
                proc?.WaitForExit(15000);
                bool ok = proc is not null && proc.ExitCode == 0;
                Logger.WriteLine($"Pagefile elevated update ({string.Join(", ", entries)}): {(ok ? "OK" : "Cancelled/Failed")}");
                return ok;
            }
            catch (Exception ex)
            {
                Logger.WriteLine($"Pagefile update failed: {ex.Message}");
                return false;
            }
        }

        public static (int trimmedProcesses, long freedMb) TrimBackgroundProcesses(IEnumerable<string> whitelist, string? excludeForegroundProcess)
        {
            var allowed = new HashSet<string>(
                whitelist.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()),
                StringComparer.OrdinalIgnoreCase);

            if (allowed.Count == 0) return (0, 0);

            int trimmed = 0;
            long freedBytes = 0;
            int myPid = Environment.ProcessId;

            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    if (proc.Id == myPid) continue;
                    string name = proc.ProcessName;
                    if (!allowed.Contains(name)) continue;
                    if (!string.IsNullOrEmpty(excludeForegroundProcess) &&
                        string.Equals(name, excludeForegroundProcess, StringComparison.OrdinalIgnoreCase))
                        continue;

                    long before = proc.WorkingSet64;
                    IntPtr h = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION, false, proc.Id);
                    if (h == IntPtr.Zero) continue;
                    try
                    {
                        if (EmptyWorkingSet(h))
                        {
                            proc.Refresh();
                            long after = proc.WorkingSet64;
                            if (before > after)
                                freedBytes += (before - after);
                            trimmed++;
                        }
                    }
                    finally
                    {
                        CloseHandle(h);
                    }
                }
                catch { }
                finally
                {
                    proc.Dispose();
                }
            }

            return (trimmed, freedBytes / (1024 * 1024));
        }

        public static string FormatReport(VramSnapshot s)
        {
            return
                $"Adaptador: {s.AdapterName}\r\n" +
                $"BIOS VRAM: {s.BiosVramSetting} (Auto={s.IsAutoVram})\r\n" +
                $"DXGI Dedicada: {s.DedicatedMb} MB | Compartida máx: {s.SharedMaxMb} MB\r\n" +
                $"Presupuesto LOCAL: {s.LocalUsageMb} / {s.LocalBudgetMb} MB\r\n" +
                $"Presupuesto NON-LOCAL: {s.NonLocalUsageMb} / {s.NonLocalBudgetMb} MB\r\n" +
                $"RAM libre: {s.RamAvailMb} / {s.RamTotalMb} MB\r\n" +
                $"Commit: {s.CommitUsedMb} / {s.CommitTotalMb} MB ({s.CommitUsedPct}%)\r\n" +
                $"Pagefile: {s.PagefileDetail}\r\n" +
                $"Estado: {s.HealthSummary}";
        }
    }
}
