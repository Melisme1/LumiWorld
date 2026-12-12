using System.Security.Claims;
using Lumi.Api.Features.Auth;
using Lumi.Api.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Npgsql;

namespace Lumi.Api.Features.Admin;

/// <summary>
/// Phiên đăng nhập riêng của trang /admin, tách khỏi phiên game.
/// POST /api/v1/admin/login  { username, password } : ẩn danh, giới hạn như /auth/login. Trả token kind = admin
///                           sống Jwt:AdminLifetimeHours (mặc định 8 giờ), chỉ dùng được cho /api/v1/admin/* và /auth/me.
/// POST /api/v1/admin/logout : S1 chỉ thoát phiên hiện tại. Bản cũ tăng admin_token_version nên mọi token admin của tài khoản chết ngay; token game không đổi.
/// </summary>
public static class AdminAuthEndpoints
{
    public static void MapAdminAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/admin/logout", Logout).RequireAdmin();
        if (app.ServiceProvider.GetService<AdminPortal>() != null ||
            !app.ServiceProvider.GetRequiredService<IHostEnvironment>().IsEnvironment("Testing") &&
            !app.ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment()) return;
        if (app.ServiceProvider.GetRequiredService<SessionPolicy>().Enabled)
            app.MapPost("/api/v1/admin/web/login", Login).WithMetadata(new BrowserSession()).RequireRateLimiting("auth");
        app.MapPost("/api/v1/admin/login", Login).RequireRateLimiting("auth");
    }

    private static async Task<IResult> Login(
        LoginRequest body, SessionPolicy policy, HttpContext http,
        NpgsqlDataSource db,
        TokenService tokens,
        IPasswordHasher<PlayerAccount> hasher,
        CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var (account, refused) = await AuthEndpoints.CheckPasswordAsync(conn, body.Username, body.Password, hasher, ct);
        if (account == null) return refused!;

        // Mật khẩu đúng nhưng không phải admin: báo thẳng (người này đã chứng minh là chủ tài khoản)
        if (account.Role != "admin")
            return ApiProblem.Create(403, ErrorCodes.Forbidden, "This account is not an admin.");

        await ActionLog.WriteAsync(conn, account.Id, "admin.login", ct: ct);

        if (policy.Enabled)
            return await SessionEndpoints.Issue(conn,tokens,account.Id,"admin",account.AdminTokenVersion,null,body.DeviceLabel,ct,BrowserSession.IsLogin(http) ? http : null);

        return Results.Ok(AuthEndpoints.CreateResponse(tokens, account.Id, account.Username, account.DisplayName,
            account.Role, TokenKinds.Admin, account.AdminTokenVersion));
    }

    private static async Task<IResult> Logout(ClaimsPrincipal user, NpgsqlDataSource db, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        if (user.Channel()!=null) return await SessionEndpoints.End(conn,user,user.Sid(),null,"logout",ct);
        await using (var cmd = new NpgsqlCommand(
            "update players set admin_token_version = admin_token_version + 1 where id = @p", conn))
        {
            cmd.Parameters.AddWithValue("p", user.PlayerId());
            await cmd.ExecuteNonQueryAsync(ct);
        }
        await ActionLog.WriteAsync(conn, user.PlayerId(), "admin.logout", ct: ct);
        return Results.NoContent();
    }
}
