using System.ComponentModel;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using PcPanel.Core;

namespace PcPanel.Sensors;

/// <summary>Sets up and removes the Windows service. Needs administrator rights.</summary>
internal static class ServiceControl
{
    [StructLayout(LayoutKind.Sequential)] private struct FailureAction { public int Type, Delay; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct FailureActions { public int ResetSeconds; public nint RebootText, Command; public int Count; public nint Actions; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct Description { public string Text; }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint OpenSCManagerW(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint OpenServiceW(nint manager, string name, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint CreateServiceW(nint manager, string name, string display, uint access, uint type, uint start, uint error, string path, string? group, nint tag, string? needs, string? user, string? password);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool ChangeServiceConfigW(nint service, uint type, uint start, uint error, string path, string? group, nint tag, string? needs, string? user, string? password, string display);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool ChangeServiceConfig2W(nint service, uint level, ref Description info);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool ChangeServiceConfig2W(nint service, uint level, ref FailureActions info);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool DeleteService(nint service);
    [DllImport("advapi32.dll")] private static extern bool CloseServiceHandle(nint handle);

    private const uint AllAccess = 0xF01FF, ManagerAccess = 0xF003F, OwnProcess = 0x10, StartsWithWindows = 2, NormalError = 1;
    private const int NotThere = 1060;
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private static T With<T>(Func<nint, T> run)
    {
        nint manager = OpenSCManagerW(null, null, ManagerAccess);
        if (manager == 0) throw new Win32Exception();
        try { return run(manager); } finally { CloseServiceHandle(manager); }
    }

    /// <returns>False when there is no service.</returns>
    public static bool Stop()
    {
        using var service = new ServiceController(SensorMessage.ServiceName);
        try
        {
            if (service.Status == ServiceControllerStatus.Stopped) return true;
            if (service.Status != ServiceControllerStatus.StopPending) service.Stop();
            service.WaitForStatus(ServiceControllerStatus.Stopped, Patience);
            return true;
        }
        catch (InvalidOperationException e) when (e.InnerException is Win32Exception { NativeErrorCode: NotThere }) { return false; }
    }

    public static void Start()
    {
        using var service = new ServiceController(SensorMessage.ServiceName);
        if (service.Status != ServiceControllerStatus.Running) service.Start();
        service.WaitForStatus(ServiceControllerStatus.Running, Patience);
        // An error right after the start ends the process.
        Thread.Sleep(1500);
        service.Refresh();
        if (service.Status != ServiceControllerStatus.Running) throw new InvalidOperationException("the service stopped right after its start");
    }

    /// <summary>Creates the service or changes an older one, also one whose files were in another folder.</summary>
    public static void SetUp(string exe) => With(manager =>
    {
        const string Display = "PC Panel sensors";
        string path = $"\"{exe}\"";
        nint service = OpenServiceW(manager, SensorMessage.ServiceName, AllAccess);
        if (service != 0)
        {
            if (!ChangeServiceConfigW(service, OwnProcess, StartsWithWindows, NormalError, path, null, 0, null, "LocalSystem", null, Display)) { var error = new Win32Exception(); CloseServiceHandle(service); throw error; }
        }
        else
        {
            if (Marshal.GetLastWin32Error() is int e && e != NotThere) throw new Win32Exception(e);
            service = CreateServiceW(manager, SensorMessage.ServiceName, Display, AllAccess, OwnProcess, StartsWithWindows, NormalError, path, null, 0, null, null, null);
            if (service == 0) throw new Win32Exception();
        }
        try
        {
            var text = new Description { Text = "Reads temperatures and fans for PC Panel. Only while a panel runs; takes no commands." };
            if (!ChangeServiceConfig2W(service, 1, ref text)) throw new Win32Exception();
            // After an error: again after 5 s, 1 minute and 10 minutes.
            FailureAction[] again = [new() { Type = 1, Delay = 5_000 }, new() { Type = 1, Delay = 60_000 }, new() { Type = 1, Delay = 600_000 }];
            GCHandle held = GCHandle.Alloc(again, GCHandleType.Pinned);
            try
            {
                var rule = new FailureActions { ResetSeconds = 86_400, Count = again.Length, Actions = held.AddrOfPinnedObject() };
                if (!ChangeServiceConfig2W(service, 2, ref rule)) throw new Win32Exception();
            }
            finally { held.Free(); }
            return true;
        }
        finally { CloseServiceHandle(service); }
    });

    public static void Delete() => With(manager =>
    {
        nint service = OpenServiceW(manager, SensorMessage.ServiceName, AllAccess);
        if (service == 0) return Marshal.GetLastWin32Error() is int e && e != NotThere ? throw new Win32Exception(e) : false;
        try { return DeleteService(service) ? true : throw new Win32Exception(); } finally { CloseServiceHandle(service); }
    });
}
