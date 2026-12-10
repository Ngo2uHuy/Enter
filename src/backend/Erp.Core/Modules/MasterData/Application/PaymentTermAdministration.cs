using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.MasterData.Application;

[Capability("MDM-05")]
public sealed class PaymentTermAdministration(ITransactionRunner transactions, IRatesTermsCoaStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<PaymentTermDto>> ListPaymentTermsAsync(string? afterCode, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "limit 1..100.");
        return transactions.ReadAsync(async c =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(MasterDataPermissions.TermsView, c).ConfigureAwait(false);
            return await store.ListPaymentTermsAsync(afterCode, limit, c).ConfigureAwait(false);
        }, ct);
    }

    public Task<PaymentTermDto> CreatePaymentTermAsync(CreatePaymentTermCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var code = cmd.Code?.Trim().ToUpperInvariant() ?? "";
        if (code.Length is < 2 or > 50 || !code.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')) throw Invalid("code", "2..50 ASCII.");
        if (string.IsNullOrWhiteSpace(cmd.Name) || cmd.Name.Trim().Length > 150) throw Invalid("name", "Max 150.");
        if (cmd.NetDays is < 0 or > 3650) throw Invalid("netDays", "0..3650.");
        if (cmd.CutoffDay is < 1 or > 31) throw Invalid("cutoffDay", "1..31.");
        if (cmd.HolidayPolicy is not ("next_business_day" or "previous_business_day" or "exact")) throw Invalid("holidayPolicy", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(MasterDataPermissions.TermsConfigure, ct).ConfigureAwait(false);
            var term = new PaymentTermDto(ids.NewId(), code, cmd.Name.Trim(), cmd.NetDays, cmd.CutoffDay, cmd.HolidayPolicy, "active", 1);
            await store.InsertPaymentTermAsync(term, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("mdm.terms.created", "mdm.terms", term.Id, "MDM-05", "Create payment term", After: JsonSerializer.SerializeToElement(term)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "mdm.terms", term.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return term;
        }, cancellationToken);
    }

    private void RequireTenantScope() { if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null) throw new ErpException(PlatformErrors.Forbidden("mdm.tenant_scope")); _ = scopes.Current.RequiredTenant; }
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "mdm.input.invalid", m));
}
