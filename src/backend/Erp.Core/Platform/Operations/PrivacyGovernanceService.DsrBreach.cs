using Erp.BuildingBlocks.Errors;
using Erp.Core.Platform.Audit;

namespace Erp.Core.Platform.Operations;

public sealed partial class PrivacyGovernanceService
{
    public Task<PrivacyDsrDto> CreateDsrAsync(string reqNo, string subj, string kind, int slaHours, CancellationToken ct0)
    {
        if (kind is not ("access" or "rectify" or "erase" or "export") || slaHours is < 1 or > 720) throw Bad("requestKind", "Invalid.");
        return tx.ExecuteAsync(async ct =>
        {
            _ = scopes.Current.RequiredTenant;
            await perms.RequireAsync(OperationsPermissions.PrivacyDsrCreate, ct).ConfigureAwait(false);
            var dto = new PrivacyDsrDto(ids.NewId(), Txt(reqNo, "requestNo", 64).ToUpperInvariant(), Txt(subj, "subjectRef", 128), kind, true, clock.UtcNow.AddHours(slaHours), "open", null, scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertDsrAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("grc.privacy.dsr_created", "grc.privacy_dsr", dto.Id, "GRC-09", dto.RequestNo), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "grc.privacy_dsr", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<PrivacyDsrDto> ApproveDsrAsync(Guid id, long ver, string note, CancellationToken ct0)
    {
        var n = Txt(note, "resolutionNote", 300);
        return tx.ExecuteAsync(async ct =>
        {
            _ = scopes.Current.RequiredTenant;
            await perms.RequireAsync(OperationsPermissions.PrivacyDsrApprove, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetDsrAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("DSR"));
            if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.CreatedBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required (GRC-09)."));
            var next = cur with { Status = "approved", ResolutionNote = n, ApprovedBy = actor };
            await store.UpdateDsrAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetDsrAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("grc.privacy.dsr_approved", "grc.privacy_dsr", id, "GRC-09", n), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(200, "grc.privacy_dsr", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, ct0);
    }

    public Task<PrivacyBreachDto> RecordBreachAsync(string incNo, string sev, string sum, CancellationToken ct0)
    {
        if (sev is not ("low" or "medium" or "high" or "critical")) throw Bad("severity", "Invalid.");
        var now = clock.UtcNow;
        return tx.ExecuteAsync(async ct =>
        {
            _ = scopes.Current.RequiredTenant;
            await perms.RequireAsync(OperationsPermissions.PrivacyBreachRecord, ct).ConfigureAwait(false);
            var dto = new PrivacyBreachDto(ids.NewId(), Txt(incNo, "incidentNo", 64).ToUpperInvariant(), sev, Txt(sum, "affectedSummary", 500), now, now.AddHours(72), "recorded", scopes.Current.RequiredUser.Value, null, null, 1);
            await store.InsertBreachAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("grc.privacy.breach_recorded", "grc.privacy_breach", dto.Id, "GRC-09", sev), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "grc.privacy_breach", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }
}
