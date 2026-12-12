using Lumi.Api.Features.Auth;
using Lumi.Api.Infrastructure;
using Npgsql;

namespace Lumi.Api.Features.Admin;

/// <summary>
/// Chặn chung cho mọi route /api/v1/admin/*: chỉ tài khoản role = 'admin', không bị khóa,
/// và gọi bằng token admin (kind = admin, lấy từ /api/v1/admin/login) mới qua.
///   không phải admin / bị khóa        → 403 FORBIDDEN
///   là admin nhưng dùng token game    → 403 ADMIN_TOKEN_REQUIRED (đăng nhập lại ở trang /admin)
/// Đọc role từ bảng players mỗi request, nên hạ quyền có hiệu lực ngay.
/// Gắn ở group/route thay vì gọi tay trong từng handler, để route admin mới không thể quên kiểm tra.
/// </summary>
public sealed class AdminOnlyFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var db = http.RequestServices.GetRequiredService<NpgsqlDataSource>();
        if (await AdminEndpoints.RequireAdminAsync(http.User, db, http.RequestAborted) is { } denied)
            return denied;
        if (!http.User.IsAdminToken())
            return ApiProblem.Create(403, ErrorCodes.AdminTokenRequired, "Sign in on the admin page to use admin tools.");
        if (http.RequestServices.GetService<AdminPortal>() is {} portal)
        {
            if (!http.Items.ContainsKey(typeof(BrowserSession)) ||
                !HttpMethods.IsGet(http.Request.Method) && http.Request.Headers["X-Lumi-CSRF"] != portal.Csrf(http.User.Sid()))
                return ApiProblem.Create(403,"ADMIN_CONTEXT","Use the administrator tab.");
            await using var linked = db.CreateCommand("select 1 from auth_sessions where id=@id and source_id is not null and verified_at is not null");
            linked.Parameters.AddWithValue("id",http.User.Sid());
            if (await linked.ExecuteScalarAsync(http.RequestAborted)==null) return SessionAccess.Revoked();
        }
        http.Response.Headers.CacheControl = "private, no-store";
        http.Response.Headers["X-Request-Id"] = http.TraceIdentifier;
        var response = await next(context);
        if (http.User.Channel() == "admin" && response is IStatusCodeHttpResult { StatusCode: >= 400 } error)
        {
            // The handler has already rolled its transaction back. Keep rejection evidence separate.
            http.Items[typeof(AdminAudit)]=true;
            var input = context.Arguments.OfType<IAdminInput>().FirstOrDefault();
            string? reason = input?.Reason?.Trim();
            await using var conn = await db.OpenConnectionAsync(http.RequestAborted);
            await ActionLog.WriteAsync(conn,http.User.PlayerId(),"admin.rejected",new {
                requestId = http.TraceIdentifier, playerId = http.Request.RouteValues["id"],
                environment=http.RequestServices.GetRequiredService<IHostEnvironment>().EnvironmentName,
                operation = (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText, key = input switch {
                    ConfigUpdateRequest c when c.Key!=null && SettingRule.Allowed.ContainsKey(c.Key) => c.Key,
                    ConfigRestoreRequest r when r.Key!=null && SettingRule.Allowed.ContainsKey(r.Key) => r.Key,
                    _ => null
                },
                reason = reason?.Length <= 200 && !reason.Contains('\0') ? reason : null, result = error.StatusCode,
                changed = false
            },ct:http.RequestAborted);
        }
        return response;
    }
}

public interface IAdminInput { string? Reason { get; } }

public static class AdminOnlyExtensions
{
    /// <summary>
    /// Cần đăng nhập (401 nếu không có token), phải là admin và dùng token admin (403 nếu không).
    /// AllowAdminToken: cho token admin đi qua AdminTokenGate.
    /// </summary>
    public static TBuilder RequireAdmin<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization().AllowAdminToken().AddEndpointFilter(new AdminOnlyFilter());
}
