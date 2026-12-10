using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Identity;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Erp.Api.Security;

/// <summary>Xác thực OIDC Back-Channel Logout 1.0 JWT bằng JWKS/issuer từ cấu hình OIDC; fail-closed khi thiếu cấu hình hoặc sai chữ ký/events/nonce.</summary>
public sealed class BackchannelLogoutValidator(IOptionsMonitor<OpenIdConnectOptions> oidcOptions, BffOptions bff)
{
    private const string BackchannelEventKey = "http://schemas.openid.net/event/backchannel-logout";
    private readonly JsonWebTokenHandler _handler = new();

    public async Task<BackchannelLogoutCommand> ValidateAsync(string logoutToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(logoutToken) || logoutToken.Length > 16384)
            throw Invalid("Thiếu hoặc sai định dạng logout_token.");
        var options = oidcOptions.Get(BffAuthentication.OidcScheme);
        if (options.ConfigurationManager is null || string.IsNullOrWhiteSpace(bff.ClientId))
            throw Invalid("OIDC configuration chưa sẵn sàng để xác thực backchannel logout.");

        var config = await options.ConfigurationManager.GetConfigurationAsync(cancellationToken).ConfigureAwait(false);
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = config.Issuer,
            ValidateAudience = true,
            ValidAudience = bff.ClientId,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = config.SigningKeys,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
        var result = await _handler.ValidateTokenAsync(logoutToken, parameters).ConfigureAwait(false);
        if (!result.IsValid || result.SecurityToken is not JsonWebToken jwt)
            throw Invalid("logout_token không hợp lệ hoặc chữ ký không khớp.");

        if (jwt.TryGetPayloadValue<object>("nonce", out _))
            throw Invalid("OIDC Back-Channel Logout cấm chứa claim nonce.");
        if (!jwt.TryGetPayloadValue<string>("jti", out var jti) || string.IsNullOrWhiteSpace(jti))
            throw Invalid("logout_token thiếu claim jti.");
        if (!HasBackchannelEvent(jwt))
            throw Invalid("logout_token thiếu events backchannel-logout hợp lệ.");

        jwt.TryGetPayloadValue<string>("sub", out var sub);
        jwt.TryGetPayloadValue<string>("sid", out var sid);
        if (string.IsNullOrWhiteSpace(sub) && string.IsNullOrWhiteSpace(sid))
            throw Invalid("logout_token phải có ít nhất sub hoặc sid.");

        var exp = jwt.ValidTo == DateTime.MinValue ? DateTimeOffset.UtcNow.AddMinutes(10) : new DateTimeOffset(jwt.ValidTo, TimeSpan.Zero);
        return new BackchannelLogoutCommand(config.Issuer, jti.Trim(), string.IsNullOrWhiteSpace(sub) ? null : sub.Trim(),
            string.IsNullOrWhiteSpace(sid) ? null : sid.Trim(), exp);
    }

    private static bool HasBackchannelEvent(JsonWebToken jwt)
    {
        if (!jwt.TryGetPayloadValue<JsonElement>("events", out var events) || events.ValueKind != JsonValueKind.Object)
            return false;
        return events.TryGetProperty(BackchannelEventKey, out var evt) && evt.ValueKind == JsonValueKind.Object;
    }

    private static ErpException Invalid(string message) => new(new ErpError("iam.backchannel.invalid_token", ErrorKind.Validation, message));
}
