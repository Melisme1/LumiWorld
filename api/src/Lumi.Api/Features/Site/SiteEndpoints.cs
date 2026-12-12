using System.Globalization;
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
/// Tương thích dữ liệu bản tải cũ, chỉ đọc. Quản trị chỉ thay đổi thư mục video.
/// </summary>
public static class SiteEndpoints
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

    /// <summary>
    /// Nguồn (https://host[:port]) của kho video để thêm vào media-src của CSP; null khi chưa đặt hoặc link sai.
    /// </summary>
    public static string? MediaOrigin(string? baseUrl) =>
        !string.IsNullOrWhiteSpace(baseUrl)
        && IsMediaFolder(baseUrl.Trim())
        && Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && !string.IsNullOrEmpty(uri.Host)
            ? uri.GetLeftPart(UriPartial.Authority)
            : null;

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

    public static bool IsMediaFolder(string value) =>
        value.Length == 0 || (value.Length <= 500
            && Uri.TryCreate(value, UriKind.Absolute, out var media) && media.Scheme == Uri.UriSchemeHttps
            && !string.IsNullOrEmpty(media.Host) && media.UserInfo.Length == 0 && media.Query.Length == 0 && media.Fragment.Length == 0
            && !value.Contains('\'') && !value.Contains('"') && !value.Contains(';') && !value.Any(char.IsWhiteSpace));
}
