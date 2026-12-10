using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Application.Ports;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Reference;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Finance.Application;

[Capability("FIN-01")]
public sealed class LedgerAdministration(ITransactionRunner transactions, IFinanceFoundationStore store, ICurrencyCatalog currencies,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<LedgerDto>> ListLedgersAsync(int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 100) throw Invalid("limit", "1..100.");
        return transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(FinancePermissions.LedgerView, c).ConfigureAwait(false); return await store.ListLedgersAsync(limit, c).ConfigureAwait(false); }, ct);
    }

    public Task<LedgerDto> CreateLedgerAsync(CreateLedgerCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var code = Code(cmd.Code, "code", 32);
        var name = Text(cmd.Name, "name", 200);
        if (cmd.LedgerType is not ("primary" or "secondary" or "statutory")) throw Invalid("ledgerType", "Invalid.");
        var std = Code(cmd.AccountingStandard, "accountingStandard", 32);
        var cur = Code(cmd.FunctionalCurrency, "functionalCurrency", 10);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.LedgerConfigure, ct).ConfigureAwait(false);
            if (await currencies.FindAsync(cur, ct).ConfigureAwait(false) is null) throw Invalid("functionalCurrency", "Unknown.");
            var dto = new LedgerDto(ids.NewId(), code, name, cmd.LedgerType, std, cur, "active", 1);
            await store.InsertLedgerAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.ledger.created", "fin.ledger", dto.Id, "FIN-01", "Create ledger", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.ledger", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<FinanceDimensionTypeDto>> ListDimensionTypesAsync(CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(FinancePermissions.LedgerView, c).ConfigureAwait(false); return await store.ListDimensionTypesAsync(c).ConfigureAwait(false); }, ct);

    public Task<FinanceDimensionTypeDto> CreateDimensionTypeAsync(string code, string name, CancellationToken cancellationToken)
    {
        var c = Code(code, "code", 32);
        var n = Text(name, "name", 120);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.LedgerConfigure, ct).ConfigureAwait(false);
            var dto = new FinanceDimensionTypeDto(ids.NewId(), c, n, "active");
            await store.InsertDimensionTypeAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.dimension_type.created", "fin.dimension", dto.Id, "FIN-01", "Dimension type", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.dimension_type", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<FinanceDimensionValueDto>> ListDimensionValuesAsync(Guid? typeId, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(FinancePermissions.LedgerView, c).ConfigureAwait(false); return await store.ListDimensionValuesAsync(typeId, c).ConfigureAwait(false); }, ct);

    public Task<FinanceDimensionValueDto> CreateDimensionValueAsync(Guid typeId, string code, string name, CancellationToken cancellationToken)
    {
        if (typeId == Guid.Empty) throw Invalid("dimensionTypeId", "Required.");
        var c = Code(code, "code", 32);
        var n = Text(name, "name", 120);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(FinancePermissions.LedgerConfigure, ct).ConfigureAwait(false);
            var dto = new FinanceDimensionValueDto(ids.NewId(), typeId, c, n, "active");
            await store.InsertDimensionValueAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fin.dimension_value.created", "fin.dimension", dto.Id, "FIN-01", "Dimension value", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fin.dimension_value", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("fin.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Code(string? v, string f, int max) { var s = (v?.Trim() ?? "").ToUpperInvariant(); if (s.Length < 1 || s.Length > max || !s.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.')) throw Invalid(f, "ASCII."); return s; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "fin.input.invalid", m));
}
