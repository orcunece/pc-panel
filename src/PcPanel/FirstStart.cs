using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PcPanel.Core;
using PcPanel.Desktop;
using static PcPanel.SettingsWindow;
using static PcPanel.Texts;

namespace PcPanel;

/// <summary>The first start on this account: language, city or no weather, start with Windows, look for new versions.</summary>
internal sealed class FirstStart : Window
{
    private readonly WeatherService weather = new();
    private readonly Settings settings;
    private readonly Border page = new() { Padding = new Thickness(28, 24, 28, 24) };
    private City? city;

    /// <summary>The person chose; otherwise the window was closed and asks again next time.</summary>
    public bool Finished { get; private set; }

    public FirstStart(Settings settings)
    {
        this.settings = settings;
        settings.Language = Texts.Language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";
        settings.FromRegion(RegionInfo.CurrentRegion.IsMetric, CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern);
        SettingsWindow.Dress(this);
        Width = 640;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.CanMinimize;
        Icon = TrayIcon.Picture();
        Content = page;
        Closed += (_, _) => weather.Dispose();
        Build();
    }

    private void Build()
    {
        Title = "PC Panel";
        FrameworkElement chosen = city is City c
            ? new DockPanel { LastChildFill = false, Children = { Label(c.Name, 15, true), Gap(Push(T("Choose another city"), () => { city = null; Build(); }), left: 14) } }
            : Stack(8, Quiet(T("Search for your city and choose it, or go on without weather.")), CitySearch(weather, settings.Language, T("Name of the city"), found => { city = found; Build(); }, Math.Max(80, SystemParameters.WorkArea.Height - 500)));
        Button show = Push(T("Show the panel"), () => Finish(true), "Primary");
        show.IsEnabled = city is not null;
        DockPanel.SetDock(show, Dock.Right);
        var buttons = new DockPanel { LastChildFill = false, Children = { show, Push(T("Without weather"), () => Finish(false)) } };
        page.Child = Stack(18,
            Label(T("Welcome to PC Panel"), 25, true),
            Quiet(T("Two choices, then the panel is ready. Everything can be changed later in the settings.")),
            Choice(T("Language"), settings.Language, [("en", "English"), ("tr", "Türkçe")], v => { settings.Language = Texts.Language = v; Build(); }),
            Stack(8, Label(T("City for the weather"), 15, true), chosen),
            Stack(0,
                Check(T("Start with Windows"), settings.StartWithWindows, v => settings.StartWithWindows = v),
                Check(T("Tell me about new versions"), settings.LookForUpdates, v => settings.LookForUpdates = v)),
            Gap(buttons, 8));
    }

    private void Finish(bool withWeather)
    {
        if (withWeather && city is not null) settings.Cities = [city]; else settings.Hidden.Add("weather");
        Finished = true;
        Close();
    }

    /// <summary>The contents as a picture source for <see cref="Demo"/>.</summary>
    public FrameworkElement Picture(string language, City? chosen)
    {
        (settings.Language, Texts.Language, city) = (language, language, chosen);
        Build();
        Content = null;
        return DressPicture(page);
    }
}
