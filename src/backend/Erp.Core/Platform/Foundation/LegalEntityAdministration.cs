using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Reference;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Foundation;

[Capability("FND-02")]
public sealed class LegalEntityAdministration(ITransactionRunner transactions, ILegalEntityStore store,
    IFoundationTenantStore tenantStore, ICurrencyCatalog currencies, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IOutboxWriter outbox, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<EntityGroup>> ListGroupsAsync(string? afterCode, int limit, CancellationToken ct)
    {
        ValidateLimit(limit);
        return ReadAsync(FoundationPermissions.LegalEntityView, c => store.ListGroupsAsync(afterCode, limit, c), ct);
    }

    public Task<EntityGroup> CreateGroupAsync(CreateEntityGroupCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var code = ValidateCode(command.Code, "code");
        var name = ValidateText(command.Name, "name", 200);
        var currency = command.ReportingCurrency.Trim().ToUpperInvariant();
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(FoundationPermissions.LegalEntityCreate, ct).ConfigureAwait(false);
            if (await currencies.FindAsync(currency, ct).ConfigureAwait(false) is null) throw Invalid("reportingCurrency", "Mã tiền tệ báo cáo không hợp lệ.");
            if (idempotency.Replay is { } replay)
            {
                ReplayError(replay);
                var existing = (await store.ListGroupsAsync(null, 100, ct).ConfigureAwait(false)).FirstOrDefault(g => g.Id == replay.ResourceId);
                return existing ?? throw Conflict();
            }
            var group = new EntityGroup(ids.NewId(), code, name, currency, "active", 1);
            await store.InsertGroupAsync(group, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fnd.group.created", "fnd.group", group.Id, "FND-02", "Create entity group", After: JsonSerializer.SerializeToElement(group)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fnd.group", group.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return group;
        }, cancellationToken);
    }

    public Task<IReadOnlyList<LegalEntity>> ListAsync(string? afterCode, int limit, CancellationToken ct)
    {
        ValidateLimit(limit);
        return ReadAsync(FoundationPermissions.LegalEntityView, c => store.ListLegalEntitiesAsync(afterCode, limit, c), ct);
    }

    public Task<LegalEntity> GetAsync(Guid companyId, CancellationToken ct)
        => ReadAsync(FoundationPermissions.LegalEntityView, async c => await store.GetLegalEntityAsync(companyId, c).ConfigureAwait(false) ?? throw Missing("legal entity"), ct);

    public Task<IReadOnlyList<LegalEntityChange>> ListChangesAsync(Guid companyId, int limit, CancellationToken ct)
    {
        ValidateLimit(limit);
        return ReadAsync(FoundationPermissions.LegalEntityView, async c =>
        {
            _ = await store.GetLegalEntityAsync(companyId, c).ConfigureAwait(false) ?? throw Missing("legal entity");
            return await store.ListChangesAsync(companyId, limit, c).ConfigureAwait(false);
        }, ct);
    }

    public Task<LegalEntity> CreateAsync(CreateLegalEntityCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var code = ValidateCode(command.Code, "code");
        var legalName = ValidateText(command.LegalName, "legalName", 200);
        var country = command.CountryCode.Trim().ToUpperInvariant();
        if (country.Length != 2 || !country.All(char.IsAsciiLetterUpper)) throw Invalid("countryCode", "Mã quốc gia ISO 2 ký tự.");
        var currency = command.FunctionalCurrency.Trim().ToUpperInvariant();
        var tz = ValidateText(command.Timezone, "timezone", 64);
        var regime = ValidateRegime(command.AccountingRegime);
        if (command.FiscalYearStartMonth is < 1 or > 12) throw Invalid("fiscalYearStartMonth", "Tháng bắt đầu từ 1..12.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(FoundationPermissions.LegalEntityCreate, ct).ConfigureAwait(false);
            if (await currencies.FindAsync(currency, ct).ConfigureAwait(false) is null) throw Invalid("functionalCurrency", "Mã tiền tệ không hợp lệ.");
            if (idempotency.Replay is { } replay)
            {
                ReplayError(replay);
                return await store.GetLegalEntityAsync(replay.ResourceId ?? Guid.Empty, ct).ConfigureAwait(false) ?? throw Missing("legal entity");
            }
            var entitlement = await tenantStore.GetEntitlementAsync(ct).ConfigureAwait(false);
            var activeCount = await store.CountActiveCompaniesAsync(ct).ConfigureAwait(false);
            if (activeCount >= entitlement.MaxCompanies && entitlement.State != "grace")
                throw new ErpException(new ErpError("fnd.entitlement.company_limit_reached", ErrorKind.Forbidden, "Đã đạt hạn mức số pháp nhân của gói dịch vụ."));
            if (command.GroupId is { } groupId && !await store.GroupExistsAsync(groupId, ct).ConfigureAwait(false))
                throw Missing("entity group");
            var entity = new LegalEntity(ids.NewId(), command.GroupId, code, legalName, NormalizeOptional(command.TaxRegistration, 64),
                country, currency, tz, command.FiscalYearStartMonth, regime, "active", 1);
            await store.InsertLegalEntityAsync(entity, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fnd.legal_entity.created", "fnd.legal_entity", entity.Id, "FND-02", "Create legal entity", After: JsonSerializer.SerializeToElement(entity)), ct).ConfigureAwait(false);
            await outbox.AppendAsync(new IntegrationEvent("fnd.legal_entity_created", 1, entity.Id, "fnd.legal_entity", entity.Id, 1, JsonSerializer.SerializeToElement(new { companyId = entity.Id, entity.Code })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fnd.legal_entity", entity.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return entity;
        }, cancellationToken);
    }

    public Task<LegalEntityChange> ProposeChangeAsync(ProposeLegalEntityChangeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var legalName = ValidateText(command.LegalName, "legalName", 200);
        var currency = command.FunctionalCurrency.Trim().ToUpperInvariant();
        var regime = ValidateRegime(command.AccountingRegime);
        var reason = ValidateText(command.Reason, "reason", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(FoundationPermissions.LegalEntityEdit, ct).ConfigureAwait(false);
            if (await currencies.FindAsync(currency, ct).ConfigureAwait(false) is null) throw Invalid("functionalCurrency", "Mã tiền tệ không hợp lệ.");
            if (idempotency.Replay is { } replay)
            {
                ReplayError(replay);
                return await store.GetChangeAsync(replay.ResourceId ?? Guid.Empty, ct).ConfigureAwait(false) ?? throw Missing("legal entity change");
            }
            var current = await store.GetLegalEntityAsync(command.CompanyId, ct).ConfigureAwait(false) ?? throw Missing("legal entity");
            if (current.Version != command.Version) throw new ErpException(PlatformErrors.VersionMismatch());
            if (current.HasPostedJournals && (currency != current.FunctionalCurrency || regime != current.AccountingRegime))
                throw new ErpException(new ErpError("fnd.company.locked_after_posting", ErrorKind.Conflict, "Đã có bút toán ghi sổ; không thể đổi tiền tệ hoặc chế độ kế toán."));
            var change = new LegalEntityChange(ids.NewId(), current.Id, current.Version, legalName, NormalizeOptional(command.TaxRegistration, 64),
                currency, regime, "pending_approval", Actor, null, "", reason);
            change = change with { Checksum = FoundationIntegrity.LegalEntityChangeHash(Tenant, change) };
            await store.InsertChangeAsync(change, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("fnd.legal_entity.change_proposed", "fnd.legal_entity", current.Id, "FND-02", reason, After: JsonSerializer.SerializeToElement(change)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "fnd.legal_entity_change", change.Id, current.Version, null, null, null, null), ct).ConfigureAwait(false);
            return change;
        }, cancellationToken);
    }

    public Task<LegalEntity> ApproveChangeAsync(Guid companyId, ReviewIamChange command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var reason = ValidateText(command.Reason, "reason", 500);
        return transactions.ExecuteAsync(async ct =>
        {
            RequireTenantScope();
            await permissions.RequireAsync(FoundationPermissions.LegalEntityConfigure, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay)
            {
                ReplayError(replay);
                return await store.GetLegalEntityAsync(companyId, ct).ConfigureAwait(false) ?? throw Missing("legal entity");
            }
            var change = await store.GetChangeAsync(command.Id, ct).ConfigureAwait(false) ?? throw Missing("legal entity change");
            if (change.CompanyId != companyId || change.Status != "pending_approval") throw Conflict();
            IamIntegrity.Verify(change.Checksum, FoundationIntegrity.LegalEntityChangeHash(Tenant, change));
            IamIntegrity.Verify(change.Checksum, command.Checksum);
            if (change.ProposedBy == Actor)
                throw new ErpException(new ErpError("fnd.approval.independent_required", ErrorKind.Forbidden, "Người duyệt phải độc lập với người đề xuất."));
            var current = await store.GetLegalEntityAsync(companyId, ct).ConfigureAwait(false) ?? throw Missing("legal entity");
            if (current.Version != command.Version || current.Version != change.BaseVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (current.HasPostedJournals && (change.FunctionalCurrency != current.FunctionalCurrency || change.AccountingRegime != current.AccountingRegime))
                throw new ErpException(new ErpError("fnd.company.locked_after_posting", ErrorKind.Conflict, "Đã có bút toán ghi sổ; không thể đổi tiền tệ hoặc chế độ kế toán."));
            await store.ApplyChangeAsync(current, change, ct).ConfigureAwait(false);
            var updated = await store.GetLegalEntityAsync(companyId, ct).ConfigureAwait(false) ?? throw Missing("legal entity");
            await audit.WriteAsync(new AuditEntry("fnd.legal_entity.changed", "fnd.legal_entity", updated.Id, "FND-02", reason, Before: JsonSerializer.SerializeToElement(current), After: JsonSerializer.SerializeToElement(updated)), ct).ConfigureAwait(false);
            await outbox.AppendAsync(new IntegrationEvent("fnd.legal_entity_changed", 1, updated.Id, "fnd.legal_entity", updated.Id, updated.Version, JsonSerializer.SerializeToElement(new { companyId = updated.Id, updated.Version })), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "fnd.legal_entity", updated.Id, updated.Version, null, null, null, null), ct).ConfigureAwait(false);
            return updated;
        }, cancellationToken);
    }

    private static string ValidateRegime(string? value) { var v = value?.Trim().ToUpperInvariant() ?? ""; if (v is not ("TT99" or "TT133" or "TT58")) throw Invalid("accountingRegime", "Chế độ kế toán phải là TT99, TT133 hoặc TT58."); return v; }
    private static string? NormalizeOptional(string? value, int max) { if (string.IsNullOrWhiteSpace(value)) return null; var t = value.Trim(); if (t.Length > max) throw Invalid("taxRegistration", $"Tối đa {max} ký tự."); return t; }
    private Guid Tenant => scopes.Current.RequiredTenant.Value;
    private Guid Actor => scopes.Current.RequiredUser.Value;
    private void RequireTenantScope()
    {
        if (scopes.Current.Kind != ScopeKind.Tenant || scopes.Current.Company is not null)
            throw new ErpException(PlatformErrors.Forbidden("fnd.tenant_scope"));
        _ = Actor; _ = Tenant;
    }
    private Task<T> ReadAsync<T>(PermissionKey perm, Func<CancellationToken, Task<T>> work, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireTenantScope(); await permissions.RequireAsync(perm, c).ConfigureAwait(false); return await work(c).ConfigureAwait(false); }, ct);
    private static void ReplayError(IdempotencyResult replay) { if (replay.ErrorCode is not null) throw new ErpException(new ErpError(replay.ErrorCode, ErrorKind.BusinessRule, replay.ErrorMessage ?? "Request trước bị từ chối.")); }
    private static void ValidateLimit(int limit) { if (limit is < 1 or > 100) throw Invalid("limit", "limit từ 1..100."); }
    private static string ValidateCode(string? value, string field) { var v = value?.Trim().ToUpperInvariant() ?? ""; if (v.Length is < 2 or > 50 || !v.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')) throw Invalid(field, "Mã gồm chữ/số ASCII, -/_, 2..50 ký tự."); return v; }
    private static string ValidateText(string? value, string field, int max) { if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > max) throw Invalid(field, $"Bắt buộc, tối đa {max} ký tự."); return value.Trim(); }
    private static ErpException Invalid(string field, string message) => new(PlatformErrors.InvalidField(field, "fnd.input.invalid", message));
    private static ErpException Missing(string type) => new(PlatformErrors.NotFound(type));
    private static ErpException Conflict() => new(new ErpError("fnd.entity.conflict", ErrorKind.Conflict, "Pháp nhân hoặc yêu cầu đã thay đổi; tải lại."));
}
