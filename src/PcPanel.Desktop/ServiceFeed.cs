using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;
using PcPanel.Core;

namespace PcPanel.Desktop;

/// <summary>Reads what the sensor service writes. Runs beside the panel and connects again by itself.</summary>
public sealed class ServiceFeed : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] private struct ServiceStatus { public uint Type, State, Accepted, ExitCode, SpecificExitCode, CheckPoint, WaitHint, ProcessId, Flags; }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint OpenSCManagerW(string? machine, string? database, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint OpenServiceW(nint manager, string name, uint access);
    [DllImport("advapi32.dll")] private static extern bool QueryServiceStatusEx(nint service, int level, out ServiceStatus status, int size, out int needed);
    [DllImport("advapi32.dll")] private static extern bool CloseServiceHandle(nint handle);
    [DllImport("kernel32.dll")] private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint process);

    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(8), Silence = TimeSpan.FromSeconds(15), Again = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource stop = new();
    private readonly Func<TimeSpan> clock;
    private readonly Action<string> log;
    private volatile Reading? latest;
    private string said = "";

    private sealed record Reading(TimeSpan At, SensorMessage Message);

    public ServiceFeed(Func<TimeSpan> clock, Action<string> log)
    {
        (this.clock, this.log) = (clock, log);
        Installed = ProcessOf() is not null;
        _ = Task.Run(Loop);
    }

    /// <summary>The service is set up on this PC, running or not.</summary>
    public bool Installed { get; private set; }

    /// <summary>The process of the service while it is read; null otherwise.</summary>
    public int? Process { get; private set; }

    public SensorMessage? Latest => latest is Reading r && clock() - r.At < Fresh ? r.Message : null;

    private async Task Loop()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                uint? process = ProcessOf();
                Installed = process is not null;
                Process = process is > 0 ? (int)process.Value : null;
                if (process is > 0) await Listen(process.Value);
                else Say(process is null ? "is not installed" : "does not run");
            }
            catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException or OperationCanceledException or ObjectDisposedException)
            {
                if (!stop.IsCancellationRequested) Say("gives no values: " + e.Message);
            }
            try { await Task.Delay(Again, stop.Token); } catch (OperationCanceledException) { return; }
        }
    }

    private async Task Listen(uint process)
    {
        // Identification: even a false service could not act in the name of this person.
        using var pipe = new NamedPipeClientStream(".", SensorMessage.PipeName, PipeDirection.In, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
        await pipe.ConnectAsync(2000, stop.Token);
        // Any program could open a pipe of this name first; only an administrator can set up the service.
        if (!GetNamedPipeServerProcessId(pipe.SafePipeHandle, out uint server) || server != process) { Say("gives no values: the pipe belongs to another program"); return; }
        var buffer = new byte[SensorMessage.MaxBytes];
        int filled = 0;
        while (true)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
            limit.CancelAfter(Silence);
            int read = await pipe.ReadAsync(buffer.AsMemory(filled), limit.Token);
            if (read == 0) throw new IOException("the connection ended");
            filled += read;
            int end = Array.LastIndexOf(buffer, (byte)'\n', filled - 1, filled);
            if (end >= 0)
            {
                // Of several waiting lines only the newest counts.
                int start = end == 0 ? 0 : Array.LastIndexOf(buffer, (byte)'\n', end - 1, end) + 1;
                if (SensorMessage.FromJson(Encoding.UTF8.GetString(buffer, start, end - start)) is SensorMessage m)
                {
                    Say($"{m.Service} is connected, PawnIO {m.Driver ?? "is missing"}, {m.Sensors.Count} values");
                    latest = new Reading(clock(), m);
                }
                else { Say("speaks another version: update the panel and the service together"); return; }
                Buffer.BlockCopy(buffer, end + 1, buffer, 0, filled - end - 1);
                filled -= end + 1;
            }
            if (filled == buffer.Length) throw new IOException("the message is too long");
        }
    }

    /// <summary>Process of the service; 0 when it does not run, null when it is not installed.</summary>
    private static uint? ProcessOf()
    {
        const uint Connect = 1, QueryStatus = 4;
        nint manager = OpenSCManagerW(null, null, Connect);
        if (manager == 0) return null;
        nint service = OpenServiceW(manager, SensorMessage.ServiceName, QueryStatus);
        try { return service == 0 ? null : QueryServiceStatusEx(service, 0, out ServiceStatus s, Marshal.SizeOf<ServiceStatus>(), out _) ? s.ProcessId : 0; }
        finally { if (service != 0) CloseServiceHandle(service); CloseServiceHandle(manager); }
    }

    /// <summary>The number of values changes all the time, so only the start of a sentence is compared.</summary>
    private void Say(string text)
    {
        string key = text.Split(',')[0];
        if (key == said) return;
        said = key;
        log("sensor service " + text);
    }

    public void Dispose() => stop.Cancel();
}
