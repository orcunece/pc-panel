using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using PcPanel.Core;

namespace PcPanel;

/// <summary>Adds and removes the sensor service from the settings. Windows asks for administrator rights.</summary>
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
        try
        {
            using Process? run = Process.Start(new ProcessStartInfo(Exe, install ? "--install" : "--remove") { UseShellExecute = true, Verb = "runas", WorkingDirectory = AppContext.BaseDirectory });
            if (run is null) return SensorSetup.Failed;
            await run.WaitForExitAsync();
            var result = (SensorSetup)run.ExitCode;
            Store.Log($"sensor service {(install ? "install" : "remove")}: {result}");
            return result;
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { return null; }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException) { Store.Log("sensor service not changed: " + e.Message); return SensorSetup.Failed; }
    }
}
