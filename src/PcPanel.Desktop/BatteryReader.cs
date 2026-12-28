using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>
/// The battery of a laptop, without extra rights: percent, watts and watt hours from the power part of Windows, the size when it
/// was new and the charge cycles from the battery itself. Read on a background thread, because the driver of a battery may hang.
/// </summary>
public sealed class BatteryReader(Action<string> log)
{
    [StructLayout(LayoutKind.Sequential)]
    private struct SystemBatteryState
    {
        public byte AcOnLine, Present, Charging, Discharging, Spare1, Spare2, Spare3, Tag;
        public uint MaxCapacity, Remaining;
        public int Rate;
        public uint Estimated, Alert1, Alert2;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Query { public uint Tag; public int Level, AtRate; }
    [StructLayout(LayoutKind.Sequential)] private struct Information { public uint Capabilities, Technology, Chemistry, Designed, FullCharged, Alert1, Alert2, CriticalBias, Cycles; }
    [StructLayout(LayoutKind.Sequential)] private struct InterfaceData { public int Size; public Guid Class; public uint Flags; public nint Reserved; }

    [DllImport("powrprof.dll")] private static extern uint CallNtPowerInformation(int level, nint input, int inSize, out SystemBatteryState output, int outSize);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint SetupDiGetClassDevsW(in Guid type, nint enumerator, nint parent, uint flags);
    [DllImport("setupapi.dll", SetLastError = true)] private static extern bool SetupDiEnumDeviceInterfaces(nint set, nint device, in Guid type, int index, ref InterfaceData data);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool SetupDiGetDeviceInterfaceDetailW(nint set, in InterfaceData data, nint detail, int size, out int needed, nint device);
    [DllImport("setupapi.dll")] private static extern bool SetupDiDestroyDeviceInfoList(nint set);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool DeviceIoControl(SafeFileHandle h, uint code, in uint input, int inSize, out uint output, int outSize, out int returned, nint overlapped);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool DeviceIoControl(SafeFileHandle h, uint code, in Query input, int inSize, out Information output, int outSize, out int returned, nint overlapped);

    private static readonly Guid Batteries = new("72631e54-78a4-11d0-bcf7-00aa00b7b32a");
    private const uint QueryTag = 0x294040, QueryInformation = 0x294044, OfSystem = 0x80000000, CountsInShares = 0x40000000;
    // Right after the plug changed the watts are those of before for a while: look more often then.
    private static readonly TimeSpan Usual = TimeSpan.FromSeconds(30), Often = TimeSpan.FromSeconds(5), AfterChange = TimeSpan.FromMinutes(1), TooOld = TimeSpan.FromSeconds(75), Slow = TimeSpan.FromMinutes(30);

    private readonly BatteryWatch watch = new();
    private volatile Reading? latest;
    private sealed record Reading(BatteryInfo Info, TimeSpan At, bool Plugged);
    private (bool Relative, double? New, int? Cycles) itself;
    private TimeSpan readAt = TimeSpan.MinValue, changedAt = TimeSpan.MinValue, itselfAt = TimeSpan.MinValue;
    private bool? plugged;
    private bool told;
    private int busy;

    /// <summary>Null without a battery.</summary>
    public BatteryInfo? Latest { get; private set; }

    public void Refresh(TimeSpan now)
    {
        (bool has, bool on) = SystemInfo.Battery();
        if (!has) { (latest, plugged, Latest) = (null, null, null); return; }
        Start(now, on);
        // The percent of Windows needs no driver: a battery that gives no answer must not hide that it gets empty.
        Latest = latest is Reading r && r.Plugged == !on && now - r.At < TooOld ? r.Info
            : SystemInfo.BatteryPercent() is double percent ? new BatteryWatch().Update(new BatteryReading(percent, !on, SystemInfo.BatteryCharging()), now) : null;
    }

    private void Start(TimeSpan now, bool on)
    {
        bool changed = plugged != !on;
        if (changed) (plugged, changedAt) = (!on, now);
        if (!changed && readAt != TimeSpan.MinValue && now - readAt < (now - changedAt < AfterChange ? Often : Usual)) return;
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        readAt = now;
        Task.Run(() =>
        {
            try { if (Read(!on, now) is BatteryReading r) latest = new Reading(watch.Update(r, now), now, !on); }
            catch (Exception e) { if (!told) log("battery not readable: " + e.Message); told = true; }
            finally { Volatile.Write(ref busy, 0); }
        });
    }

    private BatteryReading? Read(bool plugged, TimeSpan now)
    {
        const int SystemBattery = 5;
        double? percent = SystemInfo.BatteryPercent();
        if (CallNtPowerInformation(SystemBattery, 0, 0, out SystemBatteryState s, Marshal.SizeOf<SystemBatteryState>()) != 0 || s.Present == 0)
            return percent is double only ? new BatteryReading(only, plugged, false) : null;
        if (itselfAt == TimeSpan.MinValue || now - itselfAt >= Slow) (itself, itselfAt) = (Itself(), now);
        bool charging = plugged && s.Charging != 0;
        percent ??= s.MaxCapacity is > 0 and < uint.MaxValue && s.Remaining <= s.MaxCapacity ? 100.0 * s.Remaining / s.MaxCapacity : null;
        return percent is not double p ? null : new BatteryReading(p, plugged, charging, BatteryNumbers.Watts(s.Rate, !charging, itself.Relative),
            BatteryNumbers.WattHours(s.Remaining, itself.Relative), BatteryNumbers.WattHours(s.MaxCapacity, itself.Relative), itself.New, itself.Cycles);
    }

    /// <summary>All batteries of the PC together; those of a mouse or a headset are not among them.</summary>
    private static (bool Relative, double? New, int? Cycles) Itself()
    {
        const uint Present = 2, Interfaces = 16;
        nint set = SetupDiGetClassDevsW(Batteries, 0, 0, Present | Interfaces);
        if (set == -1) return default;
        try
        {
            (bool relative, double size, bool whole, int cycles, int found) = (false, 0, true, 0, 0);
            var data = new InterfaceData { Size = Marshal.SizeOf<InterfaceData>() };
            for (int i = 0; i < 16 && SetupDiEnumDeviceInterfaces(set, 0, Batteries, i, ref data); i++)
            {
                // The size of today is that of all batteries: with one unknown the health would be too good.
                if (PathOf(set, data) is not string path || !Ask(path, out Information? answer)) { whole = false; continue; }
                if (answer is not Information b || (b.Capabilities & OfSystem) == 0) continue;
                found++;
                relative |= (b.Capabilities & CountsInShares) != 0;
                double? one = BatteryNumbers.WattHours(b.Designed);
                whole &= one is not null;
                size += one ?? 0;
                cycles = Math.Max(cycles, (int)Math.Min(b.Cycles, 100_000));
            }
            return (relative, found > 0 && whole && !relative ? size : null, cycles > 0 ? cycles : null);
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    private static string? PathOf(nint set, in InterfaceData data)
    {
        SetupDiGetDeviceInterfaceDetailW(set, data, 0, 0, out int size, 0);
        if (size is < 8 or > 4096) return null;
        nint detail = Marshal.AllocHGlobal(size);
        try
        {
            // The size of the fixed part on 64-bit Windows; the path begins after its first four bytes.
            Marshal.WriteInt32(detail, 8);
            return SetupDiGetDeviceInterfaceDetailW(set, data, detail, size, out _, 0) ? Marshal.PtrToStringUni(detail + 4) : null;
        }
        finally { Marshal.FreeHGlobal(detail); }
    }

    /// <param name="answer">Null when the place for a battery is empty.</param>
    /// <returns>False: something is there, but it gives no answer.</returns>
    private static bool Ask(string path, out Information? answer)
    {
        const uint Read = 0x80000000, ShareBoth = 3, OpenExisting = 3;
        const int NotThere = 2;
        answer = null;
        using SafeFileHandle h = CreateFileW(path, Read, ShareBoth, 0, OpenExisting, 0, 0);
        if (h.IsInvalid) return false;
        uint wait = 0;
        if (!DeviceIoControl(h, QueryTag, wait, sizeof(uint), out uint tag, sizeof(uint), out _, 0)) return Marshal.GetLastPInvokeError() == NotThere;
        if (tag == 0) return true;
        var query = new Query { Tag = tag };
        if (!DeviceIoControl(h, QueryInformation, query, Marshal.SizeOf<Query>(), out Information b, Marshal.SizeOf<Information>(), out int got, 0) || got != Marshal.SizeOf<Information>()) return false;
        answer = b;
        return true;
    }
}
