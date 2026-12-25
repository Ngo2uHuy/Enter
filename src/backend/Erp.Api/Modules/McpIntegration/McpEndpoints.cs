using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Erp.Api.Http;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.McpIntegration.Application;
using Erp.Core.Modules.McpIntegration.Contracts;

namespace Erp.Api.Modules.McpIntegration;

public sealed record CreateMcpTokenRequest(string Name, IReadOnlyList<string> AllowedScopes, int? ExpiresInDays);

[Capability("INT-02")]
public static class McpEndpoints
{
    public const string ProtocolVersion = "2025-03-26";

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
    };

    private sealed record McpPromptSpec(string Name, string Description, string Template);

    private static readonly IReadOnlyList<McpPromptSpec> PromptCatalog =
    [
        new(
            "erp_executive_briefing",
            "Tổng hợp báo cáo điều hành nhanh cho ban giám đốc (công ty, chi nhánh, đơn hàng, tồn kho, công nợ AR/AP, tiền mặt).",
            "Hãy dùng các công cụ MCP được cấp quyền (như erp_get_company_overview, erp_list_sales_orders, erp_list_purchase_orders, erp_list_ar_invoices, erp_list_ap_invoices, erp_list_cash_accounts) để tổng hợp bản tin điều hành ngắn gọn bằng tiếng Việt, giữ nguyên độ chính xác số thập phân."),
        new(
            "erp_inventory_bom_check",
            "Kiểm tra định mức BOM, tồn kho thực tế và các phiếu giữ hàng / yêu cầu vật tư đang thiếu.",
            "Hãy gọi erp_list_stock_balances, erp_list_boms, erp_list_stock_requirements và erp_list_material_reservations để chỉ ra các mã vật tư có nguy cơ thiếu hụt và đề xuất hành động mua hàng/sản xuất."),
        new(
            "erp_hrm_leave_audit",
            "Rà soát đơn nghỉ phép chờ duyệt, số dư phép năm và bảng tổng hợp chấm công.",
            "Hãy gọi erp_list_leave_requests, erp_get_leave_balances và erp_list_attendance_summaries để tổng hợp các đơn nghỉ phép đang chờ duyệt và cảnh báo trường hợp thiếu công hoặc sắp hết phép năm."),
        new(
            "erp_finance_close_checklist",
            "Kiểm tra tình trạng khóa sổ kế toán, kỳ kế toán mở, bút toán, lãi lỗ đơn hàng và tờ khai thuế.",
            "Hãy gọi erp_list_fiscal_periods, erp_list_order_pnl, erp_list_tax_returns và erp_list_approval_requests để lập checklist rà soát trước khi khóa sổ kỳ kế toán."),
    ];

    public static RouteGroupBuilder MapCompanyMcpIntegration(this RouteGroupBuilder company)
    {
        var g = company.MapGroup("/mcp-server").WithTags("McpIntegration");

        g.MapGet("/tokens", async (McpIntegrationService svc, IEnumerable<IMcpToolProvider> providers, CancellationToken ct) =>
            TypedResults.Ok(new
            {
                items = await svc.ListTokensAsync(ct).ConfigureAwait(false),
                availableScopes = McpScopes.All.Order(StringComparer.Ordinal).ToList(),
                protocolVersion = ProtocolVersion,
                endpointPath = "/mcp",
                totalTools = providers.Sum(p => p.Tools.Count),
            }))
            .WithName("ListMcpTokens");

        g.MapGet("/tools", async (McpIntegrationService svc, IEnumerable<IMcpToolProvider> providers, CancellationToken ct) =>
        {
            _ = await svc.ListTokensAsync(ct).ConfigureAwait(false); // enforces int.mcp.view
            var tools = providers
                .SelectMany(p => p.Tools)
                .OrderBy(t => t.RequiredScope, StringComparer.Ordinal)
                .ThenBy(t => t.Name, StringComparer.Ordinal)
                .Select(t => new { t.Name, t.RequiredScope, t.Description, t.ReadOnly, t.Idempotent })
                .ToList();
            return TypedResults.Ok(new { items = tools, total = tools.Count });
        })
            .WithName("ListMcpCatalogTools");

        g.MapPost("/tokens", async (HttpContext http, McpIntegrationService svc, CreateMcpTokenRequest body, CancellationToken ct) =>
        {
            var created = await svc.CreateTokenAsync(body.Name, body.AllowedScopes, body.ExpiresInDays, ct).ConfigureAwait(false);
            http.Response.SetETag(created.Token.Version);
            return TypedResults.Created($"{http.Request.Path}/{created.Token.Id:D}", created);
        })
            .WithName("CreateMcpToken")
            .RequireIdempotency("int.mcp.token.create")
            .WithEntityVersion();

        g.MapPost("/tokens/{id:guid}/revoke", async (HttpContext http, McpIntegrationService svc, Guid id, CancellationToken ct) =>
        {
            var updated = await svc.RevokeTokenAsync(id, http.Request.RequireIfMatch(), ct).ConfigureAwait(false);
            http.Response.SetETag(updated.Version);
            return TypedResults.Ok(updated);
        })
            .WithName("RevokeMcpToken")
            .RequireIdempotency("int.mcp.token.revoke")
            .WithEntityVersion(true);

        g.MapGet("/audit-logs", async (McpIntegrationService svc, int? limit, CancellationToken ct) =>
            TypedResults.Ok(new { items = await svc.ListAuditLogsAsync(limit ?? 50, ct).ConfigureAwait(false) }))
            .WithName("ListMcpAuditLogs");

        return company;
    }

    /// <summary>
    /// Streamable HTTP MCP Server (JSON-RPC 2.0, MCP 2025-03-26) cho bên thứ 3 (Claude, Cursor, Antigravity, AI agents).
    /// Xác thực bắt buộc bằng header <c>Authorization: Bearer erp_mcp_...</c> gắn chặt tenant/company + RLS.
    /// </summary>
    public static IEndpointRouteBuilder MapMcpProtocolServer(this IEndpointRouteBuilder app)
    {
        app.MapGet("/mcp", (IEnumerable<IMcpToolProvider> providers) => TypedResults.Ok(new
        {
            name = "erp-mcp-server",
            version = "2.0.0",
            protocolVersion = ProtocolVersion,
            transport = "streamable-http",
            authentication = "Bearer token (Authorization: Bearer erp_mcp_...)",
            availableScopes = McpScopes.All.Order(StringComparer.Ordinal).ToList(),
            totalTools = providers.Sum(p => p.Tools.Count),
            totalPrompts = PromptCatalog.Count,
        }))
            .AllowAnonymous()
            .WithName("GetMcpServerInfo")
            .WithTags("McpProtocol");

        app.MapPost("/mcp", HandleMcpJsonRpcAsync)
            .AllowAnonymous()
            .WithName("InvokeMcpJsonRpc")
            .WithTags("McpProtocol");

        return app;
    }

    private static async Task<IResult> HandleMcpJsonRpcAsync(
        HttpContext http,
        McpIntegrationService mcp,
        IEnumerable<IMcpToolProvider> providers,
        IExecutionScopeAccessor scopeAccessor,
        CancellationToken ct)
    {
        var correlationId = http.GetCorrelationId();
        var authHeader = http.Request.Headers.Authorization.ToString();
        if (!authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            http.Response.Headers.WWWAuthenticate = "Bearer realm=\"erp-mcp\"";
            return Results.Json(JsonRpcError(null, -32001, "Missing Authorization: Bearer erp_mcp_... token."), JsonOpts, statusCode: StatusCodes.Status401Unauthorized);
        }

        var rawToken = authHeader["Bearer ".Length..].Trim();
        var resolved = await mcp.AuthenticateBearerAsync(rawToken, correlationId, ct).ConfigureAwait(false);
        if (resolved is null)
        {
            http.Response.Headers.WWWAuthenticate = "Bearer realm=\"erp-mcp\", error=\"invalid_token\"";
            return Results.Json(JsonRpcError(null, -32001, "Invalid, revoked, or expired MCP token."), JsonOpts, statusCode: StatusCodes.Status401Unauthorized);
        }

        JsonDocument doc;
        try
        {
            doc = await JsonDocument.ParseAsync(http.Request.Body, cancellationToken: ct).ConfigureAwait(false);
        }
        catch (JsonException)
        {
            return Results.Json(JsonRpcError(null, -32700, "Parse error: invalid JSON body."), JsonOpts, statusCode: StatusCodes.Status400BadRequest);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return Results.Json(JsonRpcError(null, -32600, "Invalid Request: expected JSON-RPC 2.0 object."), JsonOpts, statusCode: StatusCodes.Status400BadRequest);

            JsonNode? idNode = root.TryGetProperty("id", out var idProp) ? JsonNode.Parse(idProp.GetRawText()) : null;
            var method = root.TryGetProperty("method", out var mProp) && mProp.ValueKind == JsonValueKind.String ? mProp.GetString() : null;
            if (string.IsNullOrWhiteSpace(method))
                return Results.Json(JsonRpcError(idNode, -32600, "Invalid Request: missing method."), JsonOpts, statusCode: StatusCodes.Status400BadRequest);

            var hasParams = root.TryGetProperty("params", out var paramsEl) && paramsEl.ValueKind == JsonValueKind.Object;

            if (method.StartsWith("notifications/", StringComparison.Ordinal))
                return Results.StatusCode(StatusCodes.Status202Accepted);

            var sw = Stopwatch.StartNew();
            var allowedScopeSet = new HashSet<string>(resolved.AllowedScopes, StringComparer.Ordinal);
            var providerList = providers.ToList();

            var isTenantScopedTool = false;
            if (string.Equals(method, "tools/call", StringComparison.Ordinal)
                && hasParams && paramsEl.TryGetProperty("name", out var tnProp) && tnProp.ValueKind == JsonValueKind.String)
            {
                var requestedTool = tnProp.GetString();
                isTenantScopedTool = providerList.SelectMany(p => p.Tools)
                    .Any(t => string.Equals(t.Name, requestedTool, StringComparison.Ordinal) && t.TenantScoped);
            }

            scopeAccessor.Set(isTenantScopedTool
                ? ExecutionScope.ForTenant(new TenantId(resolved.TenantId), new UserId(resolved.CreatedBy), correlationId, $"mcp:{resolved.TokenPrefix}")
                : ExecutionScope.ForCompany(new TenantId(resolved.TenantId), new CompanyId(resolved.CompanyId), new UserId(resolved.CreatedBy), correlationId, $"mcp:{resolved.TokenPrefix}"));

            switch (method)
            {
                case "initialize":
                    {
                        var result = new JsonObject
                        {
                            ["protocolVersion"] = ProtocolVersion,
                            ["capabilities"] = new JsonObject
                            {
                                ["tools"] = new JsonObject { ["listChanged"] = false },
                                ["resources"] = new JsonObject { ["subscribe"] = false, ["listChanged"] = false },
                                ["prompts"] = new JsonObject { ["listChanged"] = false },
                            },
                            ["serverInfo"] = new JsonObject
                            {
                                ["name"] = "erp-mcp-server",
                                ["version"] = "2.0.0",
                            },
                            ["instructions"] = "Full-Suite Enterprise ERP MCP Server (30 modules, company-scoped, PostgreSQL RLS-enforced). All monetary and quantity values are exact decimal strings.",
                        };
                        return Results.Json(JsonRpcOk(idNode, result), JsonOpts);
                    }

                case "ping":
                    return Results.Json(JsonRpcOk(idNode, new JsonObject()), JsonOpts);

                case "prompts/list":
                    {
                        var arr = new JsonArray();
                        foreach (var p in PromptCatalog)
                        {
                            arr.Add(new JsonObject
                            {
                                ["name"] = p.Name,
                                ["description"] = p.Description,
                                ["arguments"] = new JsonArray(),
                            });
                        }
                        return Results.Json(JsonRpcOk(idNode, new JsonObject { ["prompts"] = arr }), JsonOpts);
                    }

                case "prompts/get":
                    {
                        var pName = hasParams && paramsEl.TryGetProperty("name", out var pnProp) && pnProp.ValueKind == JsonValueKind.String ? pnProp.GetString() : null;
                        var prompt = PromptCatalog.FirstOrDefault(x => string.Equals(x.Name, pName, StringComparison.Ordinal));
                        if (prompt is null)
                            return Results.Json(JsonRpcError(idNode, -32602, $"Unknown prompt: {pName}"), JsonOpts);

                        var result = new JsonObject
                        {
                            ["description"] = prompt.Description,
                            ["messages"] = new JsonArray
                        {
                            new JsonObject
                            {
                                ["role"] = "user",
                                ["content"] = new JsonObject
                                {
                                    ["type"] = "text",
                                    ["text"] = prompt.Template,
                                },
                            },
                        },
                        };
                        return Results.Json(JsonRpcOk(idNode, result), JsonOpts);
                    }

                case "tools/list":
                    {
                        var toolsArr = new JsonArray();
                        foreach (var tool in providerList
                            .SelectMany(p => p.Tools)
                            .Where(t => allowedScopeSet.Contains(t.RequiredScope))
                            .OrderBy(t => t.RequiredScope, StringComparer.Ordinal)
                            .ThenBy(t => t.Name, StringComparer.Ordinal))
                        {
                            toolsArr.Add(new JsonObject
                            {
                                ["name"] = tool.Name,
                                ["description"] = tool.Description,
                                ["inputSchema"] = BuildSchema(tool.Properties),
                                ["annotations"] = new JsonObject
                                {
                                    ["readOnlyHint"] = tool.ReadOnly,
                                    ["destructiveHint"] = false,
                                    ["idempotentHint"] = tool.Idempotent,
                                },
                            });
                        }
                        return Results.Json(JsonRpcOk(idNode, new JsonObject { ["tools"] = toolsArr }), JsonOpts);
                    }

                case "resources/list":
                    {
                        var resources = new JsonArray();
                        if (allowedScopeSet.Contains(McpScopes.ReadWorkspace))
                        {
                            resources.Add(new JsonObject
                            {
                                ["uri"] = "erp://company/overview",
                                ["name"] = "Company Overview",
                                ["description"] = "Thông tin công ty, tiền tệ hạch toán và danh sách chi nhánh hiện hành.",
                                ["mimeType"] = "application/json",
                            });
                        }
                        resources.Add(new JsonObject
                        {
                            ["uri"] = "erp://company/catalog",
                            ["name"] = "ERP MCP Tool Catalog",
                            ["description"] = "Danh mục các công cụ MCP được phép dùng bởi token hiện tại.",
                            ["mimeType"] = "application/json",
                        });
                        resources.Add(new JsonObject
                        {
                            ["uri"] = "erp://token/scopes",
                            ["name"] = "Granted MCP Scopes",
                            ["description"] = "Danh sách phạm vi quyền được cấp cho MCP token hiện tại.",
                            ["mimeType"] = "application/json",
                        });
                        return Results.Json(JsonRpcOk(idNode, new JsonObject { ["resources"] = resources }), JsonOpts);
                    }

                case "resources/read":
                    {
                        var uri = hasParams && paramsEl.TryGetProperty("uri", out var uProp) && uProp.ValueKind == JsonValueKind.String ? uProp.GetString() : null;
                        if (string.Equals(uri, "erp://token/scopes", StringComparison.Ordinal))
                        {
                            var payload = JsonSerializer.Serialize(new { tokenPrefix = resolved.TokenPrefix, name = resolved.Name, scopes = resolved.AllowedScopes }, JsonOpts);
                            return Results.Json(JsonRpcOk(idNode, ResourceResult(uri!, payload)), JsonOpts);
                        }
                        if (string.Equals(uri, "erp://company/catalog", StringComparison.Ordinal))
                        {
                            var allowedTools = providerList
                                .SelectMany(p => p.Tools)
                                .Where(t => allowedScopeSet.Contains(t.RequiredScope))
                                .Select(t => new { t.Name, t.RequiredScope, t.Description, t.ReadOnly })
                                .ToList();
                            var payload = JsonSerializer.Serialize(new { total = allowedTools.Count, tools = allowedTools }, JsonOpts);
                            return Results.Json(JsonRpcOk(idNode, ResourceResult(uri!, payload)), JsonOpts);
                        }
                        if (string.Equals(uri, "erp://company/overview", StringComparison.Ordinal))
                        {
                            if (!allowedScopeSet.Contains(McpScopes.ReadWorkspace))
                                return Results.Json(JsonRpcError(idNode, -32003, $"Scope '{McpScopes.ReadWorkspace}' is required."), JsonOpts);
                            var overview = await mcp.GetCompanyOverviewAsync(ct).ConfigureAwait(false);
                            var payload = JsonSerializer.Serialize(overview, JsonOpts);
                            return Results.Json(JsonRpcOk(idNode, ResourceResult(uri!, payload)), JsonOpts);
                        }
                        return Results.Json(JsonRpcError(idNode, -32002, $"Unknown resource URI: {uri}"), JsonOpts);
                    }

                case "tools/call":
                    {
                        var toolName = hasParams && paramsEl.TryGetProperty("name", out var nProp) && nProp.ValueKind == JsonValueKind.String ? nProp.GetString() : null;
                        if (string.IsNullOrWhiteSpace(toolName))
                            return Results.Json(JsonRpcError(idNode, -32602, "Invalid params: missing tool name."), JsonOpts);

                        IMcpToolProvider? matchedProvider = null;
                        McpToolDescriptor? spec = null;
                        foreach (var p in providerList)
                        {
                            var found = p.Tools.FirstOrDefault(t => string.Equals(t.Name, toolName, StringComparison.Ordinal));
                            if (found is not null)
                            {
                                matchedProvider = p;
                                spec = found;
                                break;
                            }
                        }

                        if (spec is null || matchedProvider is null)
                        {
                            sw.Stop();
                            await mcp.RecordAuditAsync(resolved.TenantId, resolved.CompanyId, resolved.TokenId, resolved.TokenPrefix, method, toolName, "error", "mcp.tool.not_found", (int)sw.ElapsedMilliseconds, correlationId, ct).ConfigureAwait(false);
                            return Results.Json(JsonRpcError(idNode, -32602, $"Unknown tool: {toolName}"), JsonOpts);
                        }

                        if (!allowedScopeSet.Contains(spec.RequiredScope))
                        {
                            sw.Stop();
                            await mcp.RecordAuditAsync(resolved.TenantId, resolved.CompanyId, resolved.TokenId, resolved.TokenPrefix, method, toolName, "denied", "mcp.scope.denied", (int)sw.ElapsedMilliseconds, correlationId, ct).ConfigureAwait(false);
                            return Results.Json(JsonRpcError(idNode, -32003, $"Token lacks required scope '{spec.RequiredScope}' for tool '{toolName}'."), JsonOpts);
                        }

                        JsonElement argsEl = default;
                        if (hasParams && paramsEl.TryGetProperty("arguments", out var rawArgs) && rawArgs.ValueKind == JsonValueKind.Object)
                        {
                            argsEl = rawArgs;
                        }

                        try
                        {
                            var data = await matchedProvider.InvokeAsync(toolName, argsEl, ct).ConfigureAwait(false);
                            sw.Stop();
                            await mcp.RecordAuditAsync(resolved.TenantId, resolved.CompanyId, resolved.TokenId, resolved.TokenPrefix, method, toolName, "ok", null, (int)sw.ElapsedMilliseconds, correlationId, ct).ConfigureAwait(false);

                            var textJson = JsonSerializer.Serialize(data, JsonOpts);
                            var callResult = new JsonObject
                            {
                                ["content"] = new JsonArray
                            {
                                new JsonObject { ["type"] = "text", ["text"] = textJson },
                            },
                                ["isError"] = false,
                            };
                            return Results.Json(JsonRpcOk(idNode, callResult), JsonOpts);
                        }
                        catch (ErpException ex)
                        {
                            sw.Stop();
                            await mcp.RecordAuditAsync(resolved.TenantId, resolved.CompanyId, resolved.TokenId, resolved.TokenPrefix, method, toolName, "error", ex.Error.Code, (int)sw.ElapsedMilliseconds, correlationId, ct).ConfigureAwait(false);
                            var errResult = new JsonObject
                            {
                                ["content"] = new JsonArray
                            {
                                new JsonObject { ["type"] = "text", ["text"] = JsonSerializer.Serialize(new { error = ex.Error.Code, message = ex.Error.Message }, JsonOpts) },
                            },
                                ["isError"] = true,
                            };
                            return Results.Json(JsonRpcOk(idNode, errResult), JsonOpts);
                        }
                    }

                default:
                    return Results.Json(JsonRpcError(idNode, -32601, $"Method not found: {method}"), JsonOpts);
            }
        }
    }

    private static JsonObject BuildSchema(IReadOnlyList<McpToolProperty> props)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (var p in props)
        {
            properties[p.Name] = new JsonObject { ["type"] = p.Type, ["description"] = p.Description };
            if (p.Required) required.Add(p.Name);
        }
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties,
            ["required"] = required,
            ["additionalProperties"] = false,
        };
    }

    private static JsonObject ResourceResult(string uri, string text) => new()
    {
        ["contents"] = new JsonArray
        {
            new JsonObject
            {
                ["uri"] = uri,
                ["mimeType"] = "application/json",
                ["text"] = text,
            },
        },
    };

    private static JsonObject JsonRpcOk(JsonNode? id, JsonNode result) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id?.DeepClone(),
        ["result"] = result,
    };

    private static JsonObject JsonRpcError(JsonNode? id, int code, string message) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id?.DeepClone(),
        ["error"] = new JsonObject
        {
            ["code"] = code,
            ["message"] = message,
        },
    };
}
