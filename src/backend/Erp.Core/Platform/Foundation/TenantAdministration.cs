using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Foundation;

[Capability("FND-01")]
[Capability("FND-06")]
public sealed class TenantAdministration(ITransactionRunner transactions, IFoundationTenantStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes)
{
    public Task<TenantInfo> GetTenantAsync(CancellationToken cancellationToken)
        => transactions.ReadAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(FoundationPermissions.TenantView, ct).ConfigureAwait(false);
            return await store.GetCurrentTenantAsync(ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("tenant"));
        }, cancellationToken);

    public Task<TenantEntitlement> GetEntitlementAsync(CancellationToken cancellationToken)
        => transactions.ReadAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(FoundationPermissions.EntitlementView, ct).ConfigureAwait(false);
            return await store.GetEntitlementAsync(ct).ConfigureAwait(false);
        }, cancellationToken);

    public Task<ProvisionedTenantResult> ProvisionAsync(ProvisionTenantCommand command, string correlationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrWhiteSpace(command.ProvisioningKey) || command.ProvisioningKey.Trim().Length is < 8 or > 128)
            throw Invalid("provisioningKey", "ProvisioningKey từ 8..128 ký tự.");
        if (string.IsNullOrWhiteSpace(command.Code) || command.Code.Trim().Length is < 2 or > 64 || !command.Code.Trim().All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
            throw Invalid("code", "Mã tenant gồm chữ/số ASCII, -/_, từ 2..64 ký tự.");
        if (string.IsNullOrWhiteSpace(command.Name) || command.Name.Trim().Length > 200)
            throw Invalid("name", "Tên tenant bắt buộc, tối đa 200 ký tự.");
        if (string.IsNullOrWhiteSpace(command.PlanId) || command.PlanId.Trim().Length > 64)
            throw Invalid("planId", "Gói dịch vụ bắt buộc.");
        if (string.IsNullOrWhiteSpace(command.HomeRegion) || command.HomeRegion.Trim().Length > 64)
            throw Invalid("homeRegion", "Vùng cư trú dữ liệu bắt buộc.");
        var ownerEmail = InvitationIntegrity.NormalizeEmail(command.OwnerEmail);
        var normalized = command with
        {
            ProvisioningKey = command.ProvisioningKey.Trim(),
            Code = command.Code.Trim().ToUpperInvariant(),
            Name = command.Name.Trim(),
            PlanId = command.PlanId.Trim(),
            HomeRegion = command.HomeRegion.Trim(),
            OwnerEmail = ownerEmail,
            OwnerDisplayName = string.IsNullOrWhiteSpace(command.OwnerDisplayName) ? null : command.OwnerDisplayName.Trim(),
        };
        return store.ProvisionTenantAsync(normalized, correlationId, cancellationToken);
    }

    public Task<TenantInfo> SuspendAsync(Guid tenantId, long version, string reason, string correlationId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw Invalid("reason", "Lý do tạm ngưng bắt buộc, tối đa 500 ký tự.");
        return store.SuspendTenantAsync(tenantId, version, reason.Trim(), correlationId, cancellationToken);
    }

    public Task<TenantEntitlement> ConfigureEntitlementAsync(Guid tenantId, ConfigureEntitlementCommand command, string correlationId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (string.IsNullOrWhiteSpace(command.PlanCode) || command.PlanCode.Trim().Length > 64) throw Invalid("planCode", "Mã gói bắt buộc.");
        if (command.MaxUsers < 1 || command.MaxCompanies < 1 || command.MaxStorageGb < 1 || command.ApiRpmLimit < 60 || command.GraceDays is < 0 or > 90)
            throw Invalid("limits", "Hạn mức gói dịch vụ ngoài miền cho phép.");
        if (command.State is not ("active" or "grace" or "throttled"))
            throw Invalid("state", "Trạng thái entitlement phải là active, grace hoặc throttled.");
        if (command.EnabledModules is null || command.EnabledModules.Count == 0 || command.EnabledModules.Any(string.IsNullOrWhiteSpace))
            throw Invalid("enabledModules", "Cần ít nhất một module được bật.");
        if (string.IsNullOrWhiteSpace(command.Reason) || command.Reason.Trim().Length > 500)
            throw Invalid("reason", "Lý do bắt buộc, tối đa 500 ký tự.");
        return store.ConfigureEntitlementAsync(tenantId, command with { PlanCode = command.PlanCode.Trim(), Reason = command.Reason.Trim() }, correlationId, cancellationToken);
    }

    private void RequireTenantScope()
    {
        if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null)
            throw new ErpException(PlatformErrors.Forbidden("fnd.tenant_scope"));
        _ = scopes.Current.RequiredTenant;
    }

    private static ErpException Invalid(string field, string message) => new(PlatformErrors.InvalidField(field, "fnd.input.invalid", message));
}
