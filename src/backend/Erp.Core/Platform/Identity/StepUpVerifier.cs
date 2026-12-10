using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Time;
using Erp.BuildingBlocks.Traceability;

namespace Erp.Core.Platform.Identity;

[Capability("IAM-01")]
public sealed class StepUpVerifier(IAuthPolicyStore policyStore, ISessionRegistry sessions, IExecutionScopeAccessor scopes, IClock clock) : IStepUpVerifier
{
    public Task<AuthPolicy> GetEffectivePolicyAsync(CancellationToken cancellationToken)
        => policyStore.GetPolicyAsync(cancellationToken);

    public async Task RequireMfaAsync(Guid currentSessionId, CancellationToken cancellationToken)
    {
        if (currentSessionId == Guid.Empty) throw SessionErrors.Required();
        var userId = scopes.Current.RequiredUser.Value;
        var state = await sessions.GetAuthStateAsync(currentSessionId, userId, cancellationToken).ConfigureAwait(false)
            ?? throw SessionErrors.Required();
        if (!state.MfaVerified || state.MfaVerifiedAt is null)
            throw new ErpException(new ErpError("iam.mfa.required", ErrorKind.Forbidden, "Thao tác yêu cầu phiên đăng nhập đã xác thực MFA."));
    }

    public async Task RequireStepUpAsync(Guid currentSessionId, string action, CancellationToken cancellationToken)
    {
        if (currentSessionId == Guid.Empty) throw SessionErrors.Required();
        var userId = scopes.Current.RequiredUser.Value;
        var policy = await policyStore.GetPolicyAsync(cancellationToken).ConfigureAwait(false);
        var state = await sessions.GetAuthStateAsync(currentSessionId, userId, cancellationToken).ConfigureAwait(false)
            ?? throw SessionErrors.Required();
        var maxAge = TimeSpan.FromMinutes(policy.StepUpMaxAgeMinutes);
        if (!state.MfaVerified || state.MfaVerifiedAt is null || clock.UtcNow - state.MfaVerifiedAt.Value > maxAge)
            throw new ErpException(new ErpError("iam.step_up.required", ErrorKind.Forbidden, $"Cần xác thực lại MFA trong vòng {policy.StepUpMaxAgeMinutes} phút cho thao tác {action}."));
    }
}
