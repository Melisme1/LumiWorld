using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Lumi.Api.Infrastructure;

/// <summary>
/// Tài liệu API trên trang /swagger (Swashbuckle), chỉ bật khi Swagger:Enabled = true.
/// Nhóm endpoint theo đoạn route sau /api/v1/, có nút Authorize để dán JWT,
/// ghi rõ header Idempotency-Key và dạng lỗi problem+json có trường code.
/// </summary>
public static class SwaggerSetup
{
    public const string ProblemSchemaId = "ApiProblem";

    public static IServiceCollection AddLumiSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "LumiWorld API",
                Version = "v1",
                Description =
                    "Server cho game LumiWorld: đăng nhập JWT, lưu game (save), thế giới (worlds) và obstacle, " +
                    "hộp thư (inbox), chợ (market), trao đổi thẻ (trades), Gem và nạp qua VNPay, trang quản trị (admin). " +
                    "Mọi lỗi trả application/problem+json có trường code cố định để client rẽ nhánh."
            });

            options.TagActionsBy(api => [TagFor(api.RelativePath)]);
            // Giữ thứ tự tag theo tên cho dễ tìm
            options.OrderActionsBy(api => $"{TagFor(api.RelativePath)}_{api.RelativePath}_{api.HttpMethod}");

            // Nút Authorize: dán token lấy từ /api/v1/auth/login (không cần gõ chữ "Bearer ")
            options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description =
                    "Token game: POST /api/v1/auth/login hoặc /auth/register (dùng cho API gameplay). " +
                    "Token admin: POST /api/v1/admin/login (chỉ dùng cho /api/v1/admin/* và /auth/me, sống 8 giờ)."
            });

            options.OperationFilter<AuthorizeOperationFilter>();
            options.OperationFilter<IdempotencyKeyOperationFilter>();
            options.OperationFilter<ProblemResponsesOperationFilter>();
        });
        return services;
    }

    public static WebApplication UseLumiSwagger(this WebApplication app)
    {
        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/swagger/v1/swagger.json", "LumiWorld API v1");
            options.RoutePrefix = "swagger";
            options.DocumentTitle = "LumiWorld API";
            // Nhớ token đã dán qua các lần tải lại trang
            options.EnablePersistAuthorization();
        });
        return app;
    }

    /// <summary>
    /// "api/v1/market/listings/{id}" → "market"; route ngoài /api/v1: "payments/vnpay/ipn" → "vnpay",
    /// còn lại (health, topup) → "web".
    /// </summary>
    internal static string TagFor(string? relativePath)
    {
        string[] parts = (relativePath ?? "").Trim('/').ToLowerInvariant().Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 3 && parts[0] == "api" && parts[1] == "v1")
            return parts[2];
        if (parts.Length >= 2 && parts[0] == "payments")
            return parts[1];
        return "web";
    }

    /// <summary>Bỏ ràng buộc route ({id:guid} → {id}) và dấu / cuối để so khớp đường dẫn.</summary>
    internal static string NormalizePath(string? relativePath) =>
        Regex.Replace((relativePath ?? "").Trim('/').ToLowerInvariant(), @"\{(\w+)[^}]*\}", "{$1}");

    /// <summary>Gắn yêu cầu Bearer cho endpoint có RequireAuthorization (và không AllowAnonymous).</summary>
    private sealed class AuthorizeOperationFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
            if (!metadata.OfType<IAuthorizeData>().Any() || metadata.OfType<IAllowAnonymous>().Any())
                return;

            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                }] = Array.Empty<string>()
            });
            operation.Responses.TryAdd("401", ProblemResponse(context,
                "Chưa đăng nhập, token hết hạn (UNAUTHORIZED) hoặc đã bị thu hồi do đăng xuất / đổi quyền (TOKEN_REVOKED)."));
            operation.Responses.TryAdd("403", ProblemResponse(context,
                "Không đủ quyền (FORBIDDEN), tài khoản bị khóa (ACCOUNT_SUSPENDED), sai loại token: " +
                "route admin cần token admin (ADMIN_TOKEN_REQUIRED), API gameplay không nhận token admin (ADMIN_TOKEN_NOT_ALLOWED)."));
        }
    }

    /// <summary>
    /// Header Idempotency-Key cho các POST đọc nó (OpKeys.ReadKey). Thiếu header thì server trả 400
    /// IDEMPOTENCY_KEY_MISSING, nên đánh dấu bắt buộc. Danh sách này phải khớp với code endpoint.
    /// </summary>
    private sealed class IdempotencyKeyOperationFilter : IOperationFilter
    {
        private static readonly HashSet<string> Paths =
        [
            "api/v1/market/listings",
            "api/v1/market/listings/{id}/buy",
            "api/v1/market/listings/{id}/cancel",
            "api/v1/trades",
            "api/v1/trades/{id}/accept",
            "api/v1/trades/{id}/decline",
            "api/v1/trades/{id}/cancel",
            "api/v1/worlds/{playerid}/obstacles",
            "api/v1/payments/orders",
            "api/v1/gems/spend",
        ];

        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            if (!string.Equals(context.ApiDescription.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase)
                || !Paths.Contains(NormalizePath(context.ApiDescription.RelativePath)))
                return;

            operation.Parameters ??= [];
            operation.Parameters.Add(new OpenApiParameter
            {
                Name = OpKeys.HeaderName,
                In = ParameterLocation.Header,
                Required = true,
                Description =
                    $"Khóa duy nhất cho thao tác này (tối đa {OpKeys.MaxLength} ký tự, ví dụ một GUID). " +
                    "Gửi lại cùng khóa (khi mất mạng) thì nhận lại đúng kết quả lần đầu, thao tác không chạy lần hai. " +
                    "Thiếu khóa: 400 IDEMPOTENCY_KEY_MISSING.",
                Schema = new OpenApiSchema { Type = "string", MaxLength = OpKeys.MaxLength },
                Example = new OpenApiString("3f2b8c1e-9d4a-4c55-b0de-7a1e2f6c9b10")
            });
        }
    }

    /// <summary>Mọi endpoint có thể trả lỗi 4xx dạng problem+json có trường code.</summary>
    private sealed class ProblemResponsesOperationFilter : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context) =>
            operation.Responses.TryAdd("4XX", ProblemResponse(context,
                "Lỗi phía client. Body là application/problem+json; rẽ nhánh theo trường code (ví dụ BAD_REQUEST, NOT_FOUND)."));
    }

    private static OpenApiResponse ProblemResponse(OperationFilterContext context, string description)
    {
        if (!context.SchemaRepository.Schemas.ContainsKey(ProblemSchemaId))
        {
            context.SchemaRepository.AddDefinition(ProblemSchemaId, new OpenApiSchema
            {
                Type = "object",
                Description = "ProblemDetails (RFC 9457) kèm mã lỗi cố định trong code.",
                Properties = new Dictionary<string, OpenApiSchema>
                {
                    ["type"] = new() { Type = "string", Nullable = true },
                    ["title"] = new() { Type = "string", Nullable = true },
                    ["status"] = new() { Type = "integer", Format = "int32" },
                    ["detail"] = new() { Type = "string", Nullable = true },
                    ["code"] = new() { Type = "string", Description = "Mã lỗi cố định, ví dụ UNAUTHORIZED, SAVE_CONFLICT." }
                },
                Required = new HashSet<string> { "status", "code" },
                AdditionalPropertiesAllowed = true
            });
        }

        return new OpenApiResponse
        {
            Description = description,
            Content = new Dictionary<string, OpenApiMediaType>
            {
                ["application/problem+json"] = new()
                {
                    Schema = new OpenApiSchema
                    {
                        Reference = new OpenApiReference { Type = ReferenceType.Schema, Id = ProblemSchemaId }
                    }
                }
            }
        };
    }
}
