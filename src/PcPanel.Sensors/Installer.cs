using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Win32;
using PcPanel.Core;

namespace PcPanel.Sensors;

/// <summary>
/// "--install" and "--remove", with administrator rights: called by the setup program and by the settings window. The
/// program works only from Program Files, so nothing it starts can be changed by a normal user. What happened is in
/// install.log beside it.
/// </summary>
internal static class Installer
{
    public static readonly string Folder = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
    private static readonly string LogFile = Path.Combine(Folder, "install.log");

    /// <summary>Null: started by an administrator, from Program Files.</summary>
    public static SensorSetup? NotAllowed()
    {
        using (WindowsIdentity me = WindowsIdentity.GetCurrent())
            if (!new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator)) return SensorSetup.NoAdministrator;
        string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + Path.DirectorySeparatorChar;
        return Folder.StartsWith(programs, StringComparison.OrdinalIgnoreCase) ? null : SensorSetup.WrongFolder;
    }

    public static int Run(bool install)
    {
        if (NotAllowed() is SensorSetup no) return (int)no;
        Log(install ? "--- install" : "--- remove");
        SensorSetup result;
        try { result = install ? Install() : Remove(); }
        catch (Exception e) { Log(e.ToString()); result = SensorSetup.Failed; }
        Log("result: " + result);
        return (int)result;
    }

    private static SensorSetup Install()
    {
        SensorSetup? driver = DriverVersion() is string there ? null : AddDriver();
        if (driver is null) Log("PawnIO " + DriverVersion());
        try
        {
            ServiceControl.Stop();
            ServiceControl.SetUp(Path.Combine(Folder, "PcPanel.Sensors.exe"));
            ServiceControl.Start();
            Log("the service runs");
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or System.ServiceProcess.TimeoutException) { Log("service: " + e); return SensorSetup.ServiceFailed; }
        // Without PawnIO the service still gives the temperature of the disks.
        return driver ?? SensorSetup.Done;
    }

    /// <summary>PawnIO stays: other programs may use it.</summary>
    private static SensorSetup Remove()
    {
        try { ServiceControl.Stop(); }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or System.ServiceProcess.TimeoutException) { Log("stop: " + e); return SensorSetup.ServiceFailed; }
        try { ServiceControl.Delete(); }
        catch (Win32Exception e) { Log("delete: " + e.Message); return SensorSetup.ServiceFailed; }
        try { if (EventLog.SourceExists(SensorMessage.ServiceName)) EventLog.DeleteEventSource(SensorMessage.ServiceName); }
        catch (Exception e) when (e is System.Security.SecurityException or InvalidOperationException or ArgumentException or Win32Exception) { Log("event source: " + e.Message); }
        return SensorSetup.Done;
    }

    /// <summary>Any version counts. PawnIO is never updated here, because other programs may use it.</summary>
    private static string? DriverVersion()
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
        return key is null ? null : key.GetValue("DisplayVersion") as string ?? "of an unknown version";
    }

    private static SensorSetup? AddDriver()
    {
        // Beside this program, not in the temporary folder: that one belongs to the user.
        string folder = Path.Combine(Folder, "pawnio"), file = Path.Combine(folder, "PawnIO_setup.exe");
        try
        {
            byte[] setup;
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3), MaxResponseContentBufferSize = PawnIoFile.MaxBytes };
                setup = http.GetByteArrayAsync(PawnIoFile.Url).GetAwaiter().GetResult();
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { Log("download: " + e.Message); return SensorSetup.NoDownload; }
            if (!PawnIoFile.IsRight(setup)) { Log($"download: {setup.Length} bytes with another check sum"); return SensorSetup.WrongFile; }
            // Nothing from before may lie beside a program that runs as administrator.
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(file, setup);
            using Process? run = Process.Start(new ProcessStartInfo(file) { UseShellExecute = false, WorkingDirectory = folder, ArgumentList = { "-install", "-silent" } });
            if (run is null || !run.WaitForExit(TimeSpan.FromMinutes(5))) { Log("PawnIO setup did not end"); return SensorSetup.DriverFailed; }
            Log($"PawnIO setup {PawnIoFile.Version}: exit code {run.ExitCode}");
            SensorSetup? problem = PawnIoFile.Problem(run.ExitCode);
            return problem is null && DriverVersion() is null ? SensorSetup.DriverFailed : problem;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or Win32Exception) { Log("PawnIO: " + e.Message); return SensorSetup.DriverFailed; }
        finally
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log("clean up: " + e.Message); }
        }
    }

    public static void Log(string text)
    {
        try { File.AppendAllText(LogFile, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
