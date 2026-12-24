using System.Net;
using System.Security.Cryptography;
using System.Text;
using PcPanel.Core;
using Xunit;

public class UpdateTests : IDisposable
{
    static readonly byte[] Setup = [.. Enumerable.Range(0, 1_200_000).Select(i => (byte)(i * 7 / 3))];
    static readonly RSA key = RSA.Create(3072), other = RSA.Create(3072);
    readonly string root = Directory.CreateTempSubdirectory("pc-panel-update").FullName;
    string Public => key.ExportSubjectPublicKeyInfoPem();
    string From => Directory.CreateDirectory(Path.Combine(root, "from")).FullName;
    string To => Path.Combine(root, "to");

    public void Dispose() => Directory.Delete(root, true);

    static UpdateNote Note(string version = "9.0.1", byte[]? file = null) => new(version, (file ?? Setup).Length, Convert.ToHexStringLower(SHA256.HashData(file ?? Setup)));
    static string Sign(string text, RSA with) => "signature " + Convert.ToBase64String(with.SignData(Encoding.ASCII.GetBytes(text), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) + "\n";
    byte[] Signed(UpdateNote note, params RSA[] with) => Encoding.ASCII.GetBytes(note.Text + string.Concat((with.Length == 0 ? [key] : with).Select(k => Sign(note.Text, k))));

    [Fact]
    public void A_note_with_our_signature_is_read() => Assert.Equal(Note(), UpdateNote.Read(Signed(Note()), Public));

    [Fact]
    public void While_the_key_changes_one_right_signature_is_enough()
    {
        Assert.NotNull(UpdateNote.Read(Signed(Note(), other, key), Public));
        Assert.Null(UpdateNote.Read(Signed(Note(), other), Public));
        Assert.Null(UpdateNote.Read(Signed(Note(), other, other, other, other, key), Public));
    }

    [Fact]
    public void Any_changed_byte_makes_the_note_worthless()
    {
        byte[] good = Signed(Note());
        for (int i = 0; i < good.Length; i++)
        {
            byte[] bad = [.. good];
            bad[i] ^= 1;
            Assert.True(UpdateNote.Read(bad, Public) is null, $"byte {i}");
        }
        for (int length = 0; length < good.Length; length += 9) Assert.Null(UpdateNote.Read(good.AsSpan(0, length), Public));
    }

    [Theory]
    [InlineData("PC Panel update 2\nversion 9.0.1\nsize 1200000\nsha256 H\n")]
    [InlineData("PC Panel update 1\nversion 9.0\nsize 1200000\nsha256 H\n")]
    [InlineData("PC Panel update 1\nversion 09.0.1\nsize 1200000\nsha256 H\n")]
    [InlineData("PC Panel update 1\nversion 9.0.1.2\nsize 1200000\nsha256 H\n")]
    [InlineData("PC Panel update 1\nversion 9.0.1\nsize 01200000\nsha256 H\n")]
    [InlineData("PC Panel update 1\nversion 9.0.1\nsize -5\nsha256 H\n")]
    [InlineData("PC Panel update 1\nversion 9.0.1\nsize 999\nsha256 H\n")]
    [InlineData("PC Panel update 1\nversion 9.0.1\nsize 900000000\nsha256 H\n")]
    [InlineData("PC Panel update 1\nversion 9.0.1\nsize 1200000\nsha256 HH\n")]
    [InlineData("PC Panel update 1\nversion 9.0.1\nsize 1200000\nmore\nsha256 H\n")]
    [InlineData("PC Panel update 1\r\nversion 9.0.1\r\nsize 1200000\r\nsha256 H\r\n")]
    [InlineData("")]
    public void Another_form_is_refused_even_when_it_is_signed(string text)
    {
        text = text.Replace("H", Note().Sha256);
        Assert.Null(UpdateNote.Read(Encoding.ASCII.GetBytes(text + Sign(text, key)), Public));
    }

    [Fact]
    public void Nothing_or_far_too_much_is_no_note()
    {
        Assert.Null(UpdateNote.Read([], Public));
        Assert.Null(UpdateNote.Read(new byte[100_000], Public));
        Assert.Null(UpdateNote.Read(Encoding.ASCII.GetBytes("<html>Sign in to the network</html>"), Public));
    }

    /// <summary>A build for trying the update out has another address and key: it must not be released.</summary>
    [Fact]
    public void The_real_key_is_inside_and_the_address_is_the_real_one()
    {
        using var real = RSA.Create();
        real.ImportFromPem(UpdateNote.PublicKey);
        Assert.Equal(3072, real.KeySize);
        Assert.Equal(File.ReadAllText(Path.Combine(Repository(), "src/PcPanel.Core/update-key.pem")), UpdateNote.PublicKey);
        Assert.Equal("https://github.com/orcunece/pc-panel/releases/latest", Updates.PageUrl);
        Assert.Equal("https://github.com/orcunece/pc-panel/releases/download/v9.0.1/PcPanel-Setup-9.0.1.exe", Updates.FileUrl("9.0.1"));
        Assert.DoesNotContain("PRIVATE", UpdateNote.PublicKey);
    }

    static string Repository()
    {
        string folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "Directory.Build.props"))) folder = Path.GetDirectoryName(folder)!;
        return folder;
    }

    // ---------------------------------------------------------------- download

    sealed class Page(Func<string, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop) => Task.FromResult(answer(request.RequestUri!.AbsoluteUri));
    }

    /// <summary>Gives some bytes and then nothing more.</summary>
    sealed class Stuck(byte[] first) : MemoryStream(first)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> to, CancellationToken stop = default)
        {
            int n = await base.ReadAsync(to, stop);
            if (n == 0) await Task.Delay(Timeout.Infinite, stop);
            return n;
        }
    }

    static HttpResponseMessage Ok(Stream s) => new(HttpStatusCode.OK) { Content = new StreamContent(s) };

    async Task<UpdateLoad> Load(byte[]? note, Stream? file, string version = "9.0.1", IProgress<int>? percent = null, CancellationToken stop = default)
    {
        using var http = new HttpClient(new Page(url =>
        {
            Assert.StartsWith(Updates.FileUrl(version), url);
            if (url.EndsWith(".sig")) return note is null ? new(HttpStatusCode.NotFound) : Ok(new MemoryStream(note));
            return file is null ? new(HttpStatusCode.BadGateway) : Ok(file);
        }));
        return await UpdateFiles.Load(http, version, Public, From, percent, stop);
    }

    sealed class Seen : List<int>, IProgress<int> { public void Report(int value) => Add(value); }

    [Fact]
    public async Task The_right_file_arrives_whole()
    {
        var seen = new Seen();
        Assert.Equal(UpdateLoad.Done, await Load(Signed(Note()), new MemoryStream(Setup), percent: seen));
        Assert.Equal(Setup, File.ReadAllBytes(Path.Combine(From, UpdateFiles.Setup)));
        Assert.Equal(100, seen[^1]);
        Assert.Equal(seen.Order().Distinct(), seen);
    }

    [Fact]
    public async Task An_exchanged_file_is_not_trusted()
    {
        byte[] bad = [.. Setup];
        bad[^1] ^= 1;
        Assert.Equal(UpdateLoad.NotTrusted, await Load(Signed(Note()), new MemoryStream(bad)));
    }

    [Fact]
    public async Task A_file_that_is_too_long_is_not_read_to_its_end()
    {
        var endless = new MemoryStream([.. Setup, .. new byte[5_000_000]]);
        Assert.Equal(UpdateLoad.NotTrusted, await Load(Signed(Note()), endless));
        // The stream is closed after the answer; what was written says how far it came.
        Assert.True(new FileInfo(Path.Combine(From, UpdateFiles.Setup)).Length <= Setup.Length);
    }

    [Fact]
    public async Task Without_our_note_nothing_is_downloaded()
    {
        Assert.Equal(UpdateLoad.NotTrusted, await Load(null, new MemoryStream(Setup)));
        Assert.Equal(UpdateLoad.NotTrusted, await Load(Signed(Note(), other), new MemoryStream(Setup)));
        // A note of an older version, offered as the new one.
        Assert.Equal(UpdateLoad.NotTrusted, await Load(Signed(Note("9.0.0")), new MemoryStream(Setup)));
        Assert.False(File.Exists(Path.Combine(From, UpdateFiles.Setup)));
    }

    [Fact]
    public async Task A_cut_download_is_a_failed_one() => Assert.Equal(UpdateLoad.NoDownload, await Load(Signed(Note()), new MemoryStream(Setup, 0, 900_000)));

    [Fact]
    public async Task An_error_of_the_page_is_a_failed_download() => Assert.Equal(UpdateLoad.NoDownload, await Load(Signed(Note()), null));

    [Fact]
    public async Task A_stuck_download_ends_and_a_person_can_stop_it()
    {
        TimeSpan before = UpdateFiles.Patience;
        try
        {
            UpdateFiles.Patience = TimeSpan.FromMilliseconds(300);
            Assert.Equal(UpdateLoad.NoDownload, await Load(Signed(Note()), new Stuck(Setup[..500_000])));
        }
        finally { UpdateFiles.Patience = before; }
        File.Delete(Path.Combine(From, UpdateFiles.Setup));
        using var stop = new CancellationTokenSource(300);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Load(Signed(Note()), new Stuck(Setup[..500_000]), stop: stop.Token));
    }

    // ---------------------------------------------------------------- the administrator's part

    async Task<UpdateStart> Take(byte[] note, byte[] file, string installed = "9.0.0")
    {
        File.WriteAllBytes(Path.Combine(From, UpdateFiles.Note), note);
        File.WriteAllBytes(Path.Combine(From, UpdateFiles.Setup), file);
        (UpdateStart result, string taken) = await UpdateFiles.Take(From, To, installed, Public);
        Assert.Equal(result == UpdateStart.Started, File.Exists(Path.Combine(To, UpdateFiles.Setup)));
        if (result == UpdateStart.Started) Assert.Equal(file, File.ReadAllBytes(taken));
        return result;
    }

    [Fact]
    public async Task Only_the_right_newer_file_is_taken_over()
    {
        byte[] bad = [.. Setup];
        bad[600_000] ^= 1;
        Assert.Equal(UpdateStart.Started, await Take(Signed(Note()), Setup));
        // What was there before goes away, also when the new files are refused.
        Assert.Equal(UpdateStart.NotTrusted, await Take(Signed(Note()), bad));
        Assert.Equal(UpdateStart.NotTrusted, await Take(Signed(Note()), Setup[..^1]));
        Assert.Equal(UpdateStart.NotTrusted, await Take(Signed(Note()), [.. Setup, 0]));
        Assert.Equal(UpdateStart.NotTrusted, await Take(Signed(Note(), other), Setup));
        Assert.Equal(UpdateStart.NotNewer, await Take(Signed(Note()), Setup, "9.0.1"));
        Assert.Equal(UpdateStart.NotNewer, await Take(Signed(Note()), Setup, "9.1.0"));
        Assert.Equal(UpdateStart.NotNewer, await Take(Signed(Note()), Setup, ""));
    }

    [Fact]
    public async Task Other_files_never_lie_beside_the_setup_file()
    {
        Directory.CreateDirectory(To);
        File.WriteAllText(Path.Combine(To, "version.dll"), "x");
        File.WriteAllText(Path.Combine(From, "version.dll"), "x");
        Assert.Equal(UpdateStart.Started, await Take(Signed(Note()), Setup));
        Assert.Equal([UpdateFiles.Setup], Directory.GetFileSystemEntries(To).Select(Path.GetFileName));
    }

    [Fact]
    public void Numbers_stay_the_same() => Assert.Equal([0, 1, 10, 11, 40, 41], Enum.GetValues<UpdateStart>().Select(s => (int)s).Order());
}
