using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Lumi.Api.Features.Auth;

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "lumi";
    public string Audience { get; set; } = "lumi-client";

    /// <summary>Khóa ký HS256, ít nhất 32 ký tự. Không commit khóa thật, đặt qua biến môi trường Jwt__Key.</summary>
    public string Key { get; set; } = "";

    /// <summary>Token sống 7 ngày để người chơi vẫn chơi offline được một tuần rồi mới phải đăng nhập lại.</summary>
    public int LifetimeHours { get; set; } = 168;

    /// <summary>Token admin (trang /admin) sống ngắn: lộ ra thì chỉ dùng được trong vài giờ.</summary>
    public int AdminLifetimeHours { get; set; } = 8;

    public SymmetricSecurityKey SigningKey() => new(Encoding.UTF8.GetBytes(Key));
}

/// <summary>
/// Hai loại token, ghi trong claim "kind":
///   player : lấy từ /api/v1/auth/login, dùng cho game và trang /topup; không gọi được /api/v1/admin/*.
///   admin  : lấy từ /api/v1/admin/login, chỉ dùng cho /api/v1/admin/* (và /auth/me); không gọi được API gameplay.
/// Claim "tv" là số version (players.token_version hoặc admin_token_version) lúc cấp; đăng xuất / khóa / đổi role
/// tăng cột đó nên token cũ bị từ chối ngay (Program.cs, OnTokenValidated).
/// </summary>
public static class TokenKinds
{
    public const string ClaimKind = "kind";
    public const string ClaimVersion = "tv";
    public const string Player = "player";
    public const string Admin = "admin";

    public static bool IsAdminToken(this ClaimsPrincipal user) => user.FindFirst(ClaimKind)?.Value == Admin;
}

public sealed class TokenService(IOptions<JwtOptions> options)
{
    private readonly JwtOptions _options = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    public (string Token, DateTimeOffset ExpiresAt) Issue(Guid playerId, string username, string role, string kind, int version)
    {
        int hours = kind == TokenKinds.Admin ? _options.AdminLifetimeHours : _options.LifetimeHours;
        var expiresAt = DateTimeOffset.UtcNow.AddHours(hours);

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("sub", playerId.ToString()),
                new Claim("name", username),
                new Claim("role", role),
                new Claim(TokenKinds.ClaimKind, kind),
                new Claim(TokenKinds.ClaimVersion, version.ToString(System.Globalization.CultureInfo.InvariantCulture), ClaimValueTypes.Integer32)
            }),
            SigningCredentials = new SigningCredentials(_options.SigningKey(), SecurityAlgorithms.HmacSha256)
        };

        return (_handler.CreateToken(descriptor), expiresAt);
    }
}
