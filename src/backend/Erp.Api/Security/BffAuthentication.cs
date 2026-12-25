using System.Security.Claims;
using Erp.Api.Http;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

namespace Erp.Api.Security;

/// <summary>Cấu hình BFF (section <c>Bff</c>); secret chỉ qua biến môi trường/secret store, không trong appsettings.</summary>
public sealed class BffOptions
{
    public string? Authority { get; set; }

    public string? ClientId { get; set; }

    public string? ClientSecret { get; set; }

    public int SessionIdleMinutes { get; set; } = 30;

    public int SessionAbsoluteHours { get; set; } = 10;

    public string StepUpAcrValue { get; set; } = "urn:erp:loa:mfa";

    public string[] MfaAcrValues { get; set; } = ["urn:erp:loa:mfa", "mfa", "2"];

    /// <summary>Chỉ dùng khi chạy thử cục bộ qua HTTP trên loopback; mặc định false (production luôn bắt buộc HTTPS).</summary>
    public bool AllowHttpMetadataInDevelopment { get; set; }
}

/// <summary>
/// BFF OIDC (BLUEPRINT §5, ARCH-IAM): Authorization Code + PKCE với Keycloak; token không xuống trình duyệt, phiên là cookie
/// <c>__Host-erp-session</c> HttpOnly/Secure/SameSite=Lax. API không redirect: thiếu phiên → 401 ProblemDetails.
/// </summary>
public static class BffAuthentication
{
    public const string CookieName = "__Host-erp-session";
    public const string OidcScheme = OpenIdConnectDefaults.AuthenticationScheme;
    public const string SessionIdClaim = "erp_sid";
    public const string SessionManagementIdClaim = "erp_session_id";

    public static IServiceCollection AddBffAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var bff = configuration.GetSection("Bff").Get<BffOptions>() ?? new BffOptions();
        new SessionLifetime(bff.SessionIdleMinutes, bff.SessionAbsoluteHours).Validate();
        services.AddSingleton(bff);
        services.AddSingleton<BackchannelLogoutValidator>();
        var devHttp = bff.AllowHttpMetadataInDevelopment;
        var authBuilder = services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = devHttp ? "erp-session-dev" : CookieName;
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = devHttp ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.Path = "/";
                options.ExpireTimeSpan = TimeSpan.FromMinutes(bff.SessionIdleMinutes);
                options.SlidingExpiration = true;
                options.Events.OnSigningIn = async context =>
                {
                    // Chỉ sau OIDC validated principal; bỏ mọi claim session do upstream trả về.
                    var identity = (ClaimsIdentity)context.Principal!.Identity!;
                    foreach (var item in context.Principal.Identities)
                        foreach (var claim in item.Claims.Where(claim => claim.Type.StartsWith("erp_", StringComparison.Ordinal)).ToArray()) item.RemoveClaim(claim);
                    var registry = context.HttpContext.RequestServices.GetRequiredService<ISessionRegistry>();
                    var existingSecret = context.HttpContext.User.FindFirstValue(SessionIdClaim);
                    var existingIdText = context.HttpContext.User.FindFirstValue(SessionManagementIdClaim);
                    if (context.Properties.Items.ContainsKey("erp_step_up") && existingSecret is not null && Guid.TryParse(existingIdText, out var existingId))
                    {
                        var upgraded = context.Principal.ToAuthenticatedPrincipal(bff.MfaAcrValues) with { SessionId = existingId };
                        if (await registry.RecordStepUpAsync(upgraded, existingSecret, context.HttpContext.RequestAborted).ConfigureAwait(false))
                        {
                            identity.AddClaim(new Claim(SessionIdClaim, existingSecret));
                            identity.AddClaim(new Claim(SessionManagementIdClaim, existingId.ToString("D")));
                            return;
                        }
                    }
                    var session = await registry
                        .RegisterAsync(context.Principal.ToAuthenticatedPrincipal(bff.MfaAcrValues), new(bff.SessionIdleMinutes, bff.SessionAbsoluteHours), context.HttpContext.RequestAborted).ConfigureAwait(false);
                    identity.AddClaim(new Claim(SessionIdClaim, session.Secret));
                    identity.AddClaim(new Claim(SessionManagementIdClaim, session.Id.ToString("D")));
                };
                options.Events.OnValidatePrincipal = async context =>
                {
                    var secret = context.Principal?.FindFirstValue(SessionIdClaim);
                    if (context.Principal is null || secret is null || !Guid.TryParse(context.Principal.FindFirstValue(SessionManagementIdClaim), out _))
                    {
                        context.RejectPrincipal();
                        return;
                    }
                    var path = context.HttpContext.Request.Path;
                    var touch = path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) || path.Equals("/bff/session", StringComparison.OrdinalIgnoreCase);
                    if (!await context.HttpContext.RequestServices.GetRequiredService<ISessionRegistry>()
                        .ValidateAsync(context.Principal.ToAuthenticatedPrincipal(), secret, touch, context.HttpContext.RequestAborted).ConfigureAwait(false)) context.RejectPrincipal();
                };
                options.Events.OnRedirectToLogin = context => WriteProblemAsync(context.HttpContext, StatusCodes.Status401Unauthorized, "iam.session.required", "Cần đăng nhập.");
                options.Events.OnRedirectToAccessDenied = context => WriteProblemAsync(context.HttpContext, StatusCodes.Status403Forbidden, "iam.access.denied", "Không có quyền.");
            });

        if (!string.IsNullOrWhiteSpace(bff.Authority) && !string.IsNullOrWhiteSpace(bff.ClientId))
        {
            authBuilder.AddOpenIdConnect(OidcScheme, options =>
            {
                options.Authority = bff.Authority;
                options.ClientId = bff.ClientId;
                options.ClientSecret = bff.ClientSecret;
                options.ResponseType = "code";
                options.UsePkce = true;
                options.SaveTokens = false;
                options.MapInboundClaims = false;
                options.GetClaimsFromUserInfoEndpoint = true;
                options.RequireHttpsMetadata = !devHttp;
                options.CallbackPath = "/bff/signin-oidc";
                options.SignedOutCallbackPath = "/bff/signout-callback-oidc";
                options.Scope.Clear();
                options.Scope.Add("openid");
                options.Scope.Add("profile");
                options.Scope.Add("email");
                options.TokenValidationParameters.NameClaimType = "name";
                options.CorrelationCookie.SecurePolicy = devHttp ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                options.NonceCookie.SecurePolicy = devHttp ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                if (devHttp)
                {
                    options.ResponseMode = "query";
                    options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                    options.NonceCookie.SameSite = SameSiteMode.Lax;
                }
                options.Events.OnRedirectToIdentityProvider = context =>
                {
                    if (context.Properties.Items.ContainsKey("erp_step_up"))
                    {
                        context.ProtocolMessage.AcrValues = bff.StepUpAcrValue;
                        context.ProtocolMessage.MaxAge = "0";
                    }
                    return Task.CompletedTask;
                };
            });
        }
        services.AddAuthorization();
        return services;
    }

    private static readonly HashSet<string> MfaAmrValues = new(StringComparer.OrdinalIgnoreCase)
        { "mfa", "otp", "totp", "hwk", "swk", "webauthn", "fido" };

    public static AuthenticatedPrincipal ToAuthenticatedPrincipal(this ClaimsPrincipal user, IReadOnlyCollection<string>? mfaAcrValues = null)
    {
        ArgumentNullException.ThrowIfNull(user);
        var subject = user.FindFirst("sub")
            ?? throw new ErpException(new ErpError("iam.session.required", ErrorKind.Unauthenticated, "Phiên không hợp lệ."));
        var displayName = user.FindFirstValue("name") ?? user.FindFirstValue("preferred_username");
        var email = user.FindFirstValue("email")?.Trim().ToLowerInvariant();
        var emailVerified = string.Equals(user.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(email);
        var idpSid = user.FindFirstValue("sid");
        DateTimeOffset? authTime = long.TryParse(user.FindFirstValue("auth_time"), System.Globalization.CultureInfo.InvariantCulture, out var unix)
            ? DateTimeOffset.FromUnixTimeSeconds(unix) : null;
        var acr = user.FindFirstValue("acr");
        var mfa = user.FindAll("amr").Any(c => MfaAmrValues.Contains(c.Value))
            || (!string.IsNullOrWhiteSpace(acr) && (mfaAcrValues ?? ["urn:erp:loa:mfa", "mfa", "2"]).Contains(acr, StringComparer.OrdinalIgnoreCase));
        return new AuthenticatedPrincipal(subject.Issuer, subject.Value, displayName,
            Guid.TryParse(user.FindFirstValue(SessionManagementIdClaim), out var sessionId) ? sessionId : null,
            emailVerified ? email : null, emailVerified, idpSid, authTime, mfa);
    }

    /// <summary>/bff/login, /bff/logout, /bff/session — hợp đồng src/web/erp/src/session/types.ts.</summary>
    public static IEndpointRouteBuilder MapBffEndpoints(this IEndpointRouteBuilder app)
    {
        var bff = app.MapGroup("/bff").WithTags("BFF");

        bff.MapGet("/login", (HttpContext http, BffOptions options, string? returnUrl) =>
            {
                if (string.IsNullOrWhiteSpace(options.Authority) || string.IsNullOrWhiteSpace(options.ClientId))
                {
                    return Results.Problem(ProblemResults.Create(http, StatusCodes.Status503ServiceUnavailable, "iam.oidc.not_configured", "OIDC/Keycloak chưa được cấu hình (thiếu Bff:Authority hoặc Bff:ClientId)."));
                }
                var target = IsLocalPath(returnUrl) ? returnUrl! : "/";
                return Results.Challenge(new AuthenticationProperties { RedirectUri = target }, [OidcScheme]);
            })
            .AllowAnonymous()
            .ExcludeFromDescription();

        bff.MapGet("/step-up", (HttpContext http, BffOptions options, string? returnUrl) =>
            {
                if (string.IsNullOrWhiteSpace(options.Authority) || string.IsNullOrWhiteSpace(options.ClientId))
                {
                    return Results.Problem(ProblemResults.Create(http, StatusCodes.Status503ServiceUnavailable, "iam.oidc.not_configured", "OIDC/Keycloak chưa được cấu hình (thiếu Bff:Authority hoặc Bff:ClientId)."));
                }
                var target = IsLocalPath(returnUrl) ? returnUrl! : "/";
                var props = new AuthenticationProperties { RedirectUri = target };
                props.Items["erp_step_up"] = "1";
                return Results.Challenge(props, [OidcScheme]);
            })
            .RequireAuthorization()
            .ExcludeFromDescription();

        bff.MapPost("/backchannel-logout", async (HttpContext http, BackchannelLogoutValidator validator, ISessionRegistry sessions, CancellationToken ct) =>
            {
                if (http.Request.ContentLength is null or <= 0 or > 16384
                    || http.Request.ContentType?.Split(';', 2)[0].Trim().Equals("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) != true)
                {
                    return Results.Problem(ProblemResults.Create(http, StatusCodes.Status400BadRequest, "iam.backchannel.invalid_request", "Yêu cầu backchannel logout không hợp lệ."));
                }
                var form = await http.Request.ReadFormAsync(ct).ConfigureAwait(false);
                var token = form["logout_token"].ToString();
                var command = await validator.ValidateAsync(token, ct).ConfigureAwait(false);
                var outcome = await sessions.RevokeFromBackchannelAsync(command, ct).ConfigureAwait(false);
                if (outcome.Replayed)
                {
                    return Results.Problem(ProblemResults.Create(http, StatusCodes.Status400BadRequest, "iam.backchannel.replay", "logout_token đã được xử lý."));
                }
                return Results.Ok(new { revoked = outcome.RevokedSessions });
            })
            .AllowAnonymous()
            .ExcludeFromDescription();

        bff.MapPost("/logout", async (HttpContext http, ISessionRegistry sessions, CancellationToken ct) =>
            {
                await sessions.RevokeCurrentAsync(http.User.ToAuthenticatedPrincipal(), http.User.FindFirstValue(SessionIdClaim) ?? throw SessionErrors.Required(), ct).ConfigureAwait(false);
                http.Response.Cookies.Delete(CsrfTokens.CookieName, new CookieOptions { Secure = true, SameSite = SameSiteMode.Strict, Path = "/" });
                return Results.SignOut(new AuthenticationProperties { RedirectUri = "/" }, [CookieAuthenticationDefaults.AuthenticationScheme, OidcScheme]);
            })
            .RequireAuthorization()
            .ExcludeFromDescription();

        bff.MapGet("/session", async (HttpContext http, IMembershipResolver memberships, CsrfTokens csrf, CancellationToken cancellationToken) =>
            {
                var session = await memberships.GetSessionAsync(http.User.ToAuthenticatedPrincipal(), cancellationToken).ConfigureAwait(false)
                    ?? throw new ErpException(new ErpError("iam.user.inactive", ErrorKind.Forbidden, "Tài khoản không hoạt động."));
                csrf.EnsureCookie(http);
                return TypedResults.Ok(new SessionResponse(
                    new SessionUser(session.UserId, session.DisplayName),
                    session.Memberships
                        .Select(m => new SessionMembership(m.TenantId, m.TenantName, m.Companies.Select(c => new SessionCompany(c.Id, c.Code, c.Name)).ToList()))
                        .ToList()));
            })
            .RequireAuthorization()
            .WithName("GetBffSession")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        return app;
    }

    private static bool IsLocalPath(string? url) =>
        !string.IsNullOrEmpty(url) && url[0] == '/' && (url.Length == 1 || (url[1] != '/' && url[1] != '\\')) && !url.Contains("://", StringComparison.Ordinal);

    private static Task WriteProblemAsync(HttpContext context, int status, string code, string title) =>
        ProblemResults.WriteAsync(context, ProblemResults.Create(context, status, code, title));
}

public sealed record SessionUser(Guid Id, string DisplayName);

public sealed record SessionCompany(Guid Id, string Code, string Name);

public sealed record SessionMembership(Guid TenantId, string TenantName, IReadOnlyList<SessionCompany> Companies);

public sealed record SessionResponse(SessionUser User, IReadOnlyList<SessionMembership> Memberships);
