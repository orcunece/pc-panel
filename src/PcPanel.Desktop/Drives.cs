using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>
/// Space on drives. Read on a background thread every 20 s: a sleeping USB disk or a cloud drive can
/// take long to answer and must not stop the panel.
/// </summary>
public sealed class Drives
{
    public sealed record Volume(string Letter, string Label, DriveKind Kind, long Total, long Free, string Model = "");

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inSize, byte[] output, int outSize, out int returned, nint overlapped);

    private readonly Dictionary<string, (DriveKind Kind, string Model)> kinds = [];
    private volatile IReadOnlyList<Volume> volumes = [];
    private TimeSpan readAt = TimeSpan.MinValue;
    private int busy;

    public IReadOnlyList<Volume> Volumes => volumes;

    public void Refresh(TimeSpan now)
    {
        if (readAt != TimeSpan.MinValue && now - readAt < TimeSpan.FromSeconds(20)) return;
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        readAt = now;
        Task.Run(() =>
        {
            try { volumes = ReadAll(); }
            finally { Volatile.Write(ref busy, 0); }
        });
    }

    private List<Volume> ReadAll()
    {
        var list = new List<Volume>();
        foreach (DriveInfo d in DriveInfo.GetDrives())
        {
            try
            {
                if (d.DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Network) || !d.IsReady || d.TotalSize <= 0) continue;
                string letter = d.Name[..1].ToUpperInvariant();
                // A letter can go to another disk later: label and size are part of the memory.
                string identity = $"{letter}|{d.VolumeLabel}|{d.TotalSize}";
                if (!kinds.TryGetValue(identity, out (DriveKind Kind, string Model) disk)) kinds[identity] = disk = Describe(letter, d);
                list.Add(new Volume(letter, d.VolumeLabel, disk.Kind, d.TotalSize, d.TotalFreeSpace, disk.Model));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* the drive went away */ }
        }
        return list;
    }

    private static (DriveKind, string) Describe(string letter, DriveInfo drive)
    {
        if (drive.VolumeLabel.Contains("Google Drive", StringComparison.OrdinalIgnoreCase) || drive.DriveType == DriveType.Network) return (DriveKind.Cloud, "");
        using SafeFileHandle h = CreateFileW($@"\\.\{letter}:", 0, 3, 0, 3, 0, 0);
        if (h.IsInvalid) return (DriveKind.Cloud, "");
        const uint QueryProperty = 0x2D1400;
        const int DeviceProperty = 0, SeekPenalty = 7, BusNvme = 17;
        var output = new byte[1024];
        byte[] Query(int id) { var q = new byte[12]; BitConverter.TryWriteBytes(q, id); return q; }
        int bus = 0;
        string model = "";
        bool described = DeviceIoControl(h, QueryProperty, Query(DeviceProperty), 12, output, output.Length, out int n, 0) && n >= 32;
        if (described)
        {
            bus = BitConverter.ToInt32(output, 28);
            int offset = BitConverter.ToInt32(output, 16), end = offset > 0 && offset < n ? Array.IndexOf(output, (byte)0, offset, n - offset) : -1;
            if (end > offset) model = System.Text.Encoding.ASCII.GetString(output, offset, end - offset).Trim();
        }
        // The kind does not depend on the name: some disks answer only one of the two questions.
        if (DeviceIoControl(h, QueryProperty, Query(SeekPenalty), 12, output, output.Length, out n, 0) && n >= 9) return (output[8] != 0 ? DriveKind.Hdd : DriveKind.Ssd, model);
        return (!described ? DriveKind.Cloud : bus == BusNvme ? DriveKind.Ssd : DriveKind.Hdd, model);
    }
}
