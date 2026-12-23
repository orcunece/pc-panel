using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using PcPanel.Core;
using static PcPanel.Texts;

namespace PcPanel;

/// <summary>
/// The window of Windows for choosing a program or a folder, in a short process of its own. Windows loads parts of other
/// programs into the process that opens it, such as those of cloud drives, and they would stay in the panel until its next start.
/// </summary>
internal static class FileChooser
{
    [StructLayout(LayoutKind.Sequential)] private struct Box { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Box box);
    [DllImport("user32.dll")] private static extern bool EnableWindow(IntPtr window, bool on);
    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    /// <summary>Asks the person. Until the answer the window takes no clicks, as with any window that waits for another one.</summary>
    /// <returns>Null when nothing was chosen, or when the window was closed meanwhile.</returns>
    public static async Task<string?> Ask(Window window, bool folder, string title)
    {
        IntPtr handle = new WindowInteropHelper(window).Handle;
        GetWindowRect(handle, out Box box);
        var request = new ChooseRequest(folder, handle, box.Left, box.Top, box.Right - box.Left, box.Bottom - box.Top, Texts.Language, title);
        using var gone = new CancellationTokenSource();
        void Closed(object? sender, EventArgs e) => gone.Cancel();
        window.Closed += Closed;
        EnableWindow(handle, false);
        bool failed = false;
        string? path = null;
        try { path = await Run(request, gone.Token); }
        catch (OperationCanceledException) { return null; }
        catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException)
        {
            failed = true;
            Store.Log($"the window for choosing did not open by itself: {e.GetType().Name} {(e as Win32Exception)?.NativeErrorCode}");
        }
        finally
        {
            window.Closed -= Closed;
            if (!gone.IsCancellationRequested)
            {
                EnableWindow(handle, true);
                window.Activate();
            }
        }
        // Better a choice that costs memory than none.
        return failed ? Show(window, folder, title) : path;
    }

    private static async Task<string?> Run(ChooseRequest request, CancellationToken gone)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath ?? throw new InvalidOperationException()) { UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = AppContext.BaseDirectory };
        foreach (string argument in request.ToArguments()) start.ArgumentList.Add(argument);
        using Process process = Process.Start(start) ?? throw new InvalidOperationException();
        AllowSetForegroundWindow(process.Id);
        // At once, in the event of the closed window: when the whole panel ends, nothing after an await runs any more.
        using CancellationTokenRegistration end = gone.Register(() =>
        {
            try { process.Kill(); } catch (Exception e) when (e is Win32Exception or InvalidOperationException) { }
        });
        // One line, empty when nothing was chosen. Not read to the end: a part of another program may have started a process
        // of its own there, which keeps the line open.
        Task<string?> line = process.StandardOutput.ReadLineAsync(gone).AsTask();
        Task ended = process.WaitForExitAsync(gone);
        if (await Task.WhenAny(line, ended) == ended) await Task.WhenAny(line, Task.Delay(1000, gone));
        gone.ThrowIfCancellationRequested();
        if (!line.IsCompleted || await line is not string path) throw new InvalidOperationException("no answer");
        return path.Length > 0 ? path : null;
    }

    /// <summary>The second process: shows the window, writes a line with the path and ends.</summary>
    public static int Answer(ChooseRequest request)
    {
        Texts.Language = request.Language;
        // Never seen. It lies over the window that waits, so that the other one opens there and stays above it.
        var holder = new Window { WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false };
        var helper = new WindowInteropHelper(holder) { Owner = (IntPtr)request.Owner };
        const uint noOrder = 0x4, notActive = 0x10;
        SetWindowPos(helper.EnsureHandle(), 0, request.X, request.Y, request.Width, request.Height, noOrder | notActive);
        string path = Show(holder, request.Folder, request.Title) ?? "";
        using Stream answer = Console.OpenStandardOutput();
        answer.Write(Encoding.UTF8.GetBytes(path + "\n"));
        return 0;
    }

    private static string? Show(Window owner, bool folder, string title)
    {
        if (folder)
        {
            var ask = new Microsoft.Win32.OpenFolderDialog { Title = title };
            return ask.ShowDialog(owner) == true ? ask.FolderName : null;
        }
        else
        {
            var ask = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = T("Programs") + "|*.exe;*.lnk;*.bat;*.cmd;*.msc|" + T("All files") + "|*.*", DereferenceLinks = false };
            return ask.ShowDialog(owner) == true ? ask.FileName : null;
        }
    }
}
