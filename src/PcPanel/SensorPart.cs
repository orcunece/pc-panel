using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using PcPanel.Core;

namespace PcPanel;

/// <summary>Adds and removes the sensor service from the settings, and starts an update. Windows asks for administrator rights.</summary>
internal static class SensorPart
{
    private static readonly string Exe = Path.Combine(AppContext.BaseDirectory, "PcPanel.Sensors.exe");

    /// <summary>
    /// Only the installed panel can do this: an administrator must not start a file that a normal user could have changed.
    /// </summary>
    public static bool Possible { get; } = Exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && File.Exists(Exe);

    /// <returns>Null when the person said no to Windows.</returns>
    public static async Task<SensorSetup?> Run(bool install)
    {
        var result = (SensorSetup?)await Start(install ? "--install" : "--remove");
        if (result is not null) Store.Log($"sensor service {(install ? "install" : "remove")}: {result}");
        return result;
    }

    /// <summary>Hands the downloaded files to the part with administrator rights, which checks them again and starts the setup program.</summary>
    /// <returns>Null when the person said no to Windows.</returns>
    public static async Task<UpdateStart?> Update(string folder) => (UpdateStart?)await Start($"--update \"{folder}\"");

    private static async Task<int?> Start(string arguments)
    {
        try
        {
            using Process? run = Process.Start(new ProcessStartInfo(Exe, arguments) { UseShellExecute = true, Verb = "runas", WorkingDirectory = AppContext.BaseDirectory });
            if (run is null) return 1;
            await run.WaitForExitAsync();
            return run.ExitCode;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return null; }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException) { Store.Log("administrator part not started: " + e.Message); return 1; }
    }
}
