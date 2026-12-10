using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Workflow.Application;
using Erp.Core.Modules.Workflow.Contracts;
using Erp.Infrastructure.Persistence;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Workflow;

public sealed class WorkflowStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IWorkflowStore
{
    private const string PolSel = "SELECT id, document_type, revision, currency_code, n0_amount, n1_amount, n2_amount, level1_role_code, level2_role_code, level3_role_code, require_step_up_above_n1, status, proposed_by, approved_by, checksum, reason, row_version FROM workflow.approval_policy WHERE tenant_id = @tenant AND company_id = @company ";
    private const string DelSel = "SELECT id, delegator_user_id, delegate_user_id, document_types, max_amount, currency_code, starts_at, ends_at, status, reason, revoked_by, revoked_at, row_version FROM workflow.approval_delegation WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<ApprovalPolicyDto>> ListPoliciesAsync(string? documentType, int limit, CancellationToken ct)
        => await db.QueryAsync(PolSel + "AND (@dt::text IS NULL OR document_type = @dt) ORDER BY document_type, revision DESC LIMIT @lim",
            ReadPolicy, ct, C(SqlParam.Text("dt", documentType), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<ApprovalPolicyDto?> GetPolicyAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(PolSel + "AND id = @id", ReadPolicy, ct, C(new SqlParam("id", id)));

    public Task<ApprovalPolicyDto?> GetActivePolicyAsync(string documentType, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(PolSel + "AND document_type = @dt AND status = 'active' LIMIT 1", ReadPolicy, ct, C(new SqlParam("dt", documentType)));

    public async Task<long> GetLatestPolicyRevisionAsync(string documentType, CancellationToken ct)
        => await db.QuerySingleOrDefaultAsync("SELECT coalesce(max(revision), 0) FROM workflow.approval_policy WHERE tenant_id = @tenant AND company_id = @company AND document_type = @dt",
            r => r.GetInt64(0), ct, C(new SqlParam("dt", documentType))).ConfigureAwait(false);

    public Task InsertPolicyAsync(ApprovalPolicyDto p, decimal n0, decimal n1, decimal n2, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO workflow.approval_policy (tenant_id, company_id, id, document_type, revision, currency_code, n0_amount, n1_amount, n2_amount, level1_role_code, level2_role_code, level3_role_code, require_step_up_above_n1, status, proposed_by, checksum, reason) VALUES (@tenant, @company, @id, @dt, @rev, @cur, @n0, @n1, @n2, @l1, @l2, @l3, @su, 'pending_approval', @by, @sum, @rsn)",
            ct, C(new SqlParam("id", p.Id), new SqlParam("dt", p.DocumentType), new SqlParam("rev", p.Revision), new SqlParam("cur", p.CurrencyCode),
                new SqlParam("n0", n0), new SqlParam("n1", n1), new SqlParam("n2", n2), new SqlParam("l1", p.Level1RoleCode), new SqlParam("l2", p.Level2RoleCode),
                new SqlParam("l3", p.Level3RoleCode), new SqlParam("su", p.RequireStepUpAboveN1), new SqlParam("by", p.ProposedBy), new SqlParam("sum", p.Checksum), new SqlParam("rsn", p.Reason)));

    public async Task ActivatePolicyAsync(ApprovalPolicyDto p, Guid approvedBy, CancellationToken ct)
    {
        await db.ExecuteAsync("UPDATE workflow.approval_policy SET status = 'superseded', row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND document_type = @dt AND status = 'active'",
            ct, C(new SqlParam("dt", p.DocumentType))).ConfigureAwait(false);
        var n = await db.ExecuteAsync("UPDATE workflow.approval_policy SET status = 'active', approved_by = @app, approved_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver AND status = 'pending_approval'",
            ct, C(new SqlParam("id", p.Id), new SqlParam("ver", p.Version), new SqlParam("app", approvedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ApprovalDelegationDto>> ListDelegationsAsync(Guid? delegateUserId, int limit, CancellationToken ct)
        => await db.QueryAsync(DelSel + "AND (@uid::uuid IS NULL OR delegate_user_id = @uid) ORDER BY created_at DESC LIMIT @lim",
            ReadDelegation, ct, C(SqlParam.Uuid("uid", delegateUserId), new SqlParam("lim", limit))).ConfigureAwait(false);

    public Task<ApprovalDelegationDto?> GetDelegationAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(DelSel + "AND id = @id", ReadDelegation, ct, C(new SqlParam("id", id)));

    public Task InsertDelegationAsync(ApprovalDelegationDto d, decimal maxAmount, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO workflow.approval_delegation (tenant_id, company_id, id, delegator_user_id, delegate_user_id, document_types, max_amount, currency_code, starts_at, ends_at, status, reason) VALUES (@tenant, @company, @id, @from, @to, @types, @max, @cur, @s, @e, 'active', @rsn)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("from", d.DelegatorUserId), new SqlParam("to", d.DelegateUserId),
                new SqlParam("types", d.DocumentTypes.ToArray(), NpgsqlDbType.Array | NpgsqlDbType.Text), new SqlParam("max", maxAmount),
                new SqlParam("cur", d.CurrencyCode), new SqlParam("s", d.StartsAt), new SqlParam("e", d.EndsAt), new SqlParam("rsn", d.Reason)));

    public async Task RevokeDelegationAsync(ApprovalDelegationDto d, Guid revokedBy, DateTimeOffset revokedAt, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE workflow.approval_delegation SET status = 'revoked', revoked_by = @by, revoked_at = @at, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver AND status = 'active'",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("by", revokedBy), new SqlParam("at", revokedAt))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private const string InstSel = "SELECT id, document_type, document_id, document_version, document_checksum, gross_amount, currency_code, approval_rate, gross_amount_vnd, policy_id, required_levels, current_level, state, submitted_by, submitted_at, completed_at, reason, row_version FROM workflow.approval_instance WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<ApprovalInstanceDto>> ListInstancesAsync(string? state, string? documentType, int limit, CancellationToken ct)
        => await db.QueryAsync(InstSel + "AND (@st::text IS NULL OR state = @st) AND (@dt::text IS NULL OR document_type = @dt) ORDER BY submitted_at DESC LIMIT @lim",
            ReadInstance, ct, C(SqlParam.Text("st", state), SqlParam.Text("dt", documentType), new SqlParam("lim", limit))).ConfigureAwait(false);

    public async Task<ApprovalInstanceDto?> GetInstanceAsync(Guid id, CancellationToken ct)
    {
        var h = await db.QuerySingleOrDefaultAsync(InstSel + "AND id = @id", ReadInstance, ct, C(new SqlParam("id", id))).ConfigureAwait(false);
        if (h is null) return null;
        var steps = await db.QueryAsync("SELECT id, instance_id, level_no, required_role_code, state, actor_user_id, delegator_user_id, delegation_id, decision_reason, decided_at FROM workflow.approval_step WHERE tenant_id = @tenant AND company_id = @company AND instance_id = @id ORDER BY level_no",
            r => new ApprovalStepDto(r.GetGuid(0), r.GetGuid(1), (int)r.GetInt64(2), r.GetString(3), r.GetString(4), r.GetNullableGuid(5), r.GetNullableGuid(6), r.GetNullableGuid(7), r.IsDBNull(8) ? null : r.GetString(8), r.IsDBNull(9) ? null : r.GetFieldValue<DateTimeOffset>(9)),
            ct, C(new SqlParam("id", id))).ConfigureAwait(false);
        return h with { Steps = steps };
    }

    public async Task InsertInstanceAsync(ApprovalInstanceDto i, decimal gross, decimal rate, decimal grossVnd, CancellationToken ct)
    {
        await db.ExecuteAsync("INSERT INTO workflow.approval_instance (tenant_id, company_id, id, document_type, document_id, document_version, document_checksum, gross_amount, currency_code, approval_rate, gross_amount_vnd, policy_id, required_levels, current_level, state, submitted_by, submitted_at, reason) VALUES (@tenant, @company, @id, @dt, @did, @dv, @cs, @ga, @cur, @rt, @vnd, @pid, @rl, @cl, @st, @by, @at, @rsn)",
            ct, C(new SqlParam("id", i.Id), new SqlParam("dt", i.DocumentType), new SqlParam("did", i.DocumentId), new SqlParam("dv", i.DocumentVersion), new SqlParam("cs", i.DocumentChecksum), new SqlParam("ga", gross), new SqlParam("cur", i.CurrencyCode), new SqlParam("rt", rate), new SqlParam("vnd", grossVnd), SqlParam.Uuid("pid", i.PolicyId), new SqlParam("rl", (long)i.RequiredLevels), new SqlParam("cl", (long)i.CurrentLevel), new SqlParam("st", i.State), new SqlParam("by", i.SubmittedBy), new SqlParam("at", i.SubmittedAt), SqlParam.Text("rsn", i.Reason))).ConfigureAwait(false);
        foreach (var s in i.Steps)
            await db.ExecuteAsync("INSERT INTO workflow.approval_step (tenant_id, company_id, id, instance_id, level_no, required_role_code, state) VALUES (@tenant, @company, @id, @iid, @lvl, @role, 'pending')", ct, C(new SqlParam("id", s.Id), new SqlParam("iid", s.InstanceId), new SqlParam("lvl", (long)s.LevelNo), new SqlParam("role", s.RequiredRoleCode))).ConfigureAwait(false);
    }

    public async Task RecordDecisionAsync(ApprovalInstanceDto i, ApprovalStepDto s, string nextState, int nextLevel, DateTimeOffset? completedAt, CancellationToken ct)
    {
        var n1 = await db.ExecuteAsync("UPDATE workflow.approval_step SET state = @st, actor_user_id = @act, delegator_user_id = @del, delegation_id = @did, decision_reason = @rsn, decided_at = @at WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND state = 'pending'", ct, C(new SqlParam("id", s.Id), new SqlParam("st", s.State), SqlParam.Uuid("act", s.ActorUserId), SqlParam.Uuid("del", s.DelegatorUserId), SqlParam.Uuid("did", s.DelegationId), SqlParam.Text("rsn", s.DecisionReason), new SqlParam("at", s.DecidedAt, NpgsqlDbType.TimestampTz))).ConfigureAwait(false);
        var n2 = await db.ExecuteAsync("UPDATE workflow.approval_instance SET state = @st, current_level = @lvl, completed_at = @at, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver AND state = 'pending'", ct, C(new SqlParam("id", i.Id), new SqlParam("ver", i.Version), new SqlParam("st", nextState), new SqlParam("lvl", (long)nextLevel), new SqlParam("at", completedAt, NpgsqlDbType.TimestampTz))).ConfigureAwait(false);
        if (n1 != 1 || n2 != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public Task InvalidatePendingForDocumentAsync(string documentType, Guid documentId, string reason, CancellationToken ct)
        => db.ExecuteAsync("UPDATE workflow.approval_instance SET state = 'invalidated', reason = @rsn, completed_at = clock_timestamp(), row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND document_type = @dt AND document_id = @did AND state = 'pending'", ct, C(new SqlParam("dt", documentType), new SqlParam("did", documentId), new SqlParam("rsn", reason)));

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static ApprovalInstanceDto ReadInstance(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetInt64(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), r.GetNullableGuid(9), (int)r.GetInt64(10), (int)r.GetInt64(11), r.GetString(12), r.GetGuid(13), r.GetFieldValue<DateTimeOffset>(14), r.IsDBNull(15) ? null : r.GetFieldValue<DateTimeOffset>(15), r.IsDBNull(16) ? null : r.GetString(16), r.GetInt64(17), []);
    private static ApprovalDelegationDto ReadDelegation(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetFieldValue<string[]>(3), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetFieldValue<DateTimeOffset>(6), r.GetFieldValue<DateTimeOffset>(7), r.GetString(8), r.GetString(9), r.GetNullableGuid(10), r.IsDBNull(11) ? null : r.GetFieldValue<DateTimeOffset>(11), r.GetInt64(12));
    private static ApprovalPolicyDto ReadPolicy(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetInt64(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetString(8), r.GetString(9), r.GetBoolean(10), r.GetString(11), r.GetGuid(12), r.GetNullableGuid(13), r.GetString(14), r.GetString(15), r.GetInt64(16));
}
