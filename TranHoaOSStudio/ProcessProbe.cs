using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace TranHoaOSStudio
{
    /// <summary>
    /// Single-responsibility, leak-free process enumeration. Every Process object is disposed
    /// immediately (the framework allocates an OS handle per Process), and one enumeration
    /// answers many "is X running" questions so periodic timers stay cheap.
    /// </summary>
    internal static class ProcessProbe
    {
        public static HashSet<string> SnapshotNames(out int totalCount)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int count = 0;
            foreach (var p in Process.GetProcesses())
            {
                try { names.Add(p.ProcessName); }
                catch { /* process exited between enumeration and name read */ }
                finally { count++; p.Dispose(); }
            }
            totalCount = count;
            return names;
        }

        public static bool IsRunning(string processName)
        {
            var found = Process.GetProcessesByName(processName);
            bool running = found.Length > 0;
            foreach (var p in found) p.Dispose();
            return running;
        }

        public static long SumWorkingSet(string processName)
        {
            long sum = 0;
            foreach (var p in Process.GetProcessesByName(processName))
            {
                try { sum += p.WorkingSet64; }
                catch { /* access denied / exited */ }
                finally { p.Dispose(); }
            }
            return sum;
        }

        public static int KillAll(string processName)
        {
            int killed = 0;
            foreach (var p in Process.GetProcessesByName(processName))
            {
                try { p.Kill(); killed++; }
                catch { /* protected or already exited */ }
                finally { p.Dispose(); }
            }
            return killed;
        }
    }
}
