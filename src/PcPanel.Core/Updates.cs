namespace PcPanel.Core;

/// <summary>Finds out whether a newer version was published.</summary>
public static class Updates
{
    public const string PageUrl = "https://github.com/orcunece/pc-panel/releases/latest";

    /// <summary>
    /// The page of the newest version answers with the address of that version, such as
    /// .../releases/tag/v0.7.0. Null when there is none, when it is not newer or when the answer is something else.
    /// </summary>
    public static string? Newer(Uri? answer, string current) => Latest(answer) is Version found && Parse(current) is Version mine && found > mine ? found.ToString(3) : null;

    /// <summary>The version in the answer. Null when nothing was published, or when the answer is something else.</summary>
    public static Version? Latest(Uri? answer)
    {
        const string Before = "/releases/tag/";
        if (answer is not { IsAbsoluteUri: true, Scheme: "https", Host: "github.com" }) return null;
        int at = answer.AbsolutePath.IndexOf(Before, StringComparison.OrdinalIgnoreCase);
        if (at < 0) return null;
        return Parse(answer.AbsolutePath[(at + Before.Length)..]);
    }

    /// <summary>Only plain versions with three numbers; a trial version such as 0.7.0-beta is not offered.</summary>
    private static Version? Parse(string text) =>
        Version.TryParse(text.TrimStart('v', 'V'), out Version? v) && v is { Build: >= 0, Revision: < 0 } ? v : null;
}
