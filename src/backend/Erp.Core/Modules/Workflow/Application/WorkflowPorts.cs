using Erp.Core.Modules.Workflow.Contracts;

namespace Erp.Core.Modules.Workflow.Application;

public sealed record ProposeApprovalPolicyCommand(string DocumentType, string CurrencyCode, string N0Amount, string N1Amount,
    string N2Amount, string Level1RoleCode, string Level2RoleCode, string Level3RoleCode, bool RequireStepUpAboveN1, string Reason);

public sealed record CreateDelegationCommand(Guid DelegateUserId, IReadOnlyList<string> DocumentTypes, string MaxAmount,
    string CurrencyCode, DateTimeOffset? StartsAt, int DurationDays, string Reason);

public sealed record SubmitApprovalRequestCommand(string DocumentType, Guid DocumentId, long DocumentVersion,
    string DocumentChecksum, string GrossAmount, string CurrencyCode, string ApprovalRate, string? Reason);

public sealed record DecideApprovalRequestCommand(Guid InstanceId, long Version, long ExpectedDocumentVersion,
    string ExpectedDocumentChecksum, string? Reason, Guid? DelegationId);

public interface IWorkflowStore
{
    Task<IReadOnlyList<ApprovalPolicyDto>> ListPoliciesAsync(string? documentType, int limit, CancellationToken ct);
    Task<ApprovalPolicyDto?> GetPolicyAsync(Guid id, CancellationToken ct);
    Task<ApprovalPolicyDto?> GetActivePolicyAsync(string documentType, CancellationToken ct);
    Task<long> GetLatestPolicyRevisionAsync(string documentType, CancellationToken ct);
    Task InsertPolicyAsync(ApprovalPolicyDto policy, decimal n0, decimal n1, decimal n2, CancellationToken ct);
    Task ActivatePolicyAsync(ApprovalPolicyDto policy, Guid approvedBy, CancellationToken ct);

    Task<IReadOnlyList<ApprovalDelegationDto>> ListDelegationsAsync(Guid? delegateUserId, int limit, CancellationToken ct);
    Task<ApprovalDelegationDto?> GetDelegationAsync(Guid id, CancellationToken ct);
    Task InsertDelegationAsync(ApprovalDelegationDto delegation, decimal maxAmount, CancellationToken ct);
    Task RevokeDelegationAsync(ApprovalDelegationDto delegation, Guid revokedBy, DateTimeOffset revokedAt, CancellationToken ct);

    Task<IReadOnlyList<ApprovalInstanceDto>> ListInstancesAsync(string? state, string? documentType, int limit, CancellationToken ct);
    Task<ApprovalInstanceDto?> GetInstanceAsync(Guid id, CancellationToken ct);
    Task InsertInstanceAsync(ApprovalInstanceDto instance, decimal gross, decimal rate, decimal grossVnd, CancellationToken ct);
    Task RecordDecisionAsync(ApprovalInstanceDto instance, ApprovalStepDto step, string nextInstanceState, int nextLevel,
        DateTimeOffset? completedAt, CancellationToken ct);
    Task InvalidatePendingForDocumentAsync(string documentType, Guid documentId, string reason, CancellationToken ct);
}
