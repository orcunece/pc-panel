using System.Buffers.Binary;

namespace PcPanel.Core;

/// <summary>The memory modules as the board describes them.</summary>
/// <param name="Type">Such as DDR5; null when the board does not say.</param>
/// <param name="Speed">Transfers per second in millions, as the modules run now.</param>
/// <param name="Bytes">Size of each module.</param>
public sealed record MemoryModules(string? Type, int? Speed, IReadOnlyList<long> Bytes)
{
    /// <summary>"2 × 16 GB", or "1 × 16, 1 × 8 GB".</summary>
    public string? Sizes => Bytes.Count == 0 ? null : string.Join(", ", Bytes.GroupBy(b => b).OrderByDescending(g => g.Key).Select(g => $"{g.Count()} × {g.Key / (double)(1L << 30):0.#}")) + " GB";

    /// <summary>Reads the table Windows hands out under the name RSMB: eight bytes of its own, then the structures of SMBIOS.</summary>
    public static MemoryModules? Read(ReadOnlySpan<byte> table)
    {
        if (table.Length < 8) return null;
        ReadOnlySpan<byte> rest = table[8..];
        var sizes = new List<long>();
        string? type = null;
        int? speed = null;
        while (rest.Length >= 4 && rest[1] >= 4 && rest[1] <= rest.Length)
        {
            (byte kind, byte length) = (rest[0], rest[1]);
            ReadOnlySpan<byte> s = rest[..length];
            const byte Module = 17, End = 127;
            if (kind == End) break;
            if (kind == Module && SizeOf(s) is > 0 and long size)
            {
                sizes.Add(size);
                type ??= length > 0x12 ? Name(s[0x12]) : null;
                // The slowest module sets the pace of all.
                if (SpeedOf(s) is int v) speed = Math.Min(speed ?? v, v);
            }
            // Texts follow, each with a zero, and one more zero at the end.
            int at = length;
            while (at + 1 < rest.Length && (rest[at] != 0 || rest[at + 1] != 0)) at++;
            rest = at + 2 <= rest.Length ? rest[(at + 2)..] : [];
        }
        return sizes.Count == 0 ? null : new MemoryModules(type, speed, sizes);
    }

    private static ushort Word(ReadOnlySpan<byte> s, int at) => at + 2 <= s.Length ? BinaryPrimitives.ReadUInt16LittleEndian(s[at..]) : (ushort)0;
    private static uint Long(ReadOnlySpan<byte> s, int at) => at + 4 <= s.Length ? BinaryPrimitives.ReadUInt32LittleEndian(s[at..]) : 0;

    private static long SizeOf(ReadOnlySpan<byte> s) => Word(s, 0x0C) switch
    {
        0 or 0xFFFF => 0,
        0x7FFF => (long)(Long(s, 0x1C) & 0x7FFFFFFF) << 20,
        ushort v when (v & 0x8000) != 0 => (long)(v & 0x7FFF) << 10,
        ushort v => (long)v << 20,
    };

    /// <summary>The speed the module runs at; only without it the speed it could have.</summary>
    private static int? SpeedOf(ReadOnlySpan<byte> s)
    {
        foreach ((int at, int more) in ((int, int)[])[(0x20, 0x58), (0x15, 0x54)])
            if (Word(s, at) is > 0 and ushort v) return v != 0xFFFF ? v : Long(s, more) is > 0 and uint large ? (int)(large & 0x7FFFFFFF) : null;
        return null;
    }

    private static string? Name(byte type) => type switch
    {
        0x12 => "DDR", 0x13 => "DDR2", 0x18 => "DDR3", 0x1A => "DDR4", 0x1B => "LPDDR", 0x1C => "LPDDR2", 0x1D => "LPDDR3", 0x1E => "LPDDR4", 0x20 => "HBM", 0x21 => "HBM2", 0x22 => "DDR5", 0x23 => "LPDDR5", 0x24 => "HBM3", _ => null,
    };
}
