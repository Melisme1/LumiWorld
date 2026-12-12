using System.Globalization;
using System.Text.RegularExpressions;
using Lumi.Api.Features.Config;

namespace Lumi.Api.Features.Site;

/// <summary>Thông tin bản tải PC cho trang /tai-game/ (công khai, không cần đăng nhập).</summary>
public sealed record SiteInfoResponse(
    bool Available,
    string? Version,
    string? ReleasedAt,
    string? DownloadUrl,
    long SizeBytes,
    string? Sha256,
    string? MinSpecs,
    string? Changelog,
    string? MediaBaseUrl);

/// <summary>
/// Thông tin website lưu trong game_config với khóa site.download.* (migration 020), admin sửa qua
/// PUT /api/v1/admin/config. Đổi xong là trang Tải game thấy ngay (UpdateConfig bỏ cache GameConfigService).
/// </summary>
public static partial class SiteEndpoints
{
    public const string Prefix = "site.download.";
    public const string VersionKey = Prefix + "version";
    public const string ReleasedAtKey = Prefix + "releasedAt";
    public const string UrlKey = Prefix + "url";
    public const string SizeBytesKey = Prefix + "sizeBytes";
    public const string Sha256Key = Prefix + "sha256";
    public const string MinSpecsKey = Prefix + "minSpecs";
    public const string ChangelogKey = Prefix + "changelog";

    /// <summary>Link gốc kho video giới thiệu (migration 023); trang chủ phát &lt;link&gt;/&lt;tên file&gt;.mp4.</summary>
    public const string MediaBaseUrlKey = "site.media.baseUrl";

    /// <summary>Khóa website admin sửa được trong form Website: site.download.* và site.media.baseUrl.</summary>
    public static bool IsSiteKey(string key) =>
        key.StartsWith(Prefix, StringComparison.Ordinal) || key == MediaBaseUrlKey;

    /// <summary>
    /// Nguồn (https://host[:port]) của kho video để thêm vào media-src của CSP; null khi chưa đặt hoặc link sai.
    /// </summary>
    public static string? MediaOrigin(string? baseUrl) =>
        !string.IsNullOrWhiteSpace(baseUrl)
        && Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && !string.IsNullOrEmpty(uri.Host)
            ? uri.GetLeftPart(UriPartial.Authority)
            : null;

    /// <summary>Khóa có nội dung nhiều dòng (cấu hình, nhật ký thay đổi) được dài hơn giới hạn 200 ký tự chung.</summary>
    public const int LongTextMax = 4000;

    [GeneratedRegex("^[0-9a-fA-F]{64}$")]
    private static partial Regex Sha256Pattern();

    public static void MapSiteEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/site/info", Info);
    }

    private static async Task<IResult> Info(GameConfigService config, HttpContext http, CancellationToken ct)
    {
        var values = await config.GetValuesAsync(ct);
        string? Get(string key) => values.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;

        string? url = Get(UrlKey);
        long size = long.TryParse(Get(SizeBytesKey), NumberStyles.None, CultureInfo.InvariantCulture, out long n) ? n : 0;

        // Trang HTML có no-cache, API này cũng vậy để admin đổi link là người xem thấy ngay
        http.Response.Headers.CacheControl = "no-cache";
        return Results.Ok(new SiteInfoResponse(
            Available: url != null,
            Version: Get(VersionKey),
            ReleasedAt: Get(ReleasedAtKey),
            DownloadUrl: url,
            SizeBytes: size,
            Sha256: Get(Sha256Key)?.ToLowerInvariant(),
            MinSpecs: Get(MinSpecsKey),
            Changelog: Get(ChangelogKey),
            MediaBaseUrl: MediaOrigin(Get(MediaBaseUrlKey)) != null ? Get(MediaBaseUrlKey)!.TrimEnd('/') : null));
    }

    /// <summary>Kiểm tra giá trị admin gửi cho một khóa site.download.*; rỗng nghĩa là xóa (chưa có).</summary>
    public static bool IsValid(string key, string value, out string? problem)
    {
        problem = null;
        switch (key)
        {
            case UrlKey:
                if (value.Length == 0) return true;
                if (Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && !string.IsNullOrEmpty(uri.Host))
                    return true;
                problem = $"'{key}' must be an https:// link, or empty.";
                return false;

            case MediaBaseUrlKey:
                // Chỉ là thư mục gốc: không query/fragment để ghép được <link>/<tên file>
                if (value.Length == 0) return true;
                if (value.Length <= 500
                    && Uri.TryCreate(value, UriKind.Absolute, out var media) && media.Scheme == Uri.UriSchemeHttps
                    && !string.IsNullOrEmpty(media.Host) && media.Query.Length == 0 && media.Fragment.Length == 0
                    && !value.Contains('\'') && !value.Contains('"') && !value.Contains(';') && !value.Any(char.IsWhiteSpace))
                    return true;
                problem = $"'{key}' must be an https:// folder link without ? or #, or empty.";
                return false;

            case Sha256Key:
                if (value.Length == 0 || Sha256Pattern().IsMatch(value)) return true;
                problem = $"'{key}' must be 64 hexadecimal characters (SHA-256), or empty.";
                return false;

            case SizeBytesKey:
                if (long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _)) return true;
                problem = $"'{key}' needs a whole number of bytes that is zero or more.";
                return false;

            case ReleasedAtKey:
                if (value.Length == 0
                    || DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    return true;
                problem = $"'{key}' must be a date like 2026-12-31, or empty.";
                return false;

            case VersionKey:
                if (value.Length <= 50) return true;
                problem = $"'{key}' can be at most 50 characters.";
                return false;

            case MinSpecsKey:
            case ChangelogKey:
                if (value.Length <= LongTextMax) return true;
                problem = $"'{key}' can be at most {LongTextMax} characters.";
                return false;

            default:
                problem = $"Config key '{key}' is not a value admins can change here.";
                return false;
        }
    }
}
