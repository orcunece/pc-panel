using System.Runtime.InteropServices;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>
/// How busy each drive is, by its letter, from the performance counters of Windows. Reading them does
/// not touch the disks, so a sleeping disk stays asleep.
/// </summary>
public sealed class DiskCounters : IDisposable
{
    [StructLayout(LayoutKind.Explicit, Size = 16)]
    private struct Value { [FieldOffset(0)] public uint Status; [FieldOffset(8)] public double Double; }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhOpenQueryW(string? source, nint user, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhAddEnglishCounterW(nint query, string path, nint user, out nint counter);
    [DllImport("pdh.dll")] private static extern uint PdhRemoveCounter(nint counter);
    [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] private static extern uint PdhGetFormattedCounterValue(nint counter, uint format, out uint type, out Value value);
    [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(nint query);

    private const uint FormatDouble = 0x200, NoCap = 0x8000;
    private readonly Dictionary<string, (nint Counter, History History)> drives = [];
    private readonly nint query;

    public DiskCounters()
    {
        if (PdhOpenQueryW(null, 0, out query) != 0) query = 0;
    }

    /// <returns>One minute per drive letter. A drive Windows does not count is left out.</returns>
    public IReadOnlyDictionary<string, History> Read(IEnumerable<string> letters, int seconds)
    {
        if (query == 0) return new Dictionary<string, History>();
        HashSet<string> wanted = [.. letters];
        foreach (string gone in drives.Keys.Where(l => !wanted.Contains(l)).ToList())
        {
            _ = PdhRemoveCounter(drives[gone].Counter);
            drives.Remove(gone);
        }
        foreach (string letter in wanted.Where(l => !drives.ContainsKey(l)))
            if (PdhAddEnglishCounterW(query, $@"\LogicalDisk({letter}:)\% Idle Time", 0, out nint counter) == 0) drives[letter] = (counter, new History());
        if (drives.Count == 0) return new Dictionary<string, History>();
        bool collected = PdhCollectQueryData(query) == 0;
        foreach ((nint counter, History history) in drives.Values)
        {
            // Status 0 and 1 are valid; the first sample of a counter has no value yet.
            double? idle = collected && PdhGetFormattedCounterValue(counter, FormatDouble | NoCap, out _, out Value v) == 0 && v.Status <= 1 ? v.Double : null;
            history.Add(DiskActivity.FromIdle(idle), seconds);
        }
        return drives.Where(d => d.Value.History.Values.Any(v => v is not null)).ToDictionary(d => d.Key, d => d.Value.History);
    }

    public void Dispose()
    {
        if (query != 0) _ = PdhCloseQuery(query);
    }
}
