namespace PcPanel.Core;

/// <summary>
/// When to look again for a disk the sensor library left out. It asks each disk once at the start; one that does not answer in
/// that moment, for example because another program asks it too, would stay without a temperature until the service starts again.
/// </summary>
public sealed class DiskSearch
{
    private const long Second = 1000, Minute = 60 * Second;
    /// <summary>Before each next look. The last one repeats: some disks never answer, and asking must cost nothing worth a word.</summary>
    private static readonly long[] Waits = [10 * Second, Minute, 5 * Minute, 30 * Minute, 60 * Minute];

    private readonly HashSet<int> missed = [];
    private long? next;
    private int looks;

    public bool Due(long now)
    {
        next ??= now + Waits[0];
        return now >= next;
    }

    /// <param name="windows">Numbers of the disks inside the PC that Windows has.</param>
    /// <param name="found">Numbers of the disks the library has.</param>
    /// <returns>Disks to look for now, those that are missing for the first time, and those that are there again.</returns>
    public (IReadOnlyList<int> Missing, IReadOnlyList<int> New, IReadOnlyList<int> Back) Compare(long now, IEnumerable<int> windows, IReadOnlyCollection<int> found)
    {
        int[] missing = [.. windows.Except(found).Order()], fresh = [.. missing.Except(missed)], back = [.. missed.Intersect(found).Order()];
        missed.Clear();
        missed.UnionWith(missing);
        // Another disk is missing than before: it gets the short times too.
        looks = missing.Length == 0 ? Waits.Length - 1 : fresh.Length > 0 ? 1 : Math.Min(looks + 1, Waits.Length - 1);
        next = now + Waits[looks];
        return (missing, fresh, back);
    }
}
