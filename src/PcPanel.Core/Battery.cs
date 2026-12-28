namespace PcPanel.Core;

/// <summary>Held: plugged in, not full and not charging, because the maker stops at 80% or the charger is too weak.</summary>
public enum BatteryState { Draining, Charging, Full, Held }

/// <summary>What Windows says about all batteries of the PC together. Null: it does not say.</summary>
/// <param name="Watts">Out of the battery or into it, always positive.</param>
/// <param name="Holds">Watt hours in it now.</param>
/// <param name="Full">Watt hours when it is full, today.</param>
/// <param name="New">Watt hours when it was new.</param>
public sealed record BatteryReading(double Percent, bool Plugged, bool Charging, double? Watts = null, double? Holds = null, double? Full = null, double? New = null, int? Cycles = null);

/// <param name="Left">Until it is empty, or full while it charges. Null while that is not known.</param>
public sealed record BatteryInfo(BatteryState State, double Percent, TimeSpan? Left, double? Watts, double? Full, double? New, int? Cycles)
{
    /// <summary>What is left of the size it had when it was new, in percent. A new one can hold a little more than its maker says.</summary>
    public double? Health => Full is double now && New is double then ? Math.Min(100, 100 * now / then) : null;

    /// <summary>The PC runs out of it: only then a low one is worth a warning.</summary>
    public Level Level => State != BatteryState.Draining ? Level.Ok : Percent <= Red ? Level.Red : Percent <= Yellow ? Level.Amber : Level.Ok;

    public const int Yellow = 15, Red = 7;
}

/// <summary>Finds the time that is left from the watts of the last minutes: those of one moment would let it jump.</summary>
public sealed class BatteryWatch
{
    private static readonly TimeSpan Past = TimeSpan.FromMinutes(5), Enough = TimeSpan.FromSeconds(30), Longest = TimeSpan.FromHours(48);
    /// <summary>Many batteries stop a little below 100 and call that full.</summary>
    private const double AsGoodAsFull = 95;
    private readonly List<(TimeSpan At, double Watts)> rates = [];
    private BatteryState? before;

    public BatteryInfo Update(BatteryReading r, TimeSpan now)
    {
        BatteryState state = !r.Plugged ? BatteryState.Draining : r.Charging ? BatteryState.Charging : r.Percent >= AsGoodAsFull ? BatteryState.Full : BatteryState.Held;
        // Another direction has other watts.
        if (state != before) rates.Clear();
        before = state;
        rates.RemoveAll(x => now - x.At > Past);
        bool flows = state is BatteryState.Draining or BatteryState.Charging;
        double? watts = flows && r.Watts > 0 ? r.Watts : null;
        if (watts is double w) rates.Add((now, w));
        double? hours = !flows || rates.Count == 0 || now - rates[0].At < Enough ? null : (state == BatteryState.Charging ? r.Full - r.Holds : r.Holds) / rates.Average(x => x.Watts);
        TimeSpan? left = hours is > 0 and double h && h <= Longest.TotalHours ? Rounded(TimeSpan.FromHours(h)) : null;
        return new BatteryInfo(state, Math.Clamp(r.Percent, 0, 100), left, watts, r.Full, r.New, r.Cycles is > 0 ? r.Cycles : null);
    }

    /// <summary>Whole minutes, from one hour on steps of five: it is an estimate and should look like one.</summary>
    private static TimeSpan Rounded(TimeSpan t)
    {
        double step = t.TotalMinutes < 60 ? 1 : 5;
        return TimeSpan.FromMinutes(Math.Max(1, Math.Round(t.TotalMinutes / step) * step));
    }
}

/// <summary>Numbers as Windows gives them, in milliwatts and milliwatt hours.</summary>
public static class BatteryNumbers
{
    private const uint Unknown = 0xFFFFFFFF;
    private const int UnknownRate = int.MinValue;

    /// <summary>Some batteries count in shares of 100 and not in watt hours: such a number says nothing about watts.</summary>
    /// <param name="relative">The battery says that it counts so.</param>
    public static double? WattHours(uint value, bool relative = false) => relative || value is 0 or Unknown ? null : value / 1000.0;

    /// <summary>Negative while it drains. The sign must fit: just after the plug was pulled the number can still be the old one.</summary>
    public static double? Watts(int rate, bool drains, bool relative = false) => relative || rate is 0 or UnknownRate || rate < 0 != drains ? null : Math.Abs((double)rate) / 1000;
}
