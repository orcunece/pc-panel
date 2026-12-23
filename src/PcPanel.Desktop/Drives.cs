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
    public sealed record Volume(string Letter, string Label, DriveKind Kind, long Total, long Free, string Model = "", double? Temperature = null, int? Disk = null);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inSize, byte[] output, int outSize, out int returned, nint overlapped);

    private readonly Dictionary<string, (DriveKind Kind, string Model)> kinds = [];
    /// <summary>Disks without a temperature: after three questions they are asked only every 15 minutes.</summary>
    private readonly Dictionary<string, (int Times, long Next)> silent = [];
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
                list.Add(new Volume(letter, d.VolumeLabel, disk.Kind, d.TotalSize, d.TotalFreeSpace, disk.Model, disk.Kind == DriveKind.Ssd ? Temperature(letter, identity) : null, NumberOf(letter)));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* the drive went away */ }
        }
        return list;
    }

    /// <summary>
    /// The temperature Windows reads from an SSD, without extra rights. Hard disks are left out: they
    /// rarely answer here, and a question could wake them.
    /// </summary>
    private double? Temperature(string letter, string identity)
    {
        const uint QueryProperty = 0x2D1400;
        const int DeviceTemperature = 52, Head = 24, Entry = 16;
        if (Environment.TickCount64 < silent.GetValueOrDefault(identity).Next) return null;
        using SafeFileHandle h = CreateFileW($@"\\.\{letter}:", 0, 3, 0, 3, 0, 0);
        var question = new byte[12];
        var output = new byte[1024];
        BitConverter.TryWriteBytes(question, DeviceTemperature);
        if (!h.IsInvalid && DeviceIoControl(h, QueryProperty, question, question.Length, output, output.Length, out int n, 0) && n >= Head + Entry && BitConverter.ToUInt16(output, 12) > 0
            && BitConverter.ToInt16(output, Head + 2) is short celsius and > 0 and < 150)
        {
            silent.Remove(identity);
            return celsius;
        }
        int times = silent.GetValueOrDefault(identity).Times + 1;
        silent[identity] = (times, times < 3 ? 0 : Environment.TickCount64 + 15 * 60_000);
        return null;
    }

    /// <summary>
    /// The number of the physical disk joins a letter with the disk of the sensor service. Asked every
    /// time: a disk that was unplugged can come back with another number.
    /// </summary>
    private static int? NumberOf(string letter)
    {
        const uint DeviceNumber = 0x2D1080;
        using SafeFileHandle h = CreateFileW($@"\\.\{letter}:", 0, 3, 0, 3, 0, 0);
        var output = new byte[12];
        return !h.IsInvalid && DeviceIoControl(h, DeviceNumber, [], 0, output, output.Length, out int n, 0) ? DiskNumber.Read(output.AsSpan(0, Math.Clamp(n, 0, output.Length))) : null;
    }

    private static (DriveKind, string) Describe(string letter, DriveInfo drive)
    {
        if (drive.VolumeLabel.Contains("Google Drive", StringComparison.OrdinalIgnoreCase) ) return (DriveKind.Cloud, "");
        if (drive.DriveType == DriveType.Network) return (DriveKind.Network, "");
        using SafeFileHandle h = CreateFileW($@"\\.\{letter}:", 0, 3, 0, 3, 0, 0);
        if (h.IsInvalid) return (drive.DriveType == DriveType.Removable ? DriveKind.Removable : DriveKind.Cloud, "");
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
        // Sticks and memory cards: what they are made of says little about them.
        if (drive.DriveType == DriveType.Removable) return (DriveKind.Removable, model);
        // The kind does not depend on the name: some disks answer only one of the two questions.
        if (DeviceIoControl(h, QueryProperty, Query(SeekPenalty), 12, output, output.Length, out n, 0) && n >= 9) return (output[8] != 0 ? DriveKind.Hdd : DriveKind.Ssd, model);
        return (!described ? DriveKind.Cloud : bus == BusNvme ? DriveKind.Ssd : DriveKind.Hdd, model);
    }
}
