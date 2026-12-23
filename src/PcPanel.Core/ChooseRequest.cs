using System.Globalization;

namespace PcPanel.Core;

/// <summary>What the panel asks its short second process for: the window of Windows for choosing a program or a folder.</summary>
/// <param name="Owner">The window that waits for the answer; the other one stays above it.</param>
/// <param name="X">Place and size of the waiting window, in pixels of the display.</param>
public sealed record ChooseRequest(bool Folder, long Owner, int X, int Y, int Width, int Height, string Language, string Title)
{
    public const string Argument = "--choose";

    public IReadOnlyList<string> ToArguments() =>
        [Argument, Folder ? "folder" : "program", .. new[] { Owner, X, Y, Width, Height }.Select(n => n.ToString(CultureInfo.InvariantCulture)), Language, Title];

    /// <returns>Null when these are not the arguments of a request.</returns>
    public static ChooseRequest? From(IReadOnlyList<string> arguments)
    {
        if (arguments is not [Argument, "folder" or "program", _, _, _, _, _, string language, string title]) return null;
        static bool Whole(string text, out int n) => int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n);
        return long.TryParse(arguments[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long owner)
            && Whole(arguments[3], out int x) && Whole(arguments[4], out int y) && Whole(arguments[5], out int width) && Whole(arguments[6], out int height)
            ? new ChooseRequest(arguments[1] == "folder", owner, x, y, width, height, language, title) : null;
    }
}
