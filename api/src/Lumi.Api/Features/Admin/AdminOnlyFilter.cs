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
        return await next(context);
    }
}

public static class AdminOnlyExtensions
{
    /// <summary>
    /// Cần đăng nhập (401 nếu không có token), phải là admin và dùng token admin (403 nếu không).
    /// AllowAdminToken: cho token admin đi qua AdminTokenGate.
    /// </summary>
    public static TBuilder RequireAdmin<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.RequireAuthorization().AllowAdminToken().AddEndpointFilter(new AdminOnlyFilter());
}
