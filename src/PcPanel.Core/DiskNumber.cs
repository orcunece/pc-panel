using System.Buffers.Binary;

namespace PcPanel.Core;

/// <summary>
/// Reads what Windows answers to "which device is this drive" (STORAGE_DEVICE_NUMBER: kind, number, partition). Only a real
/// disk has a number that means something here: a cloud drive has a virtual device of another kind, whose number 0 is not
/// the first disk of the PC.
/// </summary>
public static class DiskNumber
{
    private const int Disk = 7;

    public static int? Read(ReadOnlySpan<byte> answer) =>
        answer.Length >= 12 && BinaryPrimitives.ReadInt32LittleEndian(answer) == Disk && BinaryPrimitives.ReadInt32LittleEndian(answer[4..]) is >= 0 and int number ? number : null;
}
