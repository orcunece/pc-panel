using System.IO;
using System.Net.Http;
using PcPanel.Core;

namespace PcPanel.Desktop;

public enum UpdateState { NotAsked, Asking, Current, Newer, NothingToSee, NoAnswer }

/// <summary>What the update does now, or why it ended without a new version.</summary>
public enum UpdateStep { None, Loading, Allowing, Installing, NoDownload, NotTrusted, NotAllowed, NotInstalled }

/// <summary>
/// Asks once a day for the newest version. Only the page of the releases is opened; nothing about this PC is sent. After a click it
/// also downloads and installs that version: see <see cref="Update"/>.
/// </summary>
/// <param name="folder">Of the person, for the download.</param>
/// <param name="install">Starts the part with administrator rights for the files in a folder; null when the person said no to Windows. Null: this copy cannot update itself.</param>
public sealed class UpdateService(string current, string folder, Func<string, Task<UpdateStart?>>? install, Action<string> log) : IDisposable
{
    /// <summary>So long after the start of the setup program the panel must be closed: else nothing was installed.</summary>
    private static readonly TimeSpan Closing = TimeSpan.FromMinutes(2);
    private readonly HttpClient files = new() { Timeout = Timeout.InfiniteTimeSpan, DefaultRequestHeaders = { { "User-Agent", "PcPanel" } } };
    private readonly string wanted = Path.Combine(folder, "wanted");
    private CancellationTokenSource? loading;
    private readonly HttpClient http = new(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20), DefaultRequestHeaders = { { "User-Agent", "PcPanel" } } };
    // Not in the first minute after the start: the network may not be ready.
    private DateTimeOffset next = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1);
    private bool tell = true;

    /// <summary>The newer version that was found, such as 0.7.0, or null. Pictures set it.</summary>
    public string? Found { get; set; }
    /// <summary>The same for the panel and its menus: null when the person does not want to be told.</summary>
    public string? Newer => tell ? Found : null;
    public UpdateState State { get; set; }
    /// <summary>Time of the last answer, or of the last try without one.</summary>
    public DateTime Asked { get; set; }

    public event Action? Changed;

    /// <summary>False for a copy of the panel outside of Program Files. Pictures set it.</summary>
    public bool CanInstall { get; set; } = install is not null;
    public UpdateStep Step { get; set; }
    public bool Busy => Step is UpdateStep.Loading or UpdateStep.Allowing or UpdateStep.Installing;
    /// <summary>How much of the download is here.</summary>
    public int Percent { get; set; }
    /// <summary>Only <see cref="Percent"/> changed.</summary>
    public event Action? Progressed;

    /// <summary>
    /// Downloads the version that was found, checks its signature and hands it to the part with administrator rights. That one starts
    /// the setup program, which closes this panel and opens the new one.
    /// </summary>
    public async Task Update()
    {
        if (Busy || install is null || Found is not string version) return;
        using var stop = loading = new CancellationTokenSource();
        Percent = 0;
        Go(UpdateStep.Loading);
        string own = Path.Combine(folder, Path.GetRandomFileName());
        try
        {
            Clear();
            Directory.CreateDirectory(own);
            var progress = new Progress<int>(p => { Percent = p; if (Step == UpdateStep.Loading) Progressed?.Invoke(); });
            UpdateLoad load = await Task.Run(() => UpdateFiles.Load(files, version, UpdateNote.PublicKey, own, progress, stop.Token));
            stop.Token.ThrowIfCancellationRequested();
            log($"update to {version}: download {load}");
            if (load != UpdateLoad.Done) { Go(load == UpdateLoad.NotTrusted ? UpdateStep.NotTrusted : UpdateStep.NoDownload); return; }
            // Read by the next panel: when it is not this version, the setup program did not get to its end.
            await File.WriteAllTextAsync(wanted, version, stop.Token);
            stop.Token.ThrowIfCancellationRequested();
            Go(UpdateStep.Allowing);
            UpdateStart? start = await install(own);
            log($"update to {version}: {(start is null ? "not allowed" : start)}");
            if (start != UpdateStart.Started) { Go(start switch { null => UpdateStep.NotAllowed, UpdateStart.NotTrusted => UpdateStep.NotTrusted, _ => UpdateStep.NotInstalled }); return; }
            Go(UpdateStep.Installing);
            Remove(own);
            await Task.Delay(Closing);
            Go(UpdateStep.NotInstalled);
        }
        catch (OperationCanceledException) { Go(UpdateStep.None); }
        // Whatever it was: the page must not go on saying that something happens.
        catch (Exception e) { log("update: " + e); Go(Step == UpdateStep.Loading ? UpdateStep.NoDownload : UpdateStep.NotInstalled); }
        // Not reached when all goes well: Setup closes the panel before.
        finally { loading = null; Clear(); }
    }

    /// <summary>While it downloads.</summary>
    public void Cancel() { if (Step == UpdateStep.Loading) loading?.Cancel(); }

    /// <summary>At the start of the panel: did the last update get to its end?</summary>
    public void LookBack()
    {
        try
        {
            if (File.Exists(wanted) && Version.TryParse(File.ReadAllText(wanted), out Version? version))
            {
                bool done = Version.Parse(current) >= version;
                log($"update to {version}: {(done ? "installed" : "not installed")}");
                if (!done) Step = UpdateStep.NotInstalled;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log("update: " + e.Message); }
        Clear();
    }

    private void Go(UpdateStep step) { Step = step; Changed?.Invoke(); }

    private void Clear() => Remove(folder);

    private void Remove(string which)
    {
        try { if (Directory.Exists(which)) Directory.Delete(which, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log("update, clean up: " + e.Message); }
    }

    /// <summary>Called every second by the panel.</summary>
    public void Tick(bool wanted)
    {
        if (wanted != tell) { tell = wanted; if (Found is not null) Changed?.Invoke(); }
        if (!wanted) next = DateTimeOffset.UtcNow;
        else if (DateTimeOffset.UtcNow >= next) _ = Look();
    }

    /// <summary>Asks now. Runs on the window thread except for the wait itself.</summary>
    public async Task Look()
    {
        if (State == UpdateState.Asking || Busy) return;
        State = UpdateState.Asking;
        Changed?.Invoke();
        TimeSpan again = TimeSpan.FromHours(24);
        UpdateState result = UpdateState.NoAnswer;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, Updates.PageUrl);
            using HttpResponseMessage answer = await http.SendAsync(request);
            Found = Updates.Newer(answer.Headers.Location, current);
            // GitHub answers 404 for a private repository too, so this does not say that there is no release.
            result = Found is not null ? UpdateState.Newer : Updates.Latest(answer.Headers.Location) is not null ? UpdateState.Current : answer.IsSuccessStatusCode || (int)answer.StatusCode is 404 or (>= 300 and < 400) ? UpdateState.NothingToSee : UpdateState.NoAnswer;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { again = TimeSpan.FromHours(1); }
        finally
        {
            (State, Asked, next) = (result, DateTime.Now, DateTimeOffset.UtcNow + again);
            Changed?.Invoke();
        }
    }

    public void Dispose()
    {
        loading?.Cancel();
        http.Dispose();
        files.Dispose();
    }
}
