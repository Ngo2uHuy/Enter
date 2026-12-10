using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Document.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Identity;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Document.Application;

[Capability("DOC-06")]
public sealed class DocumentSigningAdministration(ITransactionRunner transactions, IDocumentStore store, IPermissionService permissions,
    IStepUpVerifier stepUp, IExecutionScopeAccessor scopes, IClock clock, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<SigningCertificateDto>> ListCertificatesAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(DocumentPermissions.SignCertificateView, c).ConfigureAwait(false); return await store.ListCertificatesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<SigningCertificateDto> RegisterCertificateAsync(RegisterCertificateCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var provider = Text(cmd.ProviderCode, "providerCode", 64).ToUpperInvariant();
        var serial = Text(cmd.CertificateSerial, "certificateSerial", 128);
        var subject = Text(cmd.SubjectName, "subjectName", 255);
        var issuer = Text(cmd.IssuerName, "issuerName", 255);
        var keyRef = Text(cmd.VaultKeyRef, "vaultKeyRef", 300);
        if (keyRef.Contains("BEGIN PRIVATE", StringComparison.OrdinalIgnoreCase) || !(keyRef.StartsWith("vault://", StringComparison.Ordinal) || keyRef.StartsWith("hsm://", StringComparison.Ordinal) || keyRef.StartsWith("kms://", StringComparison.Ordinal)))
            throw new ErpException(PlatformErrors.InvalidField("vaultKeyRef", "doc.sign.plaintext_key_forbidden", "Only vault://, hsm://, or kms:// reference allowed."));
        if (cmd.SignerUserId == Guid.Empty || cmd.ValidTo <= cmd.ValidFrom) throw Invalid("validTo", "Invalid signer or validity window.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.SignCertificateConfigure, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var dto = new SigningCertificateDto(ids.NewId(), provider, serial, subject, issuer, keyRef, cmd.SignerUserId, cmd.ValidFrom, cmd.ValidTo, "pending_approval", actor, null, 1);
            await store.InsertCertificateAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("doc.cert.registered", "doc.cert", dto.Id, "DOC-06", "Register certificate reference", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "doc.cert", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<SigningCertificateDto> ApproveCertificateAsync(Guid certId, long expectedVersion, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.SignCertificateConfigure, ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetCertificateAsync(certId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("certificate"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "pending_approval") throw new ErpException(new ErpError("doc.cert.invalid_state", ErrorKind.Conflict, "Not pending."));
            if (cur.ConfiguredBy == actor) throw new ErpException(new ErpError("iam.sod.same_actor", ErrorKind.Forbidden, "Independent approver required."));
            await store.ActivateCertificateAsync(cur, actor, ct).ConfigureAwait(false);
            var saved = await store.GetCertificateAsync(certId, ct).ConfigureAwait(false) ?? cur with { Status = "active", ApprovedBy = actor, Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("doc.cert.approved", "doc.cert", saved.Id, "DOC-06", "Approve certificate", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "doc.cert", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<IReadOnlyList<SignatureRequestDto>> ListSignatureRequestsAsync(string? entityType, Guid? entityId, int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(DocumentPermissions.SignRequest, c).ConfigureAwait(false); return await store.ListSignatureRequestsAsync(entityType, entityId, Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<SignatureRequestDto> RequestSignatureAsync(CreateSignatureRequestCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var et = Text(cmd.EntityType, "entityType", 64);
        var sha = Text(cmd.DocumentSha256, "documentSha256", 128);
        if (cmd.EntityId == Guid.Empty || cmd.CertificateId == Guid.Empty) throw Invalid("certificateId", "Required.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.SignRequest, ct).ConfigureAwait(false);
            var cert = await store.GetCertificateAsync(cmd.CertificateId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("certificate"));
            var now = clock.UtcNow;
            if (cert.Status != "active" || now < cert.ValidFrom || now > cert.ValidTo)
                throw new ErpException(new ErpError("doc.cert.not_valid", ErrorKind.Conflict, "Certificate not active or expired."));
            var actor = scopes.Current.RequiredUser.Value;
            var dto = new SignatureRequestDto(ids.NewId(), et, cmd.EntityId, sha, cert.Id, cert.ProviderCode, null, "pending", actor, null, null, null, null, 1);
            await store.InsertSignatureRequestAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("doc.sign.requested", "doc.sign", dto.Id, "DOC-06", "Request sign", After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "doc.sign", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    public Task<SignatureRequestDto> ExecuteSignatureAsync(Guid requestId, long expectedVersion, Guid sessionId, CancellationToken cancellationToken)
        => transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.SignExecute, ct).ConfigureAwait(false);
            await stepUp.RequireStepUpAsync(sessionId, "doc.sign.execute", ct).ConfigureAwait(false);
            var actor = scopes.Current.RequiredUser.Value;
            var cur = await store.GetSignatureRequestAsync(requestId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("signature request"));
            if (cur.Version != expectedVersion) throw new ErpException(PlatformErrors.VersionMismatch());
            if (cur.Status != "pending") throw new ErpException(new ErpError("doc.sign.invalid_state", ErrorKind.Conflict, "Not pending."));
            var cert = await store.GetCertificateAsync(cur.CertificateId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("certificate"));
            if (cert.SignerUserId != actor) throw new ErpException(new ErpError("doc.sign.signer_mismatch", ErrorKind.Forbidden, "Unauthorized signer."));
            var now = clock.UtcNow;
            var evidence = DocumentGuards.Sha256Hex($"{cur.Id:D}|{cur.DocumentSha256}|{cert.CertificateSerial}|{actor:D}|{now:O}");
            var next = cur with { Status = "signed", SignedBy = actor, SignedAt = now, EvidenceHash = evidence, ProviderRequestId = cur.ProviderRequestId ?? $"sig-{cur.Id:N}" };
            await store.UpdateSignatureRequestAsync(next, ct).ConfigureAwait(false);
            var saved = await store.GetSignatureRequestAsync(requestId, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
            await audit.WriteAsync(new AuditEntry("doc.sign.executed", "doc.sign", saved.Id, "DOC-06", "Signed", Before: JsonSerializer.SerializeToElement(cur), After: JsonSerializer.SerializeToElement(saved)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(200, "doc.sign", saved.Id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
            return saved;
        }, cancellationToken);

    public Task<SignatureRequestDto> ApplyProviderCallbackAsync(SignatureCallbackCommand cmd, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        var dedup = Text(cmd.CallbackDedupKey, "callbackDedupKey", 128);
        if (cmd.Status is not ("signed" or "failed" or "unknown")) throw Invalid("status", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(DocumentPermissions.SignExecute, ct).ConfigureAwait(false);
            if (await store.FindSignatureByCallbackKeyAsync(dedup, ct).ConfigureAwait(false) is { } dup) return dup;
            var cur = await store.GetSignatureRequestAsync(cmd.RequestId, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("signature request"));
            if (cur.Status == "signed") return cur;
            var next = cur with { Status = cmd.Status, ProviderRequestId = cmd.ProviderRequestId ?? cur.ProviderRequestId, EvidenceHash = cmd.EvidenceHash ?? cur.EvidenceHash, CallbackDedupKey = dedup, SignedAt = cmd.Status == "signed" ? clock.UtcNow : cur.SignedAt };
            await store.UpdateSignatureRequestAsync(next, ct).ConfigureAwait(false);
            return await store.GetSignatureRequestAsync(cur.Id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("doc.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "doc.input.invalid", m));
}
