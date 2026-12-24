using System.Net;
using System.Security.Cryptography;

namespace PcPanel.Core;

public enum UpdateLoad { Done, NoDownload, NotTrusted }

/// <summary>
/// How "PcPanel.Sensors.exe --update FOLDER" ended: its exit code. It runs as administrator, checks the file again and starts the
/// setup program from a folder that no normal user can change.
/// </summary>
public enum UpdateStart
{
    /// <summary>The setup program runs. It closes the panel.</summary>
    Started = 0,
    Failed = 1,
    NoAdministrator = 10,
    WrongFolder = 11,
    NotTrusted = 40,
    NotNewer = 41,
}

/// <summary>Downloads a setup file with its signed note, and takes it over into a folder of the administrator. Both ends check everything.</summary>
public static class UpdateFiles
{
    public const string Setup = "setup.exe", Note = "setup.exe.sig";
    /// <summary>So long nothing may come before the download counts as failed.</summary>
    public static TimeSpan Patience { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Into a folder that must be new and empty.</summary>
    public static async Task<UpdateLoad> Load(HttpClient http, string version, string key, string folder, IProgress<int>? percent, CancellationToken stop)
    {
        using var quiet = CancellationTokenSource.CreateLinkedTokenSource(stop);
        quiet.CancelAfter(Patience);
        try
        {
            byte[] small = new byte[UpdateNote.MostBytes + 1];
            int length;
            using (HttpResponseMessage answer = await http.GetAsync(Updates.FileUrl(version) + ".sig", HttpCompletionOption.ResponseHeadersRead, quiet.Token))
            {
                // Each release has its note: one without is not ours.
                if (answer.StatusCode == HttpStatusCode.NotFound) return UpdateLoad.NotTrusted;
                answer.EnsureSuccessStatusCode();
                await using Stream body = await answer.Content.ReadAsStreamAsync(quiet.Token);
                length = await body.ReadAtLeastAsync(small, small.Length, false, quiet.Token);
            }
            if (UpdateNote.Read(small.AsSpan(0, length), key) is not UpdateNote note || note.Version != version) return UpdateLoad.NotTrusted;
            await File.WriteAllBytesAsync(Path.Combine(folder, Note), small[..length], quiet.Token);

            quiet.CancelAfter(Patience);
            using HttpResponseMessage file = await http.GetAsync(Updates.FileUrl(version), HttpCompletionOption.ResponseHeadersRead, quiet.Token);
            file.EnsureSuccessStatusCode();
            await using Stream from = await file.Content.ReadAsStreamAsync(quiet.Token);
            await using var to = new FileStream(Path.Combine(folder, Setup), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            return await Copy(from, to, note, percent, () => quiet.CancelAfter(Patience), quiet.Token) switch { null => UpdateLoad.NoDownload, true => UpdateLoad.Done, false => UpdateLoad.NotTrusted };
        }
        catch (Exception e) when (e is HttpRequestException or IOException or UnauthorizedAccessException || (e is OperationCanceledException && !stop.IsCancellationRequested)) { return UpdateLoad.NoDownload; }
    }

    /// <summary>
    /// The administrator's part: copies both files out of the folder of the person and checks the copy, which nobody else can change
    /// any more. The version must be higher than the installed one, so that an old signed version with a known mistake cannot come back.
    /// </summary>
    /// <param name="to">A folder in Program Files. What is in it goes away.</param>
    public static async Task<(UpdateStart Result, string File)> Take(string from, string to, string installed, string key)
    {
        string setup = Path.Combine(to, Setup);
        if (Directory.Exists(to))
        {
            // The file first: Windows refuses that while another update still runs from it, and then nothing of that one is touched.
            File.Delete(setup);
            Directory.Delete(to, true);
        }
        byte[] small = new byte[UpdateNote.MostBytes + 1];
        int length;
        await using (var file = new FileStream(Path.Combine(from, Note), FileMode.Open, FileAccess.Read, FileShare.Read)) length = await file.ReadAtLeastAsync(small, small.Length, false);
        if (UpdateNote.Read(small.AsSpan(0, length), key) is not UpdateNote note) return (UpdateStart.NotTrusted, "");
        if (!Version.TryParse(installed, out Version? mine) || Version.Parse(note.Version) <= mine) return (UpdateStart.NotNewer, "");
        Directory.CreateDirectory(to);
        bool? right;
        await using (var source = new FileStream(Path.Combine(from, Setup), FileMode.Open, FileAccess.Read, FileShare.Read))
        await using (var copy = new FileStream(setup, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            right = await Copy(source, copy, note, null, () => { }, CancellationToken.None);
        if (right == true) return (UpdateStart.Started, setup);
        Directory.Delete(to, true);
        return (UpdateStart.NotTrusted, "");
    }

    /// <returns>Null: it ended too early. False: these are other bytes.</returns>
    private static async Task<bool?> Copy(Stream from, Stream to, UpdateNote note, IProgress<int>? percent, Action alive, CancellationToken stop)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] part = new byte[128 * 1024];
        long done = 0;
        int said = -1;
        for (int n; (n = await from.ReadAsync(part, stop)) > 0;)
        {
            alive();
            if ((done += n) > note.Size) return false;
            hash.AppendData(part, 0, n);
            await to.WriteAsync(part.AsMemory(0, n), stop);
            int now = (int)(done * 100 / note.Size);
            if (now != said) percent?.Report(said = now);
        }
        await to.FlushAsync(stop);
        return done < note.Size ? null : Convert.ToHexStringLower(hash.GetHashAndReset()) == note.Sha256;
    }
}
