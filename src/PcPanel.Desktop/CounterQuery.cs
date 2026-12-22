using System.Runtime.InteropServices;

namespace PcPanel.Desktop;

/// <summary>Performance counters of Windows with all their instances, by English name on any language.</summary>
public sealed unsafe class CounterQuery : IDisposable
{
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct Item { [FieldOffset(0)] public char* Name; [FieldOffset(8)] public uint Status; [FieldOffset(16)] public double Value; }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhOpenQueryW(string? source, nint user, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhAddEnglishCounterW(nint query, string path, nint user, out nint counter);
    [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] private static extern uint PdhGetFormattedCounterArrayW(nint counter, uint format, ref uint size, out uint count, byte* items);
    [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(nint query);

    private const uint DoubleWithoutCap = 0x8200;
    private readonly nint query;
    private readonly Dictionary<string, nint> counters = [];

    /// <param name="paths">A counter this Windows does not have gives no values.</param>
    public CounterQuery(params string[] paths)
    {
        if (PdhOpenQueryW(null, 0, out query) != 0) { query = 0; return; }
        foreach (string path in paths) if (PdhAddEnglishCounterW(query, path, 0, out nint counter) == 0) counters[path] = counter;
    }

    public bool Collect() => query != 0 && counters.Count > 0 && PdhCollectQueryData(query) == 0;

    public List<(string Name, double Value)> Read(string path)
    {
        var list = new List<(string, double)>();
        if (!counters.TryGetValue(path, out nint counter)) return list;
        uint size = 0;
        _ = PdhGetFormattedCounterArrayW(counter, DoubleWithoutCap, ref size, out _, null);
        if (size == 0) return list;
        // Instances can be added between the two calls.
        size += 4096;
        fixed (byte* buffer = new byte[size])
        {
            if (PdhGetFormattedCounterArrayW(counter, DoubleWithoutCap, ref size, out uint count, buffer) != 0) return list;
            // Status 0 and 1 are valid; the first sample of a counter has no value yet.
            for (int i = 0; i < count; i++) if (((Item*)buffer)[i].Status <= 1) list.Add((new string(((Item*)buffer)[i].Name), ((Item*)buffer)[i].Value));
        }
        return list;
    }

    public void Dispose()
    {
        if (query != 0) _ = PdhCloseQuery(query);
    }
}
