using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>CPU load, memory and running programs, read directly from Windows without extra rights.</summary>
public sealed class SystemInfo
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint length, load;
        public ulong totalPhys, availPhys, totalPage, availPage, totalVirtual, availVirtual, availExtended;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
    [DllImport("ntdll.dll")] private static extern int NtQuerySystemInformation(int kind, nint buffer, int length, out int needed);

    private long lastIdle, lastTotal;
    private int bufferSize = 1 << 20;

    public static long? VideoTotal { get; } = ReadVideoTotal();

    public double? CpuLoad()
    {
        // Kernel time includes idle time.
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return null;
        long total = kernel + user, dTotal = total - lastTotal, dIdle = idle - lastIdle;
        bool first = lastTotal == 0;
        (lastIdle, lastTotal) = (idle, total);
        return first || dTotal <= 0 ? null : Math.Clamp(100.0 * (dTotal - dIdle) / dTotal, 0, 100);
    }

    private long[] coresBefore = [];

    /// <summary>The logical processor with the highest load since the last call. Null at the first call and after <see cref="ForgetCores"/>.</summary>
    public (int Index, double Load)? BusiestCore()
    {
        const int ProcessorPerformance = 8, Entry = 48;
        int size = Entry * Math.Min(Environment.ProcessorCount, 64);
        nint buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (NtQuerySystemInformation(ProcessorPerformance, buffer, size, out int got) != 0) return null;
            int count = Math.Min(got, size) / Entry;
            var now = new long[count * 2];
            (int, double)? best = null;
            for (int i = 0; i < count; i++)
            {
                // Idle, kernel (with idle) and user time.
                long idle = Marshal.ReadInt64(buffer, i * Entry), total = Marshal.ReadInt64(buffer, i * Entry + 8) + Marshal.ReadInt64(buffer, i * Entry + 16);
                (now[i * 2], now[i * 2 + 1]) = (idle, total);
                if (coresBefore.Length != now.Length || total <= coresBefore[i * 2 + 1]) continue;
                double load = Math.Clamp(100.0 * (1 - (idle - coresBefore[i * 2]) / (double)(total - coresBefore[i * 2 + 1])), 0, 100);
                if (best is not (_, double most) || load > most) best = (i, load);
            }
            coresBefore = now;
            return best;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public void ForgetCores() => coresBefore = [];

    [StructLayout(LayoutKind.Sequential)] private struct PowerStatus { public byte Line, Battery, Percent, Saver; public int Left, Full; }
    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);

    /// <summary>Whether the PC has a battery, and whether it runs on it now.</summary>
    public static (bool Has, bool On) Battery()
    {
        const byte NoBattery = 128, Unknown = 255;
        return GetSystemPowerStatus(out PowerStatus s) && s.Battery != Unknown && (s.Battery & NoBattery) == 0 ? (true, s.Line == 0) : (false, false);
    }

    /// <summary>The percent Windows itself shows.</summary>
    public static double? BatteryPercent() => GetSystemPowerStatus(out PowerStatus s) && s.Percent <= 100 ? s.Percent : null;

    public static bool BatteryCharging()
    {
        const byte Charging = 8, Unknown = 255;
        return GetSystemPowerStatus(out PowerStatus s) && s.Battery != Unknown && (s.Battery & Charging) != 0;
    }

    public static (long Used, long Total, double CommitPercent) Memory()
    {
        var m = new MEMORYSTATUSEX { length = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref m) || m.totalPage == 0) return default;
        return ((long)(m.totalPhys - m.availPhys), (long)m.totalPhys, 100.0 * (m.totalPage - m.availPage) / m.totalPage);
    }

    /// <summary>All processes in one call: no handle per process, so elevated programs are included.</summary>
    public IReadOnlyList<ProcessSample> Processes()
    {
        const int SystemProcessInformation = 5, TooSmall = unchecked((int)0xC0000004);
        for (int attempt = 0; attempt < 4; attempt++)
        {
            nint buffer = Marshal.AllocHGlobal(bufferSize);
            try
            {
                int status = NtQuerySystemInformation(SystemProcessInformation, buffer, bufferSize, out int needed);
                if (status == TooSmall) { bufferSize = needed + (256 << 10); continue; }
                return status == 0 ? Parse(buffer) : [];
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        return [];
    }

    // Layout of SYSTEM_PROCESS_INFORMATION on 64-bit Windows.
    private static List<ProcessSample> Parse(nint p)
    {
        var list = new List<ProcessSample>(600);
        while (true)
        {
            int next = Marshal.ReadInt32(p);
            long privateBytes = Marshal.ReadInt64(p, 8), started = Marshal.ReadInt64(p, 32), user = Marshal.ReadInt64(p, 40), kernel = Marshal.ReadInt64(p, 48);
            int nameBytes = (ushort)Marshal.ReadInt16(p, 56);
            nint name = Marshal.ReadIntPtr(p, 64);
            int id = (int)Marshal.ReadIntPtr(p, 80);
            string text = name == 0 || nameBytes == 0 ? "" : Marshal.PtrToStringUni(name, nameBytes / 2);
            // Virtual machine memory (WSL) counts only in the full working set.
            long bytes = text.StartsWith("vmmem", StringComparison.OrdinalIgnoreCase) ? Math.Max(privateBytes, Marshal.ReadInt64(p, 144)) : privateBytes;
            list.Add(new ProcessSample(id, started, text, user + kernel, bytes));
            if (next == 0) return list;
            p += next;
        }
    }

    private static long? ReadVideoTotal()
    {
        try
        {
            using RegistryKey? adapters = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            var sizes = new HashSet<long>();
            foreach (string name in adapters?.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)) ?? [])
            {
                using RegistryKey? a = adapters!.OpenSubKey(name);
                if (a?.GetValue("HardwareInformation.qwMemorySize") is long size && size > 0) sizes.Add(size);
            }
            // Windows does not say which card AIDA64 means: with different sizes the total stays unknown.
            return sizes.Count == 1 ? sizes.First() : null;
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return null; }
    }
}
