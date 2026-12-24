using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PcPanel.Core;

/// <summary>
/// The small signed file beside each setup file. It says which bytes belong to a version, so that a file somebody
/// exchanged on the page is not installed: the private key never was on GitHub.
/// </summary>
public sealed record UpdateNote(string Version, long Size, string Sha256)
{
    /// <summary>More than such a file ever needs.</summary>
    public const int MostBytes = 4096;
    private const string Title = "PC Panel update 1", Signature = "signature ";
    private const long Least = 1_000_000, Most = 300_000_000;
    /// <summary>More than one while the key changes: the old panels know the old key, the new ones the new key.</summary>
    private const int MostSignatures = 4;

    /// <summary>The key inside this program.</summary>
    public static string PublicKey { get; } = ReadKey();

    /// <summary>The signed part of the file. The program that signs writes the same lines.</summary>
    public string Text => string.Create(CultureInfo.InvariantCulture, $"{Title}\nversion {Version}\nsize {Size}\nsha256 {Sha256}\n");

    /// <summary>Null when no signature fits the key or when anything else is not as expected.</summary>
    public static UpdateNote? Read(ReadOnlySpan<byte> file, string publicKey)
    {
        if (file.Length is 0 or > MostBytes || file.ContainsAnyExceptInRange((byte)'\n', (byte)'~')) return null;
        string[] lines = Encoding.ASCII.GetString(file).Split('\n');
        if (lines is not [Title, string version, string size, string sum, .. string[] signed, ""] || signed.Length is 0 or > MostSignatures) return null;
        if (After(version, "version ") is not string v || !System.Version.TryParse(v, out Version? number) || number is not { Build: >= 0, Revision: < 0 }) return null;
        if (After(size, "size ") is not string s || !long.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out long bytes) || bytes is < Least or > Most) return null;
        if (After(sum, "sha256 ") is not { Length: 64 } hash || hash.AsSpan().ContainsAnyExcept("0123456789abcdef")) return null;
        // What is trusted is written again from its parts and must be the very bytes of the file: there is one way to write a note.
        var note = new UpdateNote(number.ToString(3), bytes, hash);
        byte[] text = Encoding.ASCII.GetBytes(note.Text);
        if (!file.StartsWith(text)) return null;
        using var key = RSA.Create();
        key.ImportFromPem(publicKey);
        return signed.Any(line => After(line, Signature) is string signature && IsSigned(key, text, signature)) ? note : null;
    }

    private static bool IsSigned(RSA key, byte[] text, string signature)
    {
        try { return key.VerifyData(text, Convert.FromBase64String(signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1); }
        catch (Exception e) when (e is CryptographicException or FormatException) { return false; }
    }

    private static string? After(string line, string start) => line.StartsWith(start, StringComparison.Ordinal) ? line[start.Length..] : null;

    private static string ReadKey()
    {
        using var reader = new StreamReader(typeof(UpdateNote).Assembly.GetManifestResourceStream("update-key.pem")!);
        return reader.ReadToEnd();
    }
}
