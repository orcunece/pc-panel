using System.Globalization;

namespace PcPanel.Core;

/// <summary>Numbers as Windows Explorer shows them: 1024-based units and the user's decimal sign.</summary>
public static class Format
{
    public const string None = "—";
    private const double GB = 1L << 30, TB = 1L << 40, MB = 1L << 20;

    /// <summary>Turkish writes the sign before the number.</summary>
    public static bool PercentFirst { get; set; }

    private static string Signed(string number) => PercentFirst ? "%" + number : number + "%";
    /// <summary>A number of at most three digits: 1.12, 96.5, 285, 1,104.</summary>
    private static string Three(double v) => v.ToString(Math.Round(v, 2) < 10 ? "0.00" : Math.Round(v, 1) < 100 ? "0.0" : "#,0", CultureInfo.CurrentCulture);
    private static string Two(double v) => v.ToString(Math.Round(v, 1) < 100 ? "0.0" : "#,0", CultureInfo.CurrentCulture);

    public static string Number(double? v) => v is double d ? Math.Round(d).ToString("0", CultureInfo.CurrentCulture) : None;
    public static string Percent(double? v) => v is double p ? Signed(Number(p)) : None;
    /// <summary>For very small shares: 0.12%.</summary>
    public static string Percent2(double v) => Signed(v.ToString("0.00", CultureInfo.CurrentCulture));
    public static string Percent1(double v) => Signed(Two(v));
    public static string Gigabytes(double bytes) => (bytes / GB).ToString("0.0", CultureInfo.CurrentCulture);
    /// <summary>MB as Explorer counts them, or millions of bits as networks are sold.</summary>
    private static double Speed(double bytes, bool megabits) => megabits ? bytes * 8 / 1e6 : bytes / MB;
    public static string Rate(double? bytesPerSecond, bool megabits = false) => bytesPerSecond is double b ? Three(Speed(b, megabits)) : None;
    /// <summary>Three digits: 0.42, 12.5.</summary>
    public static string Energy(double? kilowattHours) => kilowattHours is double k ? Three(k) : None;
    public static string Peak(double bytesPerSecond, bool megabits = false) => Two(Speed(bytesPerSecond, megabits));

    public static string Wind(double kilometers, bool miles) => Number(miles ? kilometers / 1.609344 : kilometers);
    public static string Rain(double millimeters, bool inches)
    {
        double v = inches ? millimeters / 25.4 : millimeters;
        return v.ToString(inches ? v < 1 ? "0.##" : "0.#" : v < 10 ? "0.#" : "0", CultureInfo.CurrentCulture);
    }

    /// <summary>16:08 or 4:08 PM; in Turkish the halves of the day are ÖÖ and ÖS.</summary>
    public static string Time(DateTime t, bool twelve, string language) => twelve ? t.ToString("h:mm ", CultureInfo.InvariantCulture) + Half(t, language) : t.ToString("HH:mm", CultureInfo.InvariantCulture);
    public static string Half(DateTime t, string language) => language == "tr" ? t.Hour < 12 ? "ÖÖ" : "ÖS" : t.Hour < 12 ? "AM" : "PM";
    /// <summary>With the day in front of it, in the order of the clock: 5.1. 16:08 or 1/5 4:08 PM.</summary>
    public static string DayTime(DateTime t, bool twelve, string language) => t.ToString(twelve && language != "tr" ? "M'/'d " : "d'.'M'.' ", CultureInfo.InvariantCulture) + Time(t, twelve, language);

    /// <summary>Three digits, cut and not rounded up, like Explorer: 571 GB, 1.30 TB, 4.68 TB.</summary>
    public static string Space(long bytes)
    {
        (double value, string unit) = bytes >= TB ? (bytes / TB, "TB") : bytes >= GB ? (bytes / GB, "GB") : (bytes / MB, "MB");
        int digits = value >= 100 ? 0 : value >= 10 ? 1 : 2;
        double factor = Math.Pow(10, digits);
        return (Math.Floor(value * factor) / factor).ToString("F" + digits, CultureInfo.CurrentCulture) + " " + unit;
    }

    public static double Degrees(double celsius, bool fahrenheit) => Math.Round(fahrenheit ? celsius * 1.8 + 32 : celsius);
    public static string Temperature(double? celsius, bool fahrenheit) => celsius is double c ? Degrees(c, fahrenheit).ToString("0", CultureInfo.CurrentCulture) + (fahrenheit ? "°F" : "°C") : None;
    public static string ShortTemperature(double? celsius, bool fahrenheit) => celsius is double c ? (Degrees(c, fahrenheit) + 0.0).ToString("0", CultureInfo.CurrentCulture).Replace('-', '\u2212') + "°" : None;
}
