using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Platform.Idempotency;
using Erp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Erp.Infrastructure.Idempotency;

/// <summary>
/// ARCH-TXN-06 trên platform.idempotency_record. Claim: transaction ngắn riêng với lock_timeout/statement_timeout ngắn,
/// INSERT … ON CONFLICT DO NOTHING; bản ghi có sẵn kiểm hash ở mọi trạng thái; reclaim bằng FOR UPDATE NOWAIT + CAS token.
/// </summary>
public sealed class IdempotencyService(ErpDbContext db, IExecutionScopeAccessor scopeAccessor, ErpInfrastructureOptions options) : IIdempotencyService
{
    private static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(2);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private const string Key = "tenant_id = @tenant AND scope_key = @scope AND principal = @principal AND operation = @operation AND idem_key = @key";

    public async Task<ClaimOutcome> ClaimAsync(IdempotencyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await db.ExecuteAsync("SELECT set_config('lock_timeout', '250ms', true), set_config('statement_timeout', '2s', true)", cancellationToken).ConfigureAwait(false);

            var token = Guid.NewGuid();
            var inserted = await db.QuerySingleOrDefaultAsync(
                "INSERT INTO platform.idempotency_record (tenant_id, scope_key, principal, operation, idem_key, request_hash, status, owner_token, lease_until, expires_at) "
                + "VALUES (@tenant, @scope, @principal, @operation, @key, @hash, 'in_progress', @token, clock_timestamp() + @lease, now() + @retention) "
                + "ON CONFLICT DO NOTHING RETURNING owner_token",
                r => r.GetGuid(0),
                cancellationToken,
                Params(request, new SqlParam("token", token), new SqlParam("lease", options.IdempotencyLease), new SqlParam("retention", options.IdempotencyRetention))).ConfigureAwait(false);
            if (inserted != Guid.Empty)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new ClaimOutcome(ClaimStatus.Claimed, token, null, null);
            }

            var existing = await ReadAsync(request, forUpdate: false, cancellationToken).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.IdempotencyInProgress(RetryAfter));
            EnsureHash(existing, request);
            if (existing.Status != "in_progress")
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new ClaimOutcome(ClaimStatus.Replay, null, existing.Result, existing.Status);
            }

            if (existing.LeaseActive)
            {
                throw new ErpException(PlatformErrors.IdempotencyInProgress(RetryAfter));
            }

            // Lease hết hạn: không giành dòng đang bị transaction nghiệp vụ giữ (NOWAIT → 55P03 → 409).
            var locked = await ReadAsync(request, forUpdate: true, cancellationToken).ConfigureAwait(false)
                ?? throw new ErpException(PlatformErrors.IdempotencyInProgress(RetryAfter));
            EnsureHash(locked, request);
            if (locked.Status != "in_progress")
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new ClaimOutcome(ClaimStatus.Replay, null, locked.Result, locked.Status);
            }

            if (locked.LeaseActive)
            {
                throw new ErpException(PlatformErrors.IdempotencyInProgress(RetryAfter));
            }

            var updated = await db.ExecuteAsync(
                "UPDATE platform.idempotency_record SET owner_token = @token, lease_until = clock_timestamp() + @lease WHERE " + Key
                + " AND owner_token = @previous AND status = 'in_progress'",
                cancellationToken,
                Params(request, new SqlParam("token", token), new SqlParam("lease", options.IdempotencyLease), new SqlParam("previous", locked.OwnerToken))).ConfigureAwait(false);
            if (updated != 1)
            {
                throw new ErpException(PlatformErrors.IdempotencyInProgress(RetryAfter));
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return new ClaimOutcome(ClaimStatus.Claimed, token, null, null);
        }
        catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.LockNotAvailable or PostgresErrorCodes.QueryCanceled)
        {
            throw new ErpException(PlatformErrors.IdempotencyInProgress(RetryAfter), ex);
        }
    }

    public async Task LockOwnedAsync(IdempotencyRequest request, Guid ownerToken, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var row = await ReadAsync(request, forUpdate: true, cancellationToken, noWait: false).ConfigureAwait(false);
        if (row is null || row.Status != "in_progress" || row.OwnerToken != ownerToken || !row.LeaseActive)
        {
            throw new ErpException(PlatformErrors.IdempotencyClaimLost());
        }

        EnsureHash(row, request);
    }

    public async Task CompleteAsync(IdempotencyRequest request, Guid ownerToken, IdempotencyResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var updated = await db.ExecuteAsync(
            "UPDATE platform.idempotency_record SET status = 'completed', result = @result, completed_at = now() WHERE " + Key
            + " AND owner_token = @token AND status = 'in_progress'",
            cancellationToken,
            Params(request, SqlParam.Json("result", JsonSerializer.Serialize(result, Json)), new SqlParam("token", ownerToken))).ConfigureAwait(false);
        if (updated != 1)
        {
            throw new ErpException(PlatformErrors.IdempotencyClaimLost());
        }
    }

    public async Task FailAsync(IdempotencyRequest request, Guid ownerToken, ErpError error, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(error);
        // Chỉ lưu code/kind/message an toàn; không echo payload hay field value.
        var result = new IdempotencyResult(0, null, null, null, null, error.Code, error.Kind.ToString(), error.Message);
        await RunShortAsync(
            "UPDATE platform.idempotency_record SET status = 'failed', result = @result, completed_at = now() WHERE " + Key
            + " AND owner_token = @token AND status = 'in_progress'",
            Params(request, SqlParam.Json("result", JsonSerializer.Serialize(result, Json)), new SqlParam("token", ownerToken)),
            cancellationToken).ConfigureAwait(false);
    }

    public Task ReleaseAsync(IdempotencyRequest request, Guid ownerToken, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return RunShortAsync(
            "DELETE FROM platform.idempotency_record WHERE " + Key + " AND owner_token = @token AND status = 'in_progress'",
            Params(request, new SqlParam("token", ownerToken)),
            cancellationToken);
    }

    private async Task RunShortAsync([Erp.BuildingBlocks.Analysis.ConstantSql] string sql, SqlParam[] parameters, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await db.ExecuteAsync(sql, cancellationToken, parameters).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<Row?> ReadAsync(IdempotencyRequest request, bool forUpdate, CancellationToken cancellationToken, bool noWait = true)
    {
        const string select = "SELECT request_hash, status, owner_token, lease_until > clock_timestamp(), result FROM platform.idempotency_record WHERE " + Key;
        return await db.QuerySingleOrDefaultAsync(
            !forUpdate ? select : noWait ? select + " FOR UPDATE NOWAIT" : select + " FOR UPDATE",
            r => new Row(
                r.GetString(0),
                r.GetString(1),
                r.GetGuid(2),
                r.GetBoolean(3),
                r.IsDBNull(4) ? null : JsonSerializer.Deserialize<IdempotencyResult>(r.GetString(4), Json)),
            cancellationToken,
            Params(request)).ConfigureAwait(false);
    }

    private SqlParam[] Params(IdempotencyRequest request, params SqlParam[] extra)
    {
        var scope = scopeAccessor.Current;
        var scopeKey = scope.Company is { } company ? $"company:{company}" : "tenant";
        return
        [
            new SqlParam("tenant", scope.RequiredTenant.Value),
            new SqlParam("scope", scopeKey),
            new SqlParam("principal", scope.PrincipalKey),
            new SqlParam("operation", request.Operation),
            new SqlParam("key", request.Key),
            new SqlParam("hash", request.RequestHash),
            .. extra,
        ];
    }

    private static void EnsureHash(Row row, IdempotencyRequest request)
    {
        if (!string.Equals(row.RequestHash, request.RequestHash, StringComparison.Ordinal))
        {
            throw new ErpException(PlatformErrors.IdempotencyHashMismatch());
        }
    }

    private sealed record Row(string RequestHash, string Status, Guid OwnerToken, bool LeaseActive, IdempotencyResult? Result);
}
