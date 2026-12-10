using Erp.Core.Modules.Workflow.Application;

namespace Erp.Core.Modules.Workflow.Contracts;

internal sealed class WflStoreStub : IWorkflowStore
{
    private readonly Dictionary<Guid, ApprovalPolicyDto> _pols = [];
    private readonly Dictionary<Guid, ApprovalDelegationDto> _dels = [];
    private readonly Dictionary<Guid, ApprovalInstanceDto> _insts = [];
    public Task<IReadOnlyList<ApprovalPolicyDto>> ListPoliciesAsync(string? dt, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ApprovalPolicyDto>>(_pols.Values.ToList());
    public Task<ApprovalPolicyDto?> GetPolicyAsync(Guid id, CancellationToken ct) => Task.FromResult(_pols.GetValueOrDefault(id));
    public Task<ApprovalPolicyDto?> GetActivePolicyAsync(string dt, CancellationToken ct) => Task.FromResult(_pols.Values.FirstOrDefault(x => x.DocumentType == dt && x.Status == "active"));
    public Task<long> GetLatestPolicyRevisionAsync(string dt, CancellationToken ct) => Task.FromResult(0L);
    public Task InsertPolicyAsync(ApprovalPolicyDto p, decimal n0, decimal n1, decimal n2, CancellationToken ct) { _pols[p.Id] = p; return Task.CompletedTask; }
    public Task ActivatePolicyAsync(ApprovalPolicyDto p, Guid by, CancellationToken ct) { _pols[p.Id] = p with { Status = "active", ApprovedBy = by, Version = p.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<ApprovalDelegationDto>> ListDelegationsAsync(Guid? u, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ApprovalDelegationDto>>(_dels.Values.ToList());
    public Task<ApprovalDelegationDto?> GetDelegationAsync(Guid id, CancellationToken ct) => Task.FromResult(_dels.GetValueOrDefault(id));
    public Task InsertDelegationAsync(ApprovalDelegationDto d, decimal m, CancellationToken ct) { _dels[d.Id] = d; return Task.CompletedTask; }
    public Task RevokeDelegationAsync(ApprovalDelegationDto d, Guid by, DateTimeOffset at, CancellationToken ct) { _dels[d.Id] = d with { Status = "revoked", RevokedBy = by, RevokedAt = at, Version = d.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<ApprovalInstanceDto>> ListInstancesAsync(string? s, string? d, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<ApprovalInstanceDto>>(_insts.Values.ToList());
    public Task<ApprovalInstanceDto?> GetInstanceAsync(Guid id, CancellationToken ct) => Task.FromResult(_insts.GetValueOrDefault(id));
    public Task InsertInstanceAsync(ApprovalInstanceDto i, decimal g, decimal r, decimal v, CancellationToken ct) { _insts[i.Id] = i; return Task.CompletedTask; }
    public Task RecordDecisionAsync(ApprovalInstanceDto i, ApprovalStepDto s, string st, int nl, DateTimeOffset? at, CancellationToken ct) => Task.CompletedTask;
    public Task InvalidatePendingForDocumentAsync(string dt, Guid did, string r, CancellationToken ct) => Task.CompletedTask;
}
