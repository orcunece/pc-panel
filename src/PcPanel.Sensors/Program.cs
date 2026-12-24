using System.Diagnostics;
using System.ServiceProcess;
using PcPanel.Core;

namespace PcPanel.Sensors;

/// <summary>
/// The only part with administrator rights. It reads temperatures, fans and voltages through PawnIO and
/// writes them to local pipes. It takes no commands, opens no network and changes nothing. Setting it up and
/// removing it is another start of the same program: <see cref="Installer"/>. So is an update: <see cref="Updater"/>.
/// </summary>
internal sealed class SensorService : ServiceBase
{
    private CancellationTokenSource? stop;
    private Task? work;

    public SensorService()
    {
        ServiceName = SensorMessage.ServiceName;
        CanShutdown = true;
    }

    private static int Main(string[] args)
    {
        if (args is ["--install"] or ["--remove"]) return Installer.Run(args[0] == "--install");
        if (args is ["--update", string folder]) return Updater.Update(folder);
        if (args is ["--start-panel"]) return Updater.StartPanel();
        Run(new SensorService());
        return 0;
    }

    protected override void OnStart(string[] args)
    {
        stop = new CancellationTokenSource();
        CancellationToken token = stop.Token;
        work = Task.Run(() => new Server(Log).Run(token));
        // Without its pipe the service is useless: end with an error, so Windows starts it again.
        work.ContinueWith(t => { Log("stopped by an error: " + t.Exception?.GetBaseException()); Environment.Exit(1); }, TaskContinuationOptions.OnlyOnFaulted);
    }

    protected override void OnStop()
    {
        stop?.Cancel();
        try { work?.Wait(5000); } catch (AggregateException) { }
    }

    protected override void OnShutdown() => OnStop();

    private void Log(string text)
    {
        try { EventLog.WriteEntry(text.Length > 8000 ? text[..8000] : text, EventLogEntryType.Information); }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or System.Security.SecurityException) { }
    }
}
