using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PcPanel.Sensors;

/// <summary>The disks Windows has, asked without reading from them, and the way to make the sensor library look for one it left out.</summary>
internal static class WindowsDisks
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);
    [DllImport("kernel32.dll")] private static extern bool GetDevicePowerState(SafeFileHandle device, out bool on);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inSize, byte[] output, int outSize, out int returned, nint overlapped);

    /// <summary>As many as the library looks at.</summary>
    private const int Most = 64;

    private static SafeFileHandle Open(int drive) => CreateFileW($@"\\.\PhysicalDrive{drive}", 0, 3, 0, 3, 0, 0);

    public static IEnumerable<int> All()
    {
        for (int drive = 0; drive < Most; drive++)
        {
            using SafeFileHandle h = Open(drive);
            if (!h.IsInvalid) yield return drive;
        }
    }

    /// <summary>
    /// Disks inside the PC (ATA, SATA, NVMe). Sticks, card readers, USB cases and virtual disks are left out: many of them never
    /// answer, and a question could wake a sleeping one.
    /// </summary>
    public static IEnumerable<int> Inside()
    {
        const uint QueryProperty = 0x2D1400;
        const int Ata = 3, Sata = 11, Nvme = 17;
        var output = new byte[1024];
        for (int drive = 0; drive < Most; drive++)
        {
            using SafeFileHandle h = Open(drive);
            if (!h.IsInvalid && DeviceIoControl(h, QueryProperty, new byte[12], 12, output, output.Length, out int n, 0) && n >= 32 && BitConverter.ToInt32(output, 28) is Ata or Sata or Nvme) yield return drive;
        }
    }

    public static bool Awake(int drive)
    {
        using SafeFileHandle h = Open(drive);
        return !h.IsInvalid && (!GetDevicePowerState(h, out bool on) || on);
    }

    /// <summary>
    /// The library does this by itself when a device comes or goes: it adds the disks it does not have yet and leaves the others
    /// alone. It has no public way to ask for it (DiskInfoToolkit 1.1.2), so this looks for the method by its name.
    /// </summary>
    public static void LookAgain()
    {
        MethodInfo look = typeof(DiskInfoToolkit.StorageManager).GetMethod("HandleUnpartitionedDrive", BindingFlags.NonPublic | BindingFlags.Static) ?? throw new MissingMethodException("the sensor library has no way to look for disks again");
        look.Invoke(null, BindingFlags.DoNotWrapExceptions, null, [null], null);
    }
}
