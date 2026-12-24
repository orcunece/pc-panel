using System.Reflection;

namespace PcPanel.Core;

/// <summary>Finds out whether a newer version was published.</summary>
public static class Updates
{
    /// <summary>The page of all releases. From the project file: only a build for trying the update out has another one.</summary>
    public static string Root { get; } = typeof(Updates).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "UpdateRoot").Value!;
    public static string PageUrl => Root + "/latest";
    public static string FileUrl(string version) => $"{Root}/download/v{version}/PcPanel-Setup-{version}.exe";

    /// <summary>
    /// The page of the newest version answers with the address of that version, such as
    /// .../releases/tag/v0.7.0. Null when there is none, when it is not newer or when the answer is something else.
    /// </summary>
    public static string? Newer(Uri? answer, string current) => Latest(answer) is Version found && Parse(current) is Version mine && found > mine ? found.ToString(3) : null;

    /// <summary>The version in the answer. Null when nothing was published, or when the answer is something else.</summary>
    public static Version? Latest(Uri? answer)
    {
        string before = Root + "/tag/";
        if (answer is not { IsAbsoluteUri: true } || !answer.AbsoluteUri.StartsWith(before, StringComparison.OrdinalIgnoreCase)) return null;
        return Parse(answer.AbsoluteUri[before.Length..]);
    }

    /// <summary>Only plain versions with three numbers; a trial version such as 0.7.0-beta is not offered.</summary>
    private static Version? Parse(string text) =>
        Version.TryParse(text.TrimStart('v', 'V'), out Version? v) && v is { Build: >= 0, Revision: < 0 } ? v : null;
}
