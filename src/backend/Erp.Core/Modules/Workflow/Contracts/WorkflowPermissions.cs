using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Workflow.Contracts;

public static class WorkflowPermissions
{
    public static readonly PermissionKey RequestView = new("wfl.request.view");
    public static readonly PermissionKey RequestSubmit = new("wfl.request.submit");
    public static readonly PermissionKey RequestApprove = new("wfl.request.approve");
    public static readonly PermissionKey RequestReject = new("wfl.request.reject");
    public static readonly PermissionKey PolicyConfigure = new("wfl.policy.configure");
    public static readonly PermissionKey DelegationView = new("wfl.delegation.view");
    public static readonly PermissionKey DelegationCreate = new("wfl.delegation.create");
    public static readonly PermissionKey DelegationRevoke = new("wfl.delegation.revoke");
}

public sealed class WorkflowPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(WorkflowPermissions.RequestView, "WFL-01", "Xem yêu cầu phê duyệt", false),
        new(WorkflowPermissions.RequestSubmit, "WFL-01", "Gửi yêu cầu phê duyệt chứng từ", false),
        new(WorkflowPermissions.RequestApprove, "WFL-01", "Phê duyệt yêu cầu trong phạm vi", true),
        new(WorkflowPermissions.RequestReject, "WFL-01", "Từ chối yêu cầu phê duyệt có lý do", true),
        new(WorkflowPermissions.PolicyConfigure, "WFL-02", "Cấu hình chính sách ngưỡng phê duyệt N0/N1/N2", true),
        new(WorkflowPermissions.DelegationView, "WFL-04", "Xem danh sách ủy quyền phê duyệt", false),
        new(WorkflowPermissions.DelegationCreate, "WFL-04", "Tạo ủy quyền phê duyệt có phạm vi và thời hạn", true),
        new(WorkflowPermissions.DelegationRevoke, "WFL-04", "Thu hồi ủy quyền phê duyệt tức thì", true),
    ];

    public IEnumerable<SodRule> SodRules => [];
}
