using System.Runtime.InteropServices;
using PcPanel.Core;
using static PcPanel.Desktop.Native;

namespace PcPanel.Desktop;

/// <param name="Id">The name Windows keeps for this display at this socket.</param>
/// <param name="Number">The number of Windows, as in its settings.</param>
public sealed record ScreenInfo(string Id, int Number, bool Main, DisplayInfo Info);

/// <summary>The displays that are on now, from left to right.</summary>
public static class Monitors
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Extended { public int Size; public RECT Monitor, Work; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct Device { public int Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public uint State; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id, Key; }

    private delegate bool Each(nint monitor, nint dc, nint rect, nint data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint dc, nint clip, Each each, nint data);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", CharSet = CharSet.Unicode)] private static extern bool GetInfo(nint monitor, ref Extended info);
    [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW", CharSet = CharSet.Unicode)] private static extern bool GetDevice(string adapter, uint index, ref Device device, uint flags);

    public static IReadOnlyList<ScreenInfo> All()
    {
        var found = new List<ScreenInfo>();
        EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new Extended { Size = Marshal.SizeOf<Extended>() };
            if (!GetInfo(monitor, ref info) || GetDpiForMonitor(monitor, 0, out uint dpi, out _) != 0) return true;
            const uint InterfaceName = 1, Primary = 1;
            var device = new Device { Size = Marshal.SizeOf<Device>() };
            string id = GetDevice(info.Device, 0, ref device, InterfaceName) && device.Id.Length > 0 ? device.Id : info.Device;
            // The end is the same for every display.
            if (id.IndexOf("#{", StringComparison.Ordinal) is > 0 and int end) id = id[..end];
            _ = int.TryParse(new string([.. info.Device.Where(char.IsAsciiDigit)]), out int number);
            found.Add(new ScreenInfo(id, number, (info.Flags & Primary) != 0, new DisplayInfo(Rect(info.Monitor), Rect(info.Work), dpi / 96.0)));
            return true;
        }, 0);
        return [.. found.OrderBy(m => m.Info.Screen.Left).ThenBy(m => m.Info.Screen.Top)];

        static PixelRect Rect(RECT r) => new(r.Left, r.Top, r.Right, r.Bottom);
    }
}
