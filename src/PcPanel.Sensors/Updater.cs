using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using PcPanel.Core;

namespace PcPanel.Sensors;

/// <summary>
/// "--update FOLDER" and "--start-panel", with administrator rights. The first checks the files the panel downloaded and starts the
/// setup program from Program Files; the second is started by that setup program at its end and opens the panel as the person at the PC.
/// </summary>
internal static class Updater
{
    private static readonly string Own = Path.Combine(Installer.Folder, "update");

    public static int Update(string from)
    {
        if (Installer.NotAllowed() is SensorSetup no) return (int)no;
        UpdateStart result;
        try { result = Start(from); }
        catch (Exception e) { Installer.Log("update: " + e); result = UpdateStart.Failed; }
        Installer.Log("update: " + result);
        return (int)result;
    }

    private static UpdateStart Start(string from)
    {
        string version = typeof(Updater).Assembly.GetName().Version!.ToString(3);
        (UpdateStart result, string file) = UpdateFiles.Take(from, Own, version, UpdateNote.PublicKey).GetAwaiter().GetResult();
        if (result != UpdateStart.Started) return result;
        // Setup unpacks itself into its temporary folder: not the one of the person.
        string temporary = Path.Combine(Own, "temp");
        Directory.CreateDirectory(temporary);
        var start = new ProcessStartInfo(file, $"/SILENT /SP- /NOCANCEL /PANELUPDATE=1 /LOG=\"{Path.Combine(Installer.Folder, "update.log")}\"") { UseShellExecute = false, WorkingDirectory = Own };
        start.Environment["TEMP"] = start.Environment["TMP"] = temporary;
        // Not waited for: Setup also replaces this program.
        using Process? setup = Process.Start(start);
        return setup is null ? UpdateStart.Failed : UpdateStart.Started;
    }

    public static int StartPanel()
    {
        if (Installer.NotAllowed() is SensorSetup no) return (int)no;
        int result = 0;
        try { StartAsPerson(Path.Combine(Installer.Folder, "PcPanel.exe")); }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException) { Installer.Log("panel not started: " + e.Message); result = 1; }
        // Setup still runs from that folder for a moment.
        for (int i = 0; i < 60 && Directory.Exists(Own); i++)
        {
            try { Directory.Delete(Own, true); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Thread.Sleep(1000); }
        }
        return result;
    }

    /// <summary>With the rights and variables of the desktop of Windows, which belongs to the person at the PC and not to the administrator who allowed the update.</summary>
    private static void StartAsPerson(string program)
    {
        IntPtr window = GetShellWindow();
        if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out uint id) == 0) throw new InvalidOperationException("no desktop");
        // Needed when the administrator has another account than the person. Without them the calls below say what is missing.
        foreach (string right in (string[])["SeDebugPrivilege", "SeIncreaseQuotaPrivilege"]) Allow(right);
        IntPtr process = IntPtr.Zero, token = IntPtr.Zero, own = IntPtr.Zero, variables = IntPtr.Zero;
        try
        {
            process = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, id);
            if (process == IntPtr.Zero || !OpenProcessToken(process, 0x2 /* DUPLICATE */, out token)) throw new Win32Exception();
            // Query, duplicate, assign, change the default and the session: what the call below needs. Then: may act as this person, a primary token.
            if (!DuplicateTokenEx(token, 0x1 | 0x2 | 0x8 | 0x80 | 0x100, IntPtr.Zero, 2, 1, out own)) throw new Win32Exception();
            if (!CreateEnvironmentBlock(out variables, own, false)) throw new Win32Exception();
            var start = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>(), Desktop = @"winsta0\default" };
            if (!CreateProcessWithTokenW(own, 0, program, null, 0x400 /* the variables are Unicode */, variables, Path.GetDirectoryName(program), ref start, out ProcessInfo made)) throw new Win32Exception();
            CloseHandle(made.Process);
            CloseHandle(made.Thread);
        }
        finally
        {
            if (variables != IntPtr.Zero) DestroyEnvironmentBlock(variables);
            foreach (IntPtr h in (IntPtr[])[own, token, process]) if (h != IntPtr.Zero) CloseHandle(h);
        }
    }

    /// <summary>Switches on a right that administrators have but that is off.</summary>
    private static void Allow(string right)
    {
        if (!OpenProcessToken(new IntPtr(-1), 0x20 | 0x8 /* ADJUST_PRIVILEGES, QUERY */, out IntPtr mine)) return;
        var one = new Privilege { Count = 1, Attributes = 2 /* ENABLED */ };
        if (LookupPrivilegeValueW(null, right, out one.Id)) AdjustTokenPrivileges(mine, false, ref one, 0, IntPtr.Zero, IntPtr.Zero);
        CloseHandle(mine);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct Privilege { public int Count; public long Id; public int Attributes; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Size;
        public string? Reserved, Desktop, Title;
        public int X, Y, Width, Height, Columns, Rows, Fill, Flags;
        public short Show, More;
        public IntPtr MoreData, Input, Output, Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, uint id);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool DuplicateTokenEx(IntPtr token, uint access, IntPtr attributes, int level, int type, out IntPtr made);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool LookupPrivilegeValueW(string? system, string name, out long id);
    [DllImport("advapi32.dll", SetLastError = true)] private static extern bool AdjustTokenPrivileges(IntPtr token, bool none, ref Privilege change, int length, IntPtr before, IntPtr needed);
    [DllImport("userenv.dll", SetLastError = true)] private static extern bool CreateEnvironmentBlock(out IntPtr variables, IntPtr token, bool inherit);
    [DllImport("userenv.dll")] private static extern bool DestroyEnvironmentBlock(IntPtr variables);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool CreateProcessWithTokenW(IntPtr token, uint logon, string program, string? command, uint flags, IntPtr variables, string? folder, ref StartupInfo start, out ProcessInfo made);
}
