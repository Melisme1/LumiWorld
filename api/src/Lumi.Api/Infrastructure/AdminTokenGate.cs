using Lumi.Api.Features.Auth;
using Microsoft.AspNetCore.Authorization;

namespace Lumi.Api.Infrastructure;

/// <summary>Đánh dấu endpoint cần đăng nhập nhưng vẫn nhận token admin (kind = admin).</summary>
public sealed class AllowAdminTokenMetadata;

/// <summary>
/// Token admin chỉ dùng cho trang quản trị: endpoint cần đăng nhập mà không có AllowAdminTokenMetadata
/// (tức mọi API gameplay) trả 403 ADMIN_TOKEN_NOT_ALLOWED khi gọi bằng token admin.
/// Có metadata: route /api/v1/admin/* (gắn qua RequireAdmin) và /api/v1/auth/me (admin.js gọi để đọc role).
/// Chiều ngược lại (token game gọi /api/v1/admin/*) do AdminOnlyFilter chặn.
/// </summary>
public static class AdminTokenGate
{
    public static TBuilder AllowAdminToken<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new AllowAdminTokenMetadata());

    /// <summary>Đặt sau UseAuthorization: request chưa đăng nhập đã nhận 401 trước khi tới đây.</summary>
    public static IApplicationBuilder UseAdminTokenGate(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var endpoint = context.GetEndpoint();
            if (endpoint != null
                && context.User.IsAdminToken()
                && endpoint.Metadata.GetMetadata<IAuthorizeData>() != null
                && endpoint.Metadata.GetMetadata<IAllowAnonymous>() == null
                && endpoint.Metadata.GetMetadata<AllowAdminTokenMetadata>() == null)
            {
                await ApiProblem.Create(403, ErrorCodes.AdminTokenNotAllowed,
                    "Admin sign-ins only work on the admin pages. Log in from the game to play.").ExecuteAsync(context);
                return;
            }
            await next();
        });
}
