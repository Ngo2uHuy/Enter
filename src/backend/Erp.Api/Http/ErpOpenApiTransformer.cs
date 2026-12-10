using Erp.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Erp.Api.Http;

/// <summary>Hợp đồng header/security lấy từ metadata endpoint; không cần mở DB hoặc thực thi handler.</summary>
public sealed class ErpOpenApiTransformer : IOpenApiOperationTransformer, IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes.TryAdd("BffSession", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Cookie,
            Name = BffAuthentication.CookieName,
            Description = "Phiên BFF HttpOnly/Secure; đăng nhập qua /bff/login.",
        });
        return Task.CompletedTask;
    }

    public Task TransformAsync(OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(context);
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;
        var authenticated = metadata.OfType<IAuthorizeData>().Any() && !metadata.OfType<IAllowAnonymous>().Any();
        if (authenticated)
        {
            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("BffSession", context.Document)] = [],
            });

            if (context.Description.HttpMethod is not ("GET" or "HEAD" or "OPTIONS" or "TRACE"))
            {
                AddHeader(operation, CsrfTokens.HeaderName, "Giá trị cookie XSRF-TOKEN của phiên hiện tại.", true);
            }
        }

        if (metadata.OfType<IdempotencyMetadata>().LastOrDefault() is not null)
        {
            AddHeader(operation, IdempotencyFilter.Header, "Khóa retry theo principal, scope và operation.", true, "^[A-Za-z0-9_-]{8,128}$");
        }

        var version = metadata.OfType<EntityVersionMetadata>().LastOrDefault();
        if (version?.RequiresIfMatch == true)
        {
            AddHeader(operation, "If-Match", "Strong ETag lấy từ phiên bản server trả về.", true, "^\"[1-9][0-9]*\"$");
        }

        foreach (var (status, response) in operation.Responses ?? [])
        {
            if (response is not OpenApiResponse inlineResponse)
            {
                continue;
            }

            inlineResponse.Headers ??= new Dictionary<string, IOpenApiHeader>();
            inlineResponse.Headers.TryAdd(Correlation.Header, new OpenApiHeader
            {
                Description = "Correlation ID của request.",
                Schema = new OpenApiSchema { Type = JsonSchemaType.String },
            });
            if (version is not null && status.StartsWith('2'))
            {
                inlineResponse.Headers.TryAdd("ETag", new OpenApiHeader
                {
                    Description = "Strong ETag dùng cho lệnh thay đổi tiếp theo.",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                });
            }
        }

        return Task.CompletedTask;
    }

    private static void AddHeader(OpenApiOperation operation, string name, string description, bool required, string? pattern = null)
    {
        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = name,
            In = ParameterLocation.Header,
            Required = required,
            Description = description,
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Pattern = pattern },
        });
    }
}
