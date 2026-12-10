using System.Security.Cryptography;
using System.Text;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Operations;

[Capability("GRC-09")]
public sealed partial class PrivacyGovernanceService(ITransactionRunner tx, IOperationsStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<PrivacyConsentDto>> ListConsentsAsync(int limit, CancellationToken ct)
        => ReadAsync(OperationsPermissions.PrivacyConsentView, c => store.ListConsentsAsync(Math.Clamp(limit, 1, 100), c), ct);
    public Task<IReadOnlyList<PrivacyDsrDto>> ListDsrsAsync(int limit, CancellationToken ct)
        => ReadAsync(OperationsPermissions.PrivacyDsrView, c => store.ListDsrsAsync(Math.Clamp(limit, 1, 100), c), ct);
    public Task<IReadOnlyList<PrivacyBreachDto>> ListBreachesAsync(int limit, CancellationToken ct)
        => ReadAsync(OperationsPermissions.PrivacyConsentView, c => store.ListBreachesAsync(Math.Clamp(limit, 1, 100), c), ct);
    public Task<IReadOnlyList<PrivacyDpaDto>> ListDpasAsync(int limit, CancellationToken ct)
        => ReadAsync(OperationsPermissions.PrivacyDpaView, c => store.ListDpasAsync(Math.Clamp(limit, 1, 100), c), ct);

    public Task<PrivacyConsentDto> RecordConsentAsync(string subj, string purpose, string ver, bool granted, CancellationToken ct0)
    {
        var sr = Txt(subj, "subjectRef", 128); var pu = Txt(purpose, "purposeCode", 64); var pv = Txt(ver, "consentVersion", 32);
        var now = clock.UtcNow;
        var proof = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{sr}|{pu}|{pv}|{granted}|{now:O}")));
        return tx.ExecuteAsync(async ct =>
        {
            _ = scopes.Current.RequiredTenant;
            await perms.RequireAsync(OperationsPermissions.PrivacyConsentConfigure, ct).ConfigureAwait(false);
            var dto = new PrivacyConsentDto(ids.NewId(), sr, pu, pv, granted, proof, now, granted ? null : now, 1);
            await store.InsertConsentAsync(dto, scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("grc.privacy.consent", "grc.privacy_consent", dto.Id, "GRC-09", pu), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "grc.privacy_consent", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    private Task<T> ReadAsync<T>(PermissionKey p, Func<CancellationToken, Task<T>> w, CancellationToken ct) => tx.ReadAsync(async c => { _ = scopes.Current.RequiredTenant; await perms.RequireAsync(p, c).ConfigureAwait(false); return await w(c).ConfigureAwait(false); }, ct);
    private static string Txt(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Bad(f, $"1..{max}.") : v.Trim();
    private static ErpException Bad(string f, string m) => new(PlatformErrors.InvalidField(f, "grc.input.invalid", m));
}
