namespace PcPanel.Core;

/// <summary>
/// What PC Panel itself uses: the panel and its sensor service. Fed from the list of processes that is read for the programs
/// anyway, and only while Details is open. The use of the processor is the average of up to one minute, because Windows counts
/// in steps that are larger than what the panel uses in a few seconds.
/// </summary>
public sealed class OwnUse(int processors, int panel)
{
    /// <param name="Cpu">Share of the whole processor in percent; null until there is a second look.</param>
    /// <param name="Bytes">Memory as Task Manager shows it; null when Windows does not say.</param>
    public readonly record struct Part(double? Cpu, long? Bytes);

    private static readonly TimeSpan Window = TimeSpan.FromSeconds(60);
    private readonly List<(TimeSpan At, ProcessSample? Panel, ProcessSample? Service)> looks = [];

    public bool Empty => looks.Count == 0;
    public Part? Panel => Between(l => l.Panel);
    /// <summary>Null when the service does not run.</summary>
    public Part? Service => Between(l => l.Service);

    public void Clear() => looks.Clear();

    /// <param name="service">The process Windows runs as the service: the program that sets it up has the same name.</param>
    public void Add(IReadOnlyList<ProcessSample> all, int? service, TimeSpan now)
    {
        ProcessSample? Find(int? id) => id is > 0 ? all.Where(p => p.Id == id).Select(p => (ProcessSample?)p).FirstOrDefault() : null;
        looks.Add((now, Find(panel), Find(service)));
        // The first look inside the window stays as the start of the average.
        while (looks.Count > 2 && now - looks[1].At >= Window) looks.RemoveAt(0);
    }

    private Part? Between(Func<(TimeSpan At, ProcessSample? Panel, ProcessSample? Service), ProcessSample?> pick)
    {
        if (looks.Count == 0 || pick(looks[^1]) is not ProcessSample last) return null;
        // Only looks at the same process: a service that was started again begins at zero.
        foreach (var look in looks)
        {
            if (pick(look) is not ProcessSample first || (first.Id, first.Started) != (last.Id, last.Started)) continue;
            double passed = (looks[^1].At - look.At).Ticks * (double)processors;
            return new Part(passed > 0 ? Math.Clamp(100 * Math.Max(0, last.CpuTicks - first.CpuTicks) / passed, 0, 100) : null, last.MemoryBytes > 0 ? last.MemoryBytes : null);
        }
        return null;
    }
}
