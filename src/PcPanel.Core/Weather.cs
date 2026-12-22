using System.Globalization;
using System.Text.Json;

namespace PcPanel.Core;

public enum Sky { Sun, Part, Cloud, Fog, Rain, Snow, Thunder }

public sealed record DayForecast(DateOnly Date, Sky Sky, double High, double Low);

public sealed record WeatherReport(DateTimeOffset Fetched, double Now, double FeelsLike, double Humidity, double Wind, double RainToday, Sky Sky, bool Night, TimeOnly? Sunset, IReadOnlyList<DayForecast> Days);

/// <summary>Weather and city search from Open-Meteo (free, no key; data CC BY 4.0).</summary>
public static class OpenMeteo
{
    private static string N(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    public static string ForecastUrl(City c) =>
        $"https://api.open-meteo.com/v1/forecast?latitude={N(c.Latitude)}&longitude={N(c.Longitude)}&timezone={Uri.EscapeDataString(c.TimeZone)}&forecast_days=6" +
        "&current=temperature_2m,apparent_temperature,relative_humidity_2m,wind_speed_10m,weather_code,is_day" +
        "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_sum,sunset";

    public static string SearchUrl(string name, string language) =>
        $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(name.Trim())}&count=8&language={language}";

    public static string PageUrl(City c) => $"https://www.yr.no/en/forecast/daily-table/{N(c.Latitude)},{N(c.Longitude)}";

    public static WeatherReport? ParseForecast(string json, DateTimeOffset fetched)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement cur = doc.RootElement.GetProperty("current"), day = doc.RootElement.GetProperty("daily");
            JsonElement times = day.GetProperty("time");
            var days = new List<DayForecast>();
            for (int i = 0; i < times.GetArrayLength(); i++)
                days.Add(new(DateOnly.Parse(times[i].GetString()!, CultureInfo.InvariantCulture), SkyOf(day.GetProperty("weather_code")[i].GetInt32()),
                    day.GetProperty("temperature_2m_max")[i].GetDouble(), day.GetProperty("temperature_2m_min")[i].GetDouble()));
            return new WeatherReport(fetched, cur.GetProperty("temperature_2m").GetDouble(), cur.GetProperty("apparent_temperature").GetDouble(),
                cur.GetProperty("relative_humidity_2m").GetDouble(), cur.GetProperty("wind_speed_10m").GetDouble(), day.GetProperty("precipitation_sum")[0].GetDouble(),
                SkyOf(cur.GetProperty("weather_code").GetInt32()), cur.GetProperty("is_day").GetInt32() == 0,
                // Far north there may be no sunset at all.
                DateTime.TryParse(day.GetProperty("sunset")[0].GetString(), CultureInfo.InvariantCulture, out DateTime sunset) ? TimeOnly.FromDateTime(sunset) : null, days);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IndexOutOfRangeException or ArgumentNullException) { return null; }
    }

    public static IReadOnlyList<(City City, string Place)> ParseSearch(string json)
    {
        var found = new List<(City, string)>();
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("results", out JsonElement results)) return found;
            foreach (JsonElement r in results.EnumerateArray())
            {
                string Text(string key) => r.TryGetProperty(key, out JsonElement e) ? e.GetString() ?? "" : "";
                string name = Text("name");
                if (name.Length == 0 || Text("timezone").Length == 0) continue;
                var city = new City { Name = name, Short = ShortName(name), Latitude = r.GetProperty("latitude").GetDouble(), Longitude = r.GetProperty("longitude").GetDouble(), TimeZone = Text("timezone") };
                found.Add((city, string.Join(", ", new[] { Text("admin1"), Text("country") }.Where(p => p.Length > 0 && p != name))));
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { }
        return found;
    }

    public static string ShortName(string name) => new string([.. name.Where(char.IsLetter).Take(3)]).ToUpperInvariant();

    /// <summary>WMO weather codes.</summary>
    public static Sky SkyOf(int code) => code switch
    {
        0 or 1 => Sky.Sun, 2 => Sky.Part, 3 => Sky.Cloud, 45 or 48 => Sky.Fog,
        (>= 51 and <= 67) or (>= 80 and <= 82) => Sky.Rain, (>= 71 and <= 77) or 85 or 86 => Sky.Snow, >= 95 => Sky.Thunder,
        _ => Sky.Cloud,
    };

    /// <summary>The days from today on, in the city's own time: yesterday's forecast never shows as today.</summary>
    public static IReadOnlyList<DayForecast> Upcoming(WeatherReport report, DateOnly today, int count) =>
        [.. report.Days.Where(d => d.Date >= today).Take(count)];
}
