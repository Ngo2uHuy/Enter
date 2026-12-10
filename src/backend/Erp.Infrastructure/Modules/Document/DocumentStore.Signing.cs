using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.Core.Modules.Document.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Document;

public sealed partial class DocumentStore
{
    private const string CertSel = "SELECT id, provider_code, certificate_serial, subject_name, issuer_name, vault_key_ref, signer_user_id, valid_from, valid_to, status, configured_by, approved_by, row_version FROM document.signing_certificate WHERE tenant_id = @tenant AND company_id = @company ";
    private const string SigSel = "SELECT id, entity_type, entity_id, document_sha256, certificate_id, provider_code, provider_request_id, status, requested_by, signed_by, signed_at, evidence_hash, callback_dedup_key, row_version FROM document.signature_request WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<SigningCertificateDto>> ListCertificatesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync(CertSel + "ORDER BY created_at DESC LIMIT @lim", ReadCert, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<SigningCertificateDto?> GetCertificateAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(CertSel + "AND id = @id", ReadCert, ct, C(new SqlParam("id", id)));

    public Task InsertCertificateAsync(SigningCertificateDto c, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO document.signing_certificate (tenant_id, company_id, id, provider_code, certificate_serial, subject_name, issuer_name, vault_key_ref, signer_user_id, valid_from, valid_to, status, configured_by) VALUES (@tenant, @company, @id, @pc, @ser, @sub, @iss, @ref, @sig, @vf, @vt, 'pending_approval', @by)",
            ct, C(new SqlParam("id", c.Id), new SqlParam("pc", c.ProviderCode), new SqlParam("ser", c.CertificateSerial), new SqlParam("sub", c.SubjectName), new SqlParam("iss", c.IssuerName), new SqlParam("ref", c.VaultKeyRef), new SqlParam("sig", c.SignerUserId), new SqlParam("vf", c.ValidFrom), new SqlParam("vt", c.ValidTo), new SqlParam("by", c.ConfiguredBy)));

    public async Task ActivateCertificateAsync(SigningCertificateDto c, Guid approvedBy, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE document.signing_certificate SET status = 'active', approved_by = @by, approved_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver AND status = 'pending_approval'", ct, C(new SqlParam("id", c.Id), new SqlParam("ver", c.Version), new SqlParam("by", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<SignatureRequestDto>> ListSignatureRequestsAsync(string? entityType, Guid? entityId, int limit, CancellationToken ct)
        => await db.QueryAsync(SigSel + "AND (@et::text IS NULL OR entity_type = @et) AND (@eid::uuid IS NULL OR entity_id = @eid) ORDER BY created_at DESC LIMIT @lim",
            ReadSig, ct, C(SqlParam.Text("et", entityType), SqlParam.Uuid("eid", entityId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<SignatureRequestDto?> GetSignatureRequestAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(SigSel + "AND id = @id", ReadSig, ct, C(new SqlParam("id", id)));

    public Task<SignatureRequestDto?> FindSignatureByCallbackKeyAsync(string callbackDedupKey, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(SigSel + "AND callback_dedup_key = @ck", ReadSig, ct, C(new SqlParam("ck", callbackDedupKey)));

    public Task InsertSignatureRequestAsync(SignatureRequestDto s, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO document.signature_request (tenant_id, company_id, id, entity_type, entity_id, document_sha256, certificate_id, provider_code, status, requested_by) VALUES (@tenant, @company, @id, @et, @eid, @sha, @cid, @pc, 'pending', @by)",
            ct, C(new SqlParam("id", s.Id), new SqlParam("et", s.EntityType), new SqlParam("eid", s.EntityId), new SqlParam("sha", s.DocumentSha256), new SqlParam("cid", s.CertificateId), new SqlParam("pc", s.ProviderCode), new SqlParam("by", s.RequestedBy)));

    public async Task UpdateSignatureRequestAsync(SignatureRequestDto s, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE document.signature_request SET status = @st, provider_request_id = @pr, signed_by = @sb, signed_at = @sa, evidence_hash = @eh, callback_dedup_key = @ck, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver",
            ct, C(new SqlParam("id", s.Id), new SqlParam("ver", s.Version), new SqlParam("st", s.Status), SqlParam.Text("pr", s.ProviderRequestId), SqlParam.Uuid("sb", s.SignedBy), new SqlParam("sa", s.SignedAt, NpgsqlDbType.TimestampTz), SqlParam.Text("eh", s.EvidenceHash), SqlParam.Text("ck", s.CallbackDedupKey))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static SigningCertificateDto ReadCert(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetGuid(6), r.GetFieldValue<DateTimeOffset>(7), r.GetFieldValue<DateTimeOffset>(8), r.GetString(9), r.GetGuid(10), r.GetNullableGuid(11), r.GetInt64(12));
    private static SignatureRequestDto ReadSig(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), r.GetGuid(4), r.GetString(5), r.IsDBNull(6) ? null : r.GetString(6), r.GetString(7), r.GetGuid(8), r.GetNullableGuid(9), r.IsDBNull(10) ? null : r.GetFieldValue<DateTimeOffset>(10), r.IsDBNull(11) ? null : r.GetString(11), r.IsDBNull(12) ? null : r.GetString(12), r.GetInt64(13));
}
