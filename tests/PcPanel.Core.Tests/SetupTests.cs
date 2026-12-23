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
    public void Knows_whether_anything_was_published()
    {
        Assert.Equal(new Version(0, 6, 0), Updates.Latest(new Uri(Tag + "v0.6.0")));
        Assert.Null(Updates.Latest(new Uri("https://github.com/orcunece/pc-panel/releases")));
    }

    [Fact]
    public void Older_settings_look_for_updates()
    {
        Assert.True(Settings.FromJson("""{"Theme":"Dusk"}""").LookForUpdates);
        Assert.False(Settings.FromJson("""{"LookForUpdates":false}""").LookForUpdates);
    }
}

public class ChangelogTests
{
    static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    [Fact]
    public void Both_languages_have_the_same_versions_and_points()
    {
        IReadOnlyList<Release> english = Changelog.Read(File.ReadAllText(Path.Combine(Root(), "CHANGES.md"))), turkish = Changelog.Read(File.ReadAllText(Path.Combine(Root(), "CHANGES.tr.md")));
        Assert.Equal(english.Select(r => (r.Version, r.Date, r.Points.Count)), turkish.Select(r => (r.Version, r.Date, r.Points.Count)));
        Assert.All(english, r => Assert.NotEmpty(r.Points));
        Assert.Equal(english.OrderByDescending(r => Version.Parse(r.Version)), english);
        // A new version needs its entry before it is built.
        Assert.Contains($"<Version>{english[0].Version}</Version>", File.ReadAllText(Path.Combine(Root(), "Directory.Build.props")));
    }

    [Fact]
    public void Other_lines_do_not_matter()
    {
        Release r = Assert.Single(Changelog.Read("# Title\r\n- before\r\n\r\n## 1.2.0 (2027-01-05)\r\n- one\r\ntext\r\n- two\r\n## broken\r\n"));
        Assert.Equal(("1.2.0", new DateOnly(2027, 1, 5)), (r.Version, r.Date));
        Assert.Equal(["one", "two"], r.Points);
    }
}

public class ReadmeTests
{
    static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    /// <summary>The parts between the headings, without the last one: it is for developers and in English only.</summary>
    static List<string> Parts(string file) => File.ReadAllText(Path.Combine(Root(), file)).Replace("\r", "").Split("\n## ").SkipLast(1).ToList();

    static IEnumerable<string> Found(string part, string what) => System.Text.RegularExpressions.Regex.Matches(part, what, System.Text.RegularExpressions.RegexOptions.Multiline).Select(m => m.Groups[1].Value).Order(StringComparer.Ordinal);

    /// <summary>Whether a translation is good is seen only by reading it. This finds what was added or left out in one language.</summary>
    [Fact]
    public void Both_languages_say_the_same()
    {
        List<string> english = Parts("README.md"), turkish = Parts("README.tr.md");
        Assert.Equal(english.Count, turkish.Count);
        foreach ((string e, string t) in english.Zip(turkish))
        {
            Assert.Equal(Found(e, @"^(\||- |\d\. )"), Found(t, @"^(\||- |\d\. )"));
            // Paragraphs, code and the targets of links, except those from one language to the other.
            Assert.Equal(e.Split("\n\n").Length, t.Split("\n\n").Length);
            Assert.Equal(Found(e, @"(`[^`\n]+`)"), Found(t, @"(`[^`\n]+`)"));
            Assert.Equal(Found(e, @"\]\(((?!README)[^)]+)\)"), Found(t, @"\]\(((?!README)[^)]+)\)"));
        }
        Assert.Contains("(README.tr.md)", english[0]);
        Assert.Contains("(README.md)", turkish[0]);
    }

    [Fact]
    public void Links_to_files_work()
    {
        foreach (string file in (string[])["README.md", "README.tr.md", "THIRD-PARTY.md", "SECURITY.md"])
            foreach (string to in Found(File.ReadAllText(Path.Combine(Root(), file)), @"\]\((?!https?:)([^)#]+)"))
                Assert.True(File.Exists(Path.Combine(Root(), to)), file + ": " + to);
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
