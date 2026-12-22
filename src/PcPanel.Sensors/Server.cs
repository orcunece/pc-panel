using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using PcPanel.Core;

namespace PcPanel.Sensors;

/// <summary>Writes the sensor values to every connected panel once per second. Without a panel nothing is read.</summary>
internal sealed class Server(Action<string> log)
{
    private sealed class Client(NamedPipeServerStream pipe) { public readonly NamedPipeServerStream Pipe = pipe; public Task Writing = Task.CompletedTask; }

    private const int MostClients = 4;
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1), Patience = TimeSpan.FromSeconds(5);

    private readonly List<Client> clients = [];
    private readonly SemaphoreSlim free = new(MostClients), arrived = new(0);

    public async Task Run(CancellationToken stop)
    {
        // The first pipe must be ours: a name another program took before stops the service.
        NamedPipeServerStream first = Create(PipeOptions.FirstPipeInstance);
        Task accepting = Accept(first, stop), reading = Read(stop);
        try { await await Task.WhenAny(accepting, reading); }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
        finally { lock (clients) { foreach (Client c in clients) c.Pipe.Dispose(); clients.Clear(); } }
    }

    private static NamedPipeServerStream Create(PipeOptions more = PipeOptions.None)
    {
        var access = new PipeSecurity();
        SecurityIdentifier Known(WellKnownSidType type) => new(type, null);
        access.AddAccessRule(new PipeAccessRule(Known(WellKnownSidType.NetworkSid), PipeAccessRights.FullControl, AccessControlType.Deny));
        access.AddAccessRule(new PipeAccessRule(Known(WellKnownSidType.LocalSystemSid), PipeAccessRights.FullControl, AccessControlType.Allow));
        // People at this PC may read, and nothing else: no writing and no pipe of the same name.
        access.AddAccessRule(new PipeAccessRule(Known(WellKnownSidType.InteractiveSid), PipeAccessRights.Read | PipeAccessRights.Synchronize, AccessControlType.Allow));
        // One more than the clients: there is always a pipe that waits, so the name never gets free.
        return NamedPipeServerStreamAcl.Create(SensorMessage.PipeName, PipeDirection.Out, MostClients + 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | more, 0, 64 * 1024, access);
    }

    private async Task Accept(NamedPipeServerStream waiting, CancellationToken stop)
    {
        while (true)
        {
            try
            {
                await waiting.WaitForConnectionAsync(stop);
                await free.WaitAsync(stop);
            }
            catch (IOException)
            {
                // The client was gone before it was served.
                NamedPipeServerStream broken = waiting;
                waiting = Create();
                broken.Dispose();
                continue;
            }
            catch { waiting.Dispose(); throw; }
            NamedPipeServerStream next = Create();
            lock (clients) clients.Add(new Client(waiting));
            arrived.Release();
            waiting = next;
        }
    }

    private async Task Read(CancellationToken stop)
    {
        using var reader = new SensorReader(log);
        while (true)
        {
            int count;
            lock (clients) count = clients.Count;
            if (count == 0) { await arrived.WaitAsync(stop); continue; }
            long started = Environment.TickCount64;
            byte[] line = Encoding.UTF8.GetBytes(reader.Read().ToJson() + "\n");
            Client[] now;
            lock (clients) now = [.. clients];
            foreach (Client c in now) if (c.Writing.IsCompleted) c.Writing = Write(c, line, stop);
            await Task.Delay(TimeSpan.FromMilliseconds(Math.Clamp(Interval.TotalMilliseconds - (Environment.TickCount64 - started), 100, Interval.TotalMilliseconds)), stop);
        }
    }

    /// <summary>A panel that is gone or does not read is dropped; it can connect again.</summary>
    private async Task Write(Client c, byte[] line, CancellationToken stop)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(Patience);
        try { await c.Pipe.WriteAsync(line, limit.Token); }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException)
        {
            lock (clients) if (!clients.Remove(c)) return;
            c.Pipe.Dispose();
            free.Release();
        }
    }
}
