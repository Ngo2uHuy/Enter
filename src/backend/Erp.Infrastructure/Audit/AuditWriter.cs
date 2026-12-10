using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.Core.Platform.Audit;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Audit;

/// <summary>Audit append-only trong transaction nghiệp vụ; content_hash SHA-256 trên nội dung chuẩn hóa.</summary>
public sealed class AuditWriter(ErpDbContext db, IExecutionScopeAccessor scopeAccessor, IIdGenerator ids, IClock clock) : IAuditWriter
{
    public async Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var scope = scopeAccessor.Current;
        var id = ids.NewId();
        var at = clock.UtcNow;
        var before = entry.Before?.GetRawText();
        var after = entry.After?.GetRawText();
        var canonical = JsonSerializer.Serialize(new object?[]
        {
            scope.RequiredTenant.Value, at, id, scope.Company?.Value, scope.User?.Value, scope.ClientId, entry.Action,
            entry.ResourceType, entry.ResourceId, entry.CapabilityId, entry.Reason, scope.CorrelationId, before, after,
        });
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));

        await db.ExecuteAsync(
            "INSERT INTO platform.audit_event (tenant_id, created_at, id, subject_company_id, actor_user_id, actor_client_id, action, resource_type, "
            + "resource_id, capability_id, reason, correlation_id, before_data, after_data, content_hash) "
            + "VALUES (@tenant, @at, @id, @company, @user, @client, @action, @resourceType, @resourceId, @capability, @reason, @correlation, @before, @after, @hash)",
            cancellationToken,
            new SqlParam("tenant", scope.RequiredTenant.Value),
            SqlParam.Timestamp("at", at),
            new SqlParam("id", id),
            SqlParam.Uuid("company", scope.Company?.Value),
            SqlParam.Uuid("user", scope.User?.Value),
            SqlParam.Text("client", scope.ClientId),
            new SqlParam("action", entry.Action),
            new SqlParam("resourceType", entry.ResourceType),
            new SqlParam("resourceId", entry.ResourceId),
            SqlParam.Text("capability", entry.CapabilityId),
            SqlParam.Text("reason", entry.Reason),
            new SqlParam("correlation", scope.CorrelationId),
            SqlParam.Json("before", before),
            SqlParam.Json("after", after),
            new SqlParam("hash", hash)).ConfigureAwait(false);
    }
}
