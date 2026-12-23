using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>What does not change while the PC runs: read once at the start, without extra rights.</summary>
public sealed unsafe class PcFacts
{
    [DllImport("kernel32.dll")] private static extern uint GetSystemFirmwareTable(uint provider, uint table, byte* buffer, uint size);
    [DllImport("kernel32.dll")] private static extern bool GetLogicalProcessorInformationEx(int relation, byte* buffer, ref uint size);

    public string Processor { get; } = Safe(() => Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string) ?? "";
    /// <summary>Cores without their second threads; null when Windows does not say.</summary>
    public int? Cores { get; } = Safe(CountCores);
    public MemoryModules? Memory { get; } = Safe(ReadMemory);

    /// <summary>Version and date of the driver of a card, by the name Windows gives the card.</summary>
    public static (string Version, DateOnly? Date)? Driver(string card) => Safe<(string, DateOnly?)?>(() =>
    {
        using RegistryKey? adapters = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
        foreach (string name in adapters?.GetSubKeyNames().Where(n => n.Length == 4 && n.All(char.IsDigit)) ?? [])
        {
            using RegistryKey? a = adapters!.OpenSubKey(name);
            if (a?.GetValue("DriverDesc") is not string desc || !desc.Trim().Equals(card.Trim(), StringComparison.OrdinalIgnoreCase) || a.GetValue("DriverVersion") is not string version) continue;
            // Written as month-day-year on every language of Windows.
            bool known = DateOnly.TryParseExact(a.GetValue("DriverDate") as string, "M-d-yyyy", out DateOnly date);
            return (version, known ? date : null);
        }
        return null;
    });

    private static T? Safe<T>(Func<T?> read)
    {
        try { return read(); }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException or EntryPointNotFoundException or DllNotFoundException) { return default; }
    }

    private static int? CountCores()
    {
        const int Core = 0;
        uint size = 0;
        GetLogicalProcessorInformationEx(Core, null, ref size);
        if (size is 0 or > 1 << 20) return null;
        fixed (byte* buffer = new byte[size])
        {
            if (!GetLogicalProcessorInformationEx(Core, buffer, ref size)) return null;
            int count = 0;
            // Each entry begins with its kind and its size.
            for (uint at = 0; at + 8 <= size; count++)
            {
                uint length = *(uint*)(buffer + at + 4);
                if (length < 8) return null;
                at += length;
            }
            return count > 0 ? count : null;
        }
    }

    private static MemoryModules? ReadMemory()
    {
        const uint Smbios = 0x52534D42;
        uint size = GetSystemFirmwareTable(Smbios, 0, null, 0);
        if (size is 0 or > 1 << 20) return null;
        var table = new byte[size];
        fixed (byte* p = table) return GetSystemFirmwareTable(Smbios, 0, p, size) is > 0 and uint got && got <= size ? MemoryModules.Read(table.AsSpan(0, (int)got)) : null;
    }
}
