namespace Lumi.Api.Features.Auth;

// Tên trường khớp AuthModels.cs phía client (JsonUtility so đúng tên, camelCase).

/// <summary>birthYear và acceptTerms bắt buộc từ migration 021 (web /dang-nhap/ và màn đăng ký trong game).</summary>
public sealed record RegisterRequest(string? Username, string? Password, string? ConfirmPassword, int? BirthYear, bool? AcceptTerms, string? DeviceLabel = null);

public sealed record LoginRequest(string? Username, string? Password, string? DeviceLabel = null);
internal sealed record LoginChannel(string Name);

/// <summary>expiresAt dạng ISO 8601 có offset, client giữ nguyên chuỗi.</summary>
public sealed record AuthResponse(string PlayerId, string Username, string DisplayName, string AccessToken, string ExpiresAt);

/// <summary>birthYear, isMinor = null với tài khoản tạo trước khi có năm sinh.</summary>
public sealed record MeResponse(string PlayerId, string Username, string DisplayName, string Role, string CreatedAt, int? BirthYear, bool? IsMinor, string? AdminPortal = null);

/// <summary>Bản ghi dùng cho PasswordHasher; chỉ cần kiểu, không cần dữ liệu.</summary>
public sealed class PlayerAccount;
