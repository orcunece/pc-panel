using System.Globalization;

namespace PcPanel.Core;

/// <summary>Numbers as Windows Explorer shows them: 1024-based units and the user's decimal sign.</summary>
public static class Format
{
    public const string None = "—";
    private const double GB = 1L << 30, TB = 1L << 40, MB = 1L << 20;

    public static string Percent(double? v) => v is double p ? Math.Round(p).ToString("0", CultureInfo.CurrentCulture) + "%" : None;
    public static string Percent1(double v) => v.ToString("0.0", CultureInfo.CurrentCulture) + "%";
    public static string Gigabytes(double bytes) => (bytes / GB).ToString("0.0", CultureInfo.CurrentCulture);
    public static string Rate(double? bytesPerSecond) => bytesPerSecond is double b ? (b / MB).ToString("0.00", CultureInfo.CurrentCulture) : None;
    public static string Rate1(double bytesPerSecond) => (bytesPerSecond / MB).ToString("0.0", CultureInfo.CurrentCulture);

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
    public static string ShortTemperature(double celsius, bool fahrenheit) => (Degrees(celsius, fahrenheit) + 0.0).ToString("0", CultureInfo.CurrentCulture) + "°";
}
