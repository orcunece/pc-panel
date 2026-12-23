using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using PcPanel.Core;

namespace PcPanel;

/// <summary>Opens Windows tools and folders for clicks on the panel.</summary>
internal static class Opener
{
    private static void Start(string file, string arguments = "", string? folder = null, string? kind = null)
    {
        try { Process.Start(new ProcessStartInfo(file, arguments) { UseShellExecute = true, WorkingDirectory = folder ?? "" })?.Dispose(); }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException or InvalidOperationException) { Store.Log($"could not open {kind ?? (Uri.TryCreate(file, UriKind.Absolute, out Uri? page) && !page.IsFile ? page.Scheme + ":" + page.Host : Path.GetFileName(file))}: {e.GetType().Name} {(e as Win32Exception)?.NativeErrorCode}"); }
    }

    /// <summary>A tool of Windows with its whole path, so that no other program of that name is found first.</summary>
    private static string Tool(string name) => Path.Combine(Environment.SystemDirectory, name);

    public static void NewVersion() => Start(Updates.PageUrl);
    public static void OwnFolder() => Start(Store.Folder);
    /// <summary>What a person chose for a card, see <see cref="ClickTargets"/>. False: the program or folder is not there.</summary>
    public static async Task<bool> Open(string target, string letter, City? city)
    {
        // What the person chose is not named in the log: the diagnostics promise that.
        if (ClickTargets.PathOf(target) is string path)
        {
            if (!await Exists(path)) return false;
            // A program often looks for its files beside itself.
            Start(path, folder: Path.GetDirectoryName(path), kind: "a program or folder of the person");
            return true;
        }
        if (target.StartsWith(ClickTargets.Web, StringComparison.Ordinal)) { Start(target[ClickTargets.Web.Length..], kind: "a web page of the person"); return true; }
        switch (target)
        {
            case "taskmgr": Tasks(); break;
            case "resmon": Start(Tool("resmon.exe")); break;
            case "maker": Gpu(); break;
            case "display": Start("ms-settings:display"); break;
            case "powersettings": Start("ms-settings:powersleep"); break;
            case "netcenter": Network(); break;
            case "netsettings": Start("ms-settings:network-status"); break;
            case "storage": Start("ms-settings:storagesense"); break;
            case "explorer" when letter.Length == 1: Drive(letter); break;
            case "forecast" when city is not null: Forecast(city); break;
        }
        return true;
    }

    /// <summary>Asked beside the panel: a sleeping disk or a server that is off can take seconds.</summary>
    public static Task<bool> Exists(string path) => Task.Run(() => File.Exists(path) || Directory.Exists(path));

    public static void Tasks() => Start(Tool("taskmgr.exe"));
    public static void Services() => Start(Tool("services.msc"));
    public static void Network() => Start(Tool("control.exe"), "/name Microsoft.NetworkAndSharingCenter");
    public static void Drive(string letter) => Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), letter + @":\");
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
