using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Jobs;
using Erp.Core.Platform.Outbox;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Platform.Configuration;

[Capability("CFG-01")]
[Capability("CFG-02")]
[Capability("CFG-03")]
[Capability("CFG-07")]
[Capability("CFG-08")]
public sealed class ConfigChangeHandler(
    ITransactionRunner transactions, IConfigChangeStore store, ConfigCatalog catalog, IPermissionService permissions,
    IExecutionScopeAccessor scopes, IIdGenerator ids, IClock clock, IAuditWriter audit, IOutboxWriter outbox,
    IJobScheduler jobs, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<ConfigRegistryEntry>> RegistryAsync(CancellationToken cancellationToken)
        => transactions.ReadAsync<IReadOnlyList<ConfigRegistryEntry>>(async ct =>
        {
            await permissions.RequireAsync(ConfigPermissions.RegistryView, ct).ConfigureAwait(false);
            return catalog.All.Select(definition => new ConfigRegistryEntry(definition.Key, definition.Description,
                definition.SchemaVersion, definition.ValueType, definition.DefaultValue,
                definition.AllowedScopes.Order().Select(scope => scope == ConfigScopeType.Company ? "company" : "tenant").ToList(),
                definition.Sensitive, definition.Owner, definition.MergePolicy, definition.OverridePolicy,
                definition.EffectivePolicy, definition.MigrationPolicy)).ToList();
        }, cancellationToken);

    public Task<IReadOnlyList<ConfigEntry>> ListAsync(CancellationToken cancellationToken)
        => transactions.ReadAsync<IReadOnlyList<ConfigEntry>>(async ct =>
        {
            await permissions.RequireAsync(ConfigPermissions.ResolvedView, ct).ConfigureAwait(false);
            var target = Target();
            var result = new List<ConfigEntry>();
            foreach (var definition in catalog.All.Where(definition => definition.AllowedScopes.Contains(target.ScopeType)))
            {
                var resolved = await store.ResolveAsync(definition, ct).ConfigureAwait(false);
                var latest = await store.GetLatestRevisionAsync(definition.Key, target, ct).ConfigureAwait(false);
                result.Add(new ConfigEntry(definition.Key, definition.Description, definition.Sensitive, resolved, latest));
            }

            return result;
        }, cancellationToken);

    public Task<IReadOnlyList<ConfigChange>> HistoryAsync(string key, long? beforeRevision, int limit, CancellationToken cancellationToken)
    {
        if (limit is < 1 or > 100 || beforeRevision is <= 0)
            throw new ErpException(PlatformErrors.InvalidField("cursor", "configuration.page_invalid", "limit từ 1..100; cursor là revision dương."));
        return transactions.ReadAsync(async ct =>
        {
            await permissions.RequireAsync(ConfigPermissions.History, ct).ConfigureAwait(false);
            await permissions.RequireAsync(ConfigPermissions.ValueView, ct).ConfigureAwait(false);
            Definition(key);
            return await store.ListAsync(key, Target(), beforeRevision, limit, ct).ConfigureAwait(false);
        }, cancellationToken);
    }

    public Task<ConfigChange> GetAsync(string key, Guid id, CancellationToken cancellationToken)
        => transactions.ReadAsync(async ct =>
        {
            await permissions.RequireAsync(ConfigPermissions.History, ct).ConfigureAwait(false);
            await permissions.RequireAsync(ConfigPermissions.ValueView, ct).ConfigureAwait(false);
            return await RequiredAsync(key, id, false, ct).ConfigureAwait(false);
        }, cancellationToken);

    public Task<ConfigChange> ProposeAsync(ProposeConfig command, CancellationToken cancellationToken)
        => ProposeCoreAsync(command, null, cancellationToken);

    public Task<ConfigChange> RollbackAsync(string key, Guid sourceId, long baseRevision, DateTimeOffset? effectiveFrom, string reason, CancellationToken cancellationToken)
        => ProposeCoreAsync(new ProposeConfig(key, default, baseRevision, effectiveFrom, reason), sourceId, cancellationToken);

    private Task<ConfigChange> ProposeCoreAsync(ProposeConfig command, Guid? rollbackId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateReason(command.Reason);
        if (command.BaseRevision < 0 || command.BaseRevision == long.MaxValue)
            throw new ErpException(PlatformErrors.InvalidField("baseRevision", "configuration.base_invalid", "baseRevision không hợp lệ."));

        return transactions.ExecuteAsync(async ct =>
        {
            var definition = Definition(command.Key);
            await permissions.RequireAsync(ConfigPermissions.ValueEdit, ct).ConfigureAwait(false);
            await permissions.RequireAsync(ConfigPermissions.ValueView, ct).ConfigureAwait(false);
            if (definition.Sensitive) await permissions.RequireAsync(ConfigPermissions.Submit, ct).ConfigureAwait(false);
            if (rollbackId is not null) await permissions.RequireAsync(ConfigPermissions.Rollback, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay) return await ReplayAsync(command.Key, replay, ct).ConfigureAwait(false);

            var target = Target();
            var head = await store.LockHeadAsync(command.Key, target, ct).ConfigureAwait(false);
            if (head.LastRevision != command.BaseRevision)
                throw new ErpException(new ErpError("configuration.revision_conflict", ErrorKind.Conflict, "Cấu hình đã đổi; tải lại revision trước khi lưu."));
            var previous = await store.ListAsync(command.Key, target, null, 1, ct).ConfigureAwait(false);
            if (previous.FirstOrDefault()?.Status is "pending_approval" or "approved" or "scheduled")
                await permissions.RequireAsync(ConfigPermissions.Cancel, ct).ConfigureAwait(false);
            var value = rollbackId is { } sourceId ? (await RequiredAsync(command.Key, sourceId, false, ct).ConfigureAwait(false)).Value : command.Value;
            value = definition.Validate(value);
            var now = clock.UtcNow;
            if (command.EffectiveFrom is { } requested && requested < now)
                throw new ErpException(PlatformErrors.InvalidField("effectiveFrom", "configuration.effective_in_past", "Không được hồi tố thời điểm hiệu lực."));
            var effective = command.EffectiveFrom ?? now;
            // PostgreSQL timestamptz lưu microsecond; checksum phải cùng precision sau round-trip DB.
            effective = new DateTimeOffset(effective.UtcTicks - (effective.UtcTicks % 10), TimeSpan.Zero);
            var change = new ConfigChange(ids.NewId(), command.Key, target.ScopeType, target.ScopeRef, head.LastRevision + 1,
                1, definition.Sensitive ? "pending_approval" : "approved", string.Empty, value, definition.SchemaVersion,
                definition.Sensitive, effective, scopes.Current.RequiredUser.Value, null, command.Reason.Trim());
            change = change with { Checksum = ConfigIntegrity.Compute(scopes.Current.RequiredTenant.Value, definition, change) };
            await store.InsertAsync(change, head, ct).ConfigureAwait(false);
            var superseded = previous.FirstOrDefault() is { Status: "pending_approval" or "approved" or "scheduled" } prior ? prior : null;
            await RecordAsync(head, change, rollbackId is null ? "proposed" : "rollback_proposed", command.Reason, ct, superseded).ConfigureAwait(false);
            return await FinishAsync(change, 201, ct).ConfigureAwait(false);
        }, cancellationToken);
    }

    public Task<ConfigChange> TransitionAsync(ConfigTransition command, string action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ValidateReason(command.Reason);
        var permission = action switch
        {
            "approve" => ConfigPermissions.Approve,
            "publish" => ConfigPermissions.Publish,
            "cancel" => ConfigPermissions.Cancel,
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
        return transactions.ExecuteAsync(async ct =>
        {
            Definition(command.Key);
            await permissions.RequireAsync(permission, ct).ConfigureAwait(false);
            await permissions.RequireAsync(ConfigPermissions.ValueView, ct).ConfigureAwait(false);
            if (idempotency.Replay is { } replay) return await ReplayAsync(command.Key, replay, ct).ConfigureAwait(false);
            var head = await store.LockHeadAsync(command.Key, Target(), ct).ConfigureAwait(false);
            var change = await RequiredAsync(command.Key, command.Id, true, ct).ConfigureAwait(false);
            var before = change;
            EnsureExpected(change, command, head);

            if (action == "approve")
            {
                if (change.Status != "pending_approval" || !change.RequiresApproval) throw StateConflict();
                SodPolicy.EnsureDistinctActor("SOD-12", scopes.Current.RequiredUser, new UserId(change.CreatedBy));
                await store.SetStatusAsync(change, "approved", scopes.Current.RequiredUser.Value, ct).ConfigureAwait(false);
            }
            else if (action == "cancel")
            {
                if (change.Status is not ("pending_approval" or "approved" or "scheduled")) throw StateConflict();
                await store.SetStatusAsync(change, "cancelled", null, ct).ConfigureAwait(false);
            }
            else
            {
                if (change.Status != "approved") throw StateConflict();
                EnsureApproval(change);
                if (change.EffectiveFrom > clock.UtcNow)
                {
                    await store.SetStatusAsync(change, "scheduled", null, ct).ConfigureAwait(false);
                    await jobs.ScheduleAsync(new JobRequest(ConfigActivationJob.Type, scopes.Current.Company?.Value,
                        JsonSerializer.SerializeToElement(new ConfigActivation(change.Key, change.Id, change.Checksum), ConfigJson.Options),
                        $"config:{change.Id:D}", change.EffectiveFrom, 20), ct).ConfigureAwait(false);
                }
                else
                {
                    await store.ActivateAsync(change, ct).ConfigureAwait(false);
                }
            }

            change = await RequiredAsync(command.Key, command.Id, false, ct).ConfigureAwait(false);
            await RecordAsync(head, change, action == "publish" && change.Status == "active" ? "changed" : action, command.Reason, ct, before).ConfigureAwait(false);
            return await FinishAsync(change, 200, ct).ConfigureAwait(false);
        }, cancellationToken);
    }

    public Task ActivateScheduledAsync(ConfigActivation activation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(activation);
        return transactions.ExecuteAsync(async ct =>
        {
            Definition(activation.Key);
            var head = await store.LockHeadAsync(activation.Key, Target(), ct).ConfigureAwait(false);
            var change = await RequiredAsync(activation.Key, activation.Id, true, ct).ConfigureAwait(false);
            var before = change;
            // Sau activation/cancel/supersede, retry job là no-op, không phát event/audit thêm.
            if (change.Status is "active" or "cancelled" or "superseded") return false;
            await permissions.RequireAsync(ConfigPermissions.Publish, ct).ConfigureAwait(false);
            if (change.Status != "scheduled" || change.Revision != head.LastRevision || change.Checksum != activation.Checksum) throw StateConflict();
            EnsureApproval(change);
            if (change.EffectiveFrom > clock.UtcNow)
                throw new ErpException(new ErpError("configuration.not_due", ErrorKind.Conflict, "Cấu hình chưa đến thời điểm hiệu lực."));
            await store.ActivateAsync(change, ct).ConfigureAwait(false);
            change = await RequiredAsync(change.Key, change.Id, false, ct).ConfigureAwait(false);
            await RecordAsync(head, change, "changed", "Kích hoạt lịch đã duyệt", ct, before).ConfigureAwait(false);
            return true;
        }, cancellationToken);
    }

    private ConfigTarget Target()
    {
        var scope = scopes.Current;
        _ = scope.RequiredUser;
        return scope.Company is { } company ? new(ConfigScopeType.Company, company.Value) : new(ConfigScopeType.Tenant, scope.RequiredTenant.Value);
    }

    private ConfigDefinition Definition(string key)
    {
        var definition = catalog.Get(key);
        if (!definition.AllowedScopes.Contains(Target().ScopeType))
            throw new ErpException(PlatformErrors.InvalidField("key", "configuration.scope_invalid", "Key không cho phép scope hiện tại."));
        return definition;
    }

    private async Task<ConfigChange> RequiredAsync(string key, Guid id, bool forUpdate, CancellationToken cancellationToken)
    {
        var change = await store.GetAsync(key, id, Target(), forUpdate, cancellationToken).ConfigureAwait(false)
            ?? throw new ErpException(PlatformErrors.NotFound("configuration revision"));
        ConfigIntegrity.Verify(scopes.Current.RequiredTenant.Value, Definition(key), change);
        return change;
    }

    private async Task<ConfigChange> ReplayAsync(string key, IdempotencyResult replay, CancellationToken cancellationToken)
    {
        if (replay.ErrorCode is not null)
            throw new ErpException(new ErpError(replay.ErrorCode, Enum.TryParse<ErrorKind>(replay.ErrorKind, out var kind) ? kind : ErrorKind.BusinessRule, replay.ErrorMessage ?? "Request trước đó bị từ chối."));
        if (replay.ResourceType != "configuration.revision" || replay.ResourceId is not { } id) throw StateConflict();
        return await RequiredAsync(key, id, false, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ConfigChange> FinishAsync(ConfigChange change, int statusCode, CancellationToken cancellationToken)
    {
        await idempotency.CompleteAsync(new IdempotencyResult(statusCode, "configuration.revision", change.Id, change.Version, null, null, null, null), cancellationToken).ConfigureAwait(false);
        return change;
    }

    private async Task RecordAsync(ConfigHead head, ConfigChange change, string action, string reason, CancellationToken cancellationToken, ConfigChange? before = null)
    {
        var snapshot = Snapshot(change);
        var capability = action == "rollback_proposed" ? "CFG-08" : action == "proposed" && !change.RequiresApproval ? "CFG-02" : "CFG-07";
        await audit.WriteAsync(new AuditEntry("configuration." + action, "configuration.revision", change.Id, capability, reason.Trim(),
            Before: before is null ? null : Snapshot(before), After: snapshot), cancellationToken).ConfigureAwait(false);
        await outbox.AppendAsync(new IntegrationEvent("config." + action, 1, scopes.Current.Company?.Value, "configuration", head.Id,
            change.Revision, snapshot), cancellationToken).ConfigureAwait(false);
    }

    private static JsonElement Snapshot(ConfigChange change) => JsonSerializer.SerializeToElement(new
    {
        change.Id,
        change.Key,
        change.ScopeType,
        change.ScopeRef,
        change.Revision,
        change.Version,
        change.Status,
        change.Checksum,
        change.EffectiveFrom,
    }, ConfigJson.Options);

    private static void EnsureExpected(ConfigChange change, ConfigTransition command, ConfigHead head)
    {
        if (change.Version != command.Version) throw new ErpException(PlatformErrors.VersionMismatch());
        if (change.Checksum != command.Checksum || change.Revision != head.LastRevision) throw StateConflict();
    }

    private static void EnsureApproval(ConfigChange change)
    {
        if (change.RequiresApproval && (change.ApprovedBy is null || change.ApprovedBy == change.CreatedBy))
            throw new ErpException(new ErpError("configuration.approval_required", ErrorKind.Forbidden, "Cần người duyệt độc lập trước publish."));
    }

    private static void ValidateReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
            throw new ErpException(PlatformErrors.InvalidField("reason", "configuration.reason_required", "Lý do bắt buộc, tối đa 500 ký tự."));
    }

    private static ErpException StateConflict() => new(new ErpError("configuration.state_conflict", ErrorKind.Conflict, "Revision/trạng thái đã đổi hoặc không cho phép thao tác."));
}

public sealed record ConfigActivation(string Key, Guid Id, string Checksum);

public sealed class ConfigActivationJob(ConfigChangeHandler handler) : IJobHandler
{
    public const string Type = "configuration.activate";
    public string JobType => Type;

    public Task ExecuteAsync(JobContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var activation = context.Payload.Deserialize<ConfigActivation>(ConfigJson.Options)
            ?? throw new ErpException(PlatformErrors.InvalidField("payload", "configuration.job_invalid", "Payload lịch cấu hình không hợp lệ."));
        return handler.ActivateScheduledAsync(activation, cancellationToken);
    }
}
