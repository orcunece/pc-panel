using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using PcPanel.Core;

namespace PcPanel;

/// <summary>Opens Windows tools and folders for clicks on the panel.</summary>
internal static class Opener
{
    private static void Start(string file, string arguments = "")
    {
        try { Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true })?.Dispose(); }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException or InvalidOperationException) { Store.Log($"could not open {(Uri.TryCreate(file, UriKind.Absolute, out Uri? page) && !page.IsFile ? page.Scheme + ":" + page.Host : Path.GetFileName(file))}: {e.GetType().Name} {(e as Win32Exception)?.NativeErrorCode}"); }
    }

    public static void NewVersion() => Start(Updates.PageUrl);
    public static void OwnFolder() => Start(Store.Folder);
    public static void Tasks() => Start("taskmgr.exe");
    public static void Services() => Start("services.msc");
    public static void Network() => Start("control.exe", "/name Microsoft.NetworkAndSharingCenter");
    public static void Drive(string letter) => Start("explorer.exe", letter + @":\");
    public static void Forecast(City c) => Start(OpenMeteo.PageUrl(c));

    public static void Gpu()
    {
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string? own = new[] { @"AMD\CNext\CNext\RadeonSoftware.exe", @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe", @"Intel\Intel Graphics Software\IntelGraphicsSoftware.exe" }.Select(p => Path.Combine(programs, p)).FirstOrDefault(File.Exists);
        Start(own ?? "ms-settings:display-advancedgraphics");
    }

    public static void Aida()
    {
        foreach (Environment.SpecialFolder root in (Environment.SpecialFolder[])[Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles])
        {
            string folder = Path.Combine(Environment.GetFolderPath(root), "FinalWire");
            if (!Directory.Exists(folder)) continue;
            string? exe = Directory.EnumerateDirectories(folder).Select(d => Path.Combine(d, "aida64.exe")).FirstOrDefault(File.Exists);
            if (exe is not null) { Start(exe); return; }
        }
        // Not installed: show where it comes from.
        Start("https://www.aida64.com/downloads");
    }
}
