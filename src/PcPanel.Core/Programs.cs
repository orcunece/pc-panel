namespace PcPanel.Core;

public readonly record struct ProcessSample(int Id, long Started, string Name, long CpuTicks, long MemoryBytes);

/// <summary>Adds up all processes of a program and gives the largest users.</summary>
public sealed class ProgramRanking(int processors)
{
    // Parts of Windows, not programs. "Memory Compression" holds memory of other programs.
    private static readonly HashSet<string> Internal = new(StringComparer.OrdinalIgnoreCase) { "Memory Compression", "Registry", "Secure System", "System", "" };

    private Dictionary<(int, long), long> before = [];
    private TimeSpan at;

    public (IReadOnlyList<ProgramUse> Cpu, IReadOnlyList<ProgramUse> Memory) Update(IReadOnlyList<ProcessSample> samples, TimeSpan now, int count)
    {
        double elapsed = (now - at).Ticks * (double)processors;
        bool known = before.Count > 0 && elapsed > 0;
        var next = new Dictionary<(int, long), long>(samples.Count);
        var cpu = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var memory = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (ProcessSample p in samples)
        {
            if (p.Id == 0) continue;
            next[(p.Id, p.Started)] = p.CpuTicks;
            if (Internal.Contains(p.Name)) continue;
            string name = Display(p.Name);
            // A process id can be used again by a new process: the start time tells them apart.
            if (known) cpu[name] = cpu.GetValueOrDefault(name) + Math.Max(0, p.CpuTicks - before.GetValueOrDefault((p.Id, p.Started), p.CpuTicks)) / elapsed * 100;
            memory[name] = memory.GetValueOrDefault(name) + p.MemoryBytes;
        }
        before = next;
        at = now;
        return (Top(cpu, count), Top(memory, count));
    }

    private static IReadOnlyList<ProgramUse> Top(Dictionary<string, double> all, int count) =>
        [.. all.Where(p => p.Value > 0).OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase).Take(count).Select(p => new ProgramUse(p.Key, p.Value))];

    private static string Display(string name) => name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
}
