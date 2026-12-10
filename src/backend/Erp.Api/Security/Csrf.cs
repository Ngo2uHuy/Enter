using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Erp.Api.Http;
using Microsoft.AspNetCore.DataProtection;

namespace Erp.Api.Security;

/// <summary>
/// CSRF double-submit có ký (hợp đồng src/web/erp/src/api/csrf.ts): cookie <c>XSRF-TOKEN</c> đọc được bởi JS, client echo vào
/// header <c>X-CSRF-Token</c>. Token = DataProtection(session id) nên cookie bị "tossing" từ subdomain không khớp phiên.
/// Thêm lớp chặn <c>Sec-Fetch-Site: cross-site</c>.
/// </summary>
public sealed class CsrfTokens(IDataProtectionProvider provider)
{
    public const string CookieName = "XSRF-TOKEN";
    public const string HeaderName = "X-CSRF-Token";
    public const string LogoutFormFieldName = "__RequestVerificationToken";

    private readonly IDataProtector _protector = provider.CreateProtector("Erp.Bff.Csrf.v1");

    public void EnsureCookie(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var sid = context.User.FindFirstValue(BffAuthentication.SessionIdClaim);
        if (sid is null || IsValidFor(context.Request.Cookies[CookieName], sid))
        {
            return;
        }

        context.Response.Cookies.Append(CookieName, _protector.Protect(sid), new CookieOptions
        {
            HttpOnly = false,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/",
            IsEssential = true,
        });
    }

    public bool Validate(HttpContext context, string? logoutFormToken = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (string.Equals(context.Request.Headers["Sec-Fetch-Site"].ToString(), "cross-site", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var sid = context.User.FindFirstValue(BffAuthentication.SessionIdClaim);
        var header = logoutFormToken ?? context.Request.Headers[HeaderName].ToString();
        var cookie = context.Request.Cookies[CookieName];
        return sid is not null
            && cookie is not null
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(header), Encoding.UTF8.GetBytes(cookie))
            && IsValidFor(header, sid);
    }

    private bool IsValidFor(string? token, string sid)
    {
        if (string.IsNullOrEmpty(token))
        {
            return false;
        }

        try
        {
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(_protector.Unprotect(token)), Encoding.UTF8.GetBytes(sid));
        }
        catch (CryptographicException)
        {
            return false;
        }
    }
}

public static class CsrfMiddleware
{
    private static readonly HashSet<string> SafeMethods = new(StringComparer.OrdinalIgnoreCase) { "GET", "HEAD", "OPTIONS", "TRACE" };

    /// <summary>Đặt sau UseAuthentication: cấp lại cookie khi thiếu/lệch phiên; unsafe method trên /api, /bff phải qua kiểm CSRF.</summary>
    public static IApplicationBuilder UseBffCsrf(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var csrf = context.RequestServices.GetRequiredService<CsrfTokens>();
            var path = context.Request.Path;
            var protectedPath = path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
                || (path.StartsWithSegments("/bff", StringComparison.OrdinalIgnoreCase)
                    && !path.StartsWithSegments("/bff/signin-oidc", StringComparison.OrdinalIgnoreCase)
                    && !path.StartsWithSegments("/bff/signout-callback-oidc", StringComparison.OrdinalIgnoreCase)
                    && !path.StartsWithSegments("/bff/backchannel-logout", StringComparison.OrdinalIgnoreCase));
            string? logoutFormToken = null;
            if (HttpMethods.IsPost(context.Request.Method) && path.Equals("/bff/logout", StringComparison.OrdinalIgnoreCase)
                && context.Request.ContentLength is > 0 and <= 8192
                && context.Request.ContentType?.Split(';', 2)[0].Trim().Equals("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) == true)
            {
                var form = await context.Request.ReadFormAsync(context.RequestAborted).ConfigureAwait(false);
                if (form.Count == 1 && form[CsrfTokens.LogoutFormFieldName].Count == 1) logoutFormToken = form[CsrfTokens.LogoutFormFieldName][0];
            }
            if (protectedPath && !SafeMethods.Contains(context.Request.Method)
                && context.User.Identity?.IsAuthenticated == true && !csrf.Validate(context, logoutFormToken))
            {
                await ProblemResults.WriteAsync(
                    context,
                    ProblemResults.Create(context, StatusCodes.Status403Forbidden, "platform.csrf.invalid", "CSRF token không hợp lệ.")).ConfigureAwait(false);
                return;
            }

            if (context.User.Identity?.IsAuthenticated == true)
            {
                csrf.EnsureCookie(context);
            }

            await next(context).ConfigureAwait(false);
        });
}
