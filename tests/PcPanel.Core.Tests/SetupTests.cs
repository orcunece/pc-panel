using PcPanel.Core;
using Xunit;

public class UpdatesTests
{
    const string Tag = "https://github.com/orcunece/pc-panel/releases/tag/";

    [Theory]
    [InlineData(Tag + "v0.7.0", "0.7.0")]
    [InlineData(Tag + "0.6.1", "0.6.1")]
    [InlineData(Tag + "v0.10.0", "0.10.0")]
    [InlineData(Tag + "v0.6.0", null)]
    [InlineData(Tag + "v0.5.9", null)]
    [InlineData(Tag + "v0.7.0-beta", null)]
    [InlineData(Tag + "v0.7", null)]
    [InlineData(Tag + "v0.7.0.1", null)]
    [InlineData(Tag, null)]
    [InlineData("https://github.com/orcunece/pc-panel/releases", null)]
    [InlineData("https://github.com/login", null)]
    [InlineData("https://example.com/releases/tag/v9.0.0", null)]
    [InlineData("http://github.com/orcunece/pc-panel/releases/tag/v9.0.0", null)]
    public void Only_a_newer_published_version_counts(string answer, string? expected) => Assert.Equal(expected, Updates.Newer(new Uri(answer), "0.6.0"));

    [Fact]
    public void No_answer_is_no_news()
    {
        Assert.Null(Updates.Newer(null, "0.6.0"));
        Assert.Null(Updates.Newer(new Uri("/releases/tag/v9.0.0", UriKind.Relative), "0.6.0"));
        Assert.Null(Updates.Newer(new Uri(Tag + "v9.0.0"), ""));
    }

    [Fact]
    public void Older_settings_look_for_updates()
    {
        Assert.True(Settings.FromJson("""{"Theme":"Dusk"}""").LookForUpdates);
        Assert.False(Settings.FromJson("""{"LookForUpdates":false}""").LookForUpdates);
    }
}

public class SensorSetupTests
{
    [Fact]
    public void Only_the_expected_file_is_right()
    {
        Assert.Equal(64, PawnIoFile.Sha256.Length);
        Assert.False(PawnIoFile.IsRight([]));
        Assert.False(PawnIoFile.IsRight([1, 2, 3]));
        Assert.Contains("/" + PawnIoFile.Version + "/", PawnIoFile.Url);
    }

    [Fact]
    public void Exit_codes_of_the_driver_setup()
    {
        Assert.Null(PawnIoFile.Problem(0));
        Assert.Equal(SensorSetup.Restart, PawnIoFile.Problem(3010));
        Assert.Equal(SensorSetup.DriverFailed, PawnIoFile.Problem(5));
    }

    /// <summary>The setup script reads the same numbers.</summary>
    [Fact]
    public void Numbers_stay_the_same() => Assert.Equal([0, 1, 10, 11, 20, 21, 22, 30, 3010], Enum.GetValues<SensorSetup>().Select(s => (int)s).Order());
}
