using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Operations;

[Capability("INT-01")]
[Capability("INT-04")]
public sealed class DataImportAndOutboxService(ITransactionRunner tx, IOperationsStore store, IPermissionService perms,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idem)
{
    public Task<IReadOnlyList<ImportJobDto>> ListImportsAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { _ = scopes.Current.RequiredTenant; await perms.RequireAsync(OperationsPermissions.ImportView, c).ConfigureAwait(false); return await store.ListImportJobsAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<IReadOnlyList<OutboxSummaryDto>> ListOutboxAsync(int limit, CancellationToken ct)
        => tx.ReadAsync(async c => { _ = scopes.Current.RequiredTenant; await perms.RequireAsync(OperationsPermissions.OutboxView, c).ConfigureAwait(false); return await store.ListOutboxAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    /// <summary>INT-01: dry-run import kiểm lỗi từng dòng và lưu SHA-256 file nguồn; không ghi dữ liệu nghiệp vụ.</summary>
    public Task<ImportJobDto> DryRunAsync(string entityType, string templateCode, string filename, string sha256, long totalRows, long errorRows, string errorsJson, CancellationToken ct0)
    {
        if (totalRows < 0 || errorRows < 0 || errorRows > totalRows) throw Bad("errorRows", "Invalid row counts.");
        var et = Txt(entityType, "entityType", 64); var tc = Txt(templateCode, "templateCode", 64);
        var fn = Txt(filename, "sourceFilename", 200); var hash = Txt(sha256, "sourceSha256", 128);
        return tx.ExecuteAsync(async ct =>
        {
            _ = scopes.Current.RequiredTenant;
            await perms.RequireAsync(OperationsPermissions.ImportDryRun, ct).ConfigureAwait(false);
            var dto = new ImportJobDto(ids.NewId(), et, tc, fn, hash, "dry_run", totalRows, errorRows, string.IsNullOrWhiteSpace(errorsJson) ? "[]" : errorsJson, errorRows == 0 ? "dry_run_ok" : "dry_run_failed", scopes.Current.RequiredUser.Value, null, 1);
            await store.InsertImportJobAsync(dto, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("int.import.dry_run", "int.import_job", dto.Id, "INT-01", $"{et} rows={totalRows} err={errorRows}"), ct).ConfigureAwait(false);
            await idem.CompleteAsync(new(201, "int.import_job", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, ct0);
    }

    public Task<ImportJobDto> CommitAsync(Guid id, long ver, CancellationToken ct0) => tx.ExecuteAsync(async ct =>
    {
        _ = scopes.Current.RequiredTenant;
        await perms.RequireAsync(OperationsPermissions.ImportCommit, ct).ConfigureAwait(false);
        var cur = await store.GetImportJobAsync(id, ct).ConfigureAwait(false) ?? throw new ErpException(PlatformErrors.NotFound("import job"));
        if (cur.Version != ver) throw new ErpException(PlatformErrors.VersionMismatch());
        if (cur.ErrorRows > 0 || cur.Status != "dry_run_ok")
            throw new ErpException(new ErpError("int.import.has_errors", ErrorKind.Conflict, "Cannot commit import job with validation errors (INT-01)."));
        var next = cur with { Mode = "commit", Status = "committed", CommittedBy = scopes.Current.RequiredUser.Value };
        await store.UpdateImportJobAsync(next, ct).ConfigureAwait(false);
        var saved = await store.GetImportJobAsync(id, ct).ConfigureAwait(false) ?? next with { Version = cur.Version + 1 };
        await audit.WriteAsync(new AuditEntry("int.import.committed", "int.import_job", id, "INT-01", cur.EntityType), ct).ConfigureAwait(false);
        await idem.CompleteAsync(new(200, "int.import_job", id, saved.Version, null, null, null, null), ct).ConfigureAwait(false);
        return saved;
    }, ct0);

    private static string Txt(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Bad(f, $"1..{max}.") : v.Trim();
    private static ErpException Bad(string f, string m) => new(PlatformErrors.InvalidField(f, "int.input.invalid", m));
}
