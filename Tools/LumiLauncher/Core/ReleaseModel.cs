using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lumi.Distribution;

public record BuildConfig(string Origin, string PublicKey, bool Preview, string? LauncherId=null,
    string? GameOrigin=null,string? Bucket=null,string? MinimumLauncher=null);
public record Piece(string Hash, string PackedHash, int Length, int PackedLength)
{
    public string Key => $"chunks/{Hash[..2]}/{Hash}.zst";
}
public record GameFile(string Path, long Length, string Hash, string[] Parts);
public record Catalog(string Version, GameFile[] Files, Dictionary<string, Piece> Pieces)
{
    public long DownloadBytes => Pieces.Values.Sum(p => (long)p.PackedLength);
    public long InstallBytes => Files.Sum(f => f.Length);
    public long RequiredBytes => InstallBytes + DownloadBytes + 128L * 1024 * 1024;
    public void Validate()
    {
        Check.Version(Version);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var used = new HashSet<string>();
        foreach (var (hash, p) in Pieces)
        {
            Check.Hash(hash);
            Check.Hash(p.PackedHash);
            if (hash != p.Hash || p.Length is <= 0 or > Check.Chunk ||
                p.PackedLength is <= 0 or > Check.Chunk + 65536) throw new InvalidDataException("Mảnh dữ liệu không hợp lệ.");
        }
        foreach (var f in Files)
        {
            Check.Relative(f.Path);
            Check.Hash(f.Hash);
            if (!names.Add(f.Path) || f.Length < 0) throw new InvalidDataException("File trùng hoặc sai dung lượng.");
            long total = 0;
            foreach (var id in f.Parts)
            {
                used.Add(id);
                total = checked(total + Pieces[id].Length);
            }
            if (total != f.Length) throw new InvalidDataException("Sai tổng kích thước.");
        }
        if (!names.Contains("LumiWorld.exe") || !names.Contains("UnityPlayer.dll") ||
            !names.Any(n => n.StartsWith("LumiWorld_Data/", StringComparison.OrdinalIgnoreCase)) ||
            used.Count != Pieces.Count) throw new InvalidDataException("Gói game không đầy đủ.");
    }
}
public record ReleaseInfo(string Version, string ManifestHash, long DownloadBytes, long InstallBytes,
    long RequiredBytes,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Installer,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)] long InstallerBytes,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? InstallerHash,
    string Date, string Notes, bool Preview, string? MinimumLauncher=null, bool LauncherLogin=false);
public record Envelope(string Payload, string Signature);

public static class Check
{
    public const int Chunk = 4 * 1024 * 1024;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static byte[] Encode<T>(T value) => JsonSerializer.SerializeToUtf8Bytes(value, Json);
    public static T Read<T>(byte[] data) where T:class =>
        JsonSerializer.Deserialize<T>(data, Json) ?? throw new InvalidDataException("Thiếu thông tin bản phát hành.");
    public static string Sha(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
    public static string FileSha(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }
    public static void Version(string value)
    {
        if (!Regex.IsMatch(value, @"\A[0-9]{1,6}\.[0-9]{1,6}\.[0-9]{1,6}\z"))
            throw new InvalidDataException("Phiên bản phải có dạng x.y.z.");
    }
    public static void Hash(string value)
    {
        if (!Regex.IsMatch(value, @"\A[a-f0-9]{64}\z")) throw new InvalidDataException("Mã kiểm tra không hợp lệ.");
    }
    public static void Relative(string path)
    {
        foreach (var part in path.Split('/'))
            if (part.Length == 0 || part.EndsWith('.') || part.EndsWith(' ') ||
                part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                Regex.IsMatch(part, @"^(con|nul|aux|prn|com[0-9¹²³]|lpt[0-9¹²³]) *(\.|$)", RegexOptions.IgnoreCase))
                throw new InvalidDataException("Đường dẫn trong bản cài không hợp lệ.");
    }
    public static void NoLinks(string path)
    {
        for (var p = Path.GetFullPath(path); p != null; p = Path.GetDirectoryName(p))
            if ((File.Exists(p) || Directory.Exists(p)) && File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Vui lòng chọn thư mục không dùng liên kết.");
    }
    public static byte[] OpenEnvelope(byte[] data, BuildConfig config)
    {
        var env = Read<Envelope>(data);
        byte[] payload = Convert.FromBase64String(env.Payload);
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(config.PublicKey), out _);
        if (!key.VerifyData(payload, Convert.FromBase64String(env.Signature), HashAlgorithmName.SHA256))
            throw new InvalidDataException("Chữ ký bản phát hành không hợp lệ.");
        return payload;
    }
    public static ReleaseInfo Verify(byte[] data, BuildConfig config)
    {
        var release = Read<ReleaseInfo>(OpenEnvelope(data,config));
        Version(release.Version);
        Hash(release.ManifestHash);
        if(config.GameOrigin!=null)
        {
            if(release.Preview || config.Preview || release.Installer!=null || release.InstallerBytes!=0 ||
                release.InstallerHash!=null || release.MinimumLauncher==null)
                throw new InvalidDataException("Chỉ chấp nhận thông tin game trên kênh này.");
            Version(release.MinimumLauncher);
            return release;
        }
        Hash(release.InstallerHash ?? "");
        if (release.Preview != config.Preview || release.Installer != $"launcher/{release.Version}/LumiWorldSetup.exe")
            throw new InvalidDataException("Sai kênh phát hành.");
        return release;
    }
}
