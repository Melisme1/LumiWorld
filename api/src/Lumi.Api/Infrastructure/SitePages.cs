using Microsoft.AspNetCore.Diagnostics;
using Lumi.Api.Features.Config;
using Lumi.Api.Features.Site;
using Microsoft.Extensions.FileProviders;

namespace Lumi.Api.Infrastructure;

/// <summary>
/// Website tĩnh trong wwwroot: trang chủ ở "/", mỗi trang con là một thư mục có index.html
/// (/huong-dan/, /dang-nhap/, /tai-khoan/...), cùng /admin và /topup. Chỉ là vỏ HTML/JS,
/// mọi dữ liệu lấy qua API bằng token đăng nhập.
/// </summary>
public static class SitePages
{
    /// <summary>
    /// Chặn nhúng trang vào web khác, chỉ cho chạy script, CSS, font, ảnh và gọi API cùng nguồn.
    /// Website không cần nới gì thêm: font tự host (hoặc font hệ thống), không có style/script inline,
    /// JS đổi giao diện bằng class/thuộc tính hidden. img-src cho data: như trước (trang /admin dùng).
    /// </summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; " +
        "frame-ancestors 'none'; base-uri 'none'; form-action 'self'";

    /// <summary>File trong /assets/ có mã phiên bản (?v=...) thì trình duyệt giữ 7 ngày; đổi file thì đổi mã.</summary>
    private const string VersionedAssetCache = "public, max-age=604800, immutable";

    public static void ApplySecurityHeaders(HttpResponse response)
    {
        var headers = response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";

        // Video giới thiệu nằm ở kho ngoài (site.media.baseUrl): CSP tĩnh không biết trước domain,
        // nên thêm đúng nguồn https của kho đó vào media-src. Chưa đặt thì media-src theo default-src ('self').
        var config = response.HttpContext.RequestServices.GetService<GameConfigService>();
        string? mediaOrigin = SiteEndpoints.MediaOrigin(config?.CachedValue(SiteEndpoints.MediaBaseUrlKey));
        headers.ContentSecurityPolicy = mediaOrigin == null
            ? ContentSecurityPolicy
            : ContentSecurityPolicy + $"; media-src 'self' {mediaOrigin}";
    }

    /// <summary>
    /// Đọc game_config (cache 30 giây) trước khi trả trang web, để header CSP ở OnPrepareResponse
    /// (không await được) có link kho video mới nhất. Bỏ qua /api.
    /// </summary>
    public static IApplicationBuilder UseSiteConfigWarmup(this IApplicationBuilder app)
    {
        return app.Use(async (context, next) =>
        {
            var request = context.Request;
            if ((HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
                && !request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
                && !request.Path.StartsWithSegments("/assets", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    await context.RequestServices.GetRequiredService<GameConfigService>().GetValuesAsync(context.RequestAborted);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // DB lỗi thì trang tĩnh vẫn phải mở được; CSP dùng giá trị cũ (hoặc không có kho video)
                    context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("SitePages")
                        .LogWarning(ex, "Could not read game_config for the site CSP");
                }
            }
            await next();
        });
    }

    /// <summary>
    /// "/dang-nhap" → "/dang-nhap/" (giữ query) khi wwwroot có dang-nhap/index.html, để đường dẫn tương đối
    /// trong trang đúng. So đúng thư mục thay vì dùng route: route "/admin" cũng khớp "/admin/" (chuyển hướng vòng).
    /// </summary>
    public static IApplicationBuilder UseDirectorySlashRedirect(this IApplicationBuilder app, IFileProvider webRoot)
    {
        return app.Use(async (context, next) =>
        {
            string? path = context.Request.Path.Value;
            if (path is { Length: > 1 }
                && !path.EndsWith('/')
                && !path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)
                && !path.Contains('.')
                && !path.Contains("//")
                && webRoot.GetFileInfo(path + "/index.html").Exists)
            {
                context.Response.Redirect(path + "/" + context.Request.QueryString.Value);
                return;
            }
            await next();
        });
    }

    public static StaticFileOptions StaticFileOptions() => new()
    {
        OnPrepareResponse = context =>
        {
            var request = context.Context.Request;
            bool versionedAsset = request.Path.StartsWithSegments("/assets") && request.Query.ContainsKey("v");
            // HTML (và asset không có mã phiên bản) luôn hỏi lại server, nên sửa trang là thấy ngay
            context.Context.Response.Headers.CacheControl = versionedAsset ? VersionedAssetCache : "no-cache";
            ApplySecurityHeaders(context.Context.Response);
        }
    };

    /// <summary>
    /// Lỗi không có body (404 route, 405...): /api và mọi lỗi khác 404 vẫn trả problem+json có code như trước;
    /// GET/HEAD tới đường dẫn web không tồn tại thì trả trang wwwroot/404.html với mã 404.
    /// </summary>
    public static IApplicationBuilder UseSiteStatusCodePages(this IApplicationBuilder app, IFileProvider webRoot)
    {
        return app.UseStatusCodePages(async statusContext =>
        {
            var http = statusContext.HttpContext;
            var request = http.Request;
            var response = http.Response;

            bool webPage = response.StatusCode == StatusCodes.Status404NotFound
                && (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
                && !request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase);

            var page = webPage ? webRoot.GetFileInfo("/404.html") : null;
            if (page is { Exists: true })
            {
                response.ContentType = "text/html; charset=utf-8";
                response.Headers.CacheControl = "no-cache";
                ApplySecurityHeaders(response);
                response.ContentLength = page.Length;
                if (!HttpMethods.IsHead(request.Method))
                    await response.SendFileAsync(page, http.RequestAborted);
                return;
            }

            // Giống UseStatusCodePages() mặc định: problem+json, client không nhận JSON thì chữ thường
            var problems = http.RequestServices.GetRequiredService<IProblemDetailsService>();
            bool written = await problems.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = http,
                ProblemDetails = { Status = response.StatusCode }
            });
            if (!written)
            {
                response.ContentType = "text/plain";
                await response.WriteAsync($"Status Code: {response.StatusCode}", http.RequestAborted);
            }
        });
    }
}
