using Erp.Core.Platform.Authorization;

namespace Erp.Core.Platform.Identity;

public static class IamPermissions
{
    public static readonly PermissionKey RoleView = new("iam.role.view");
    public static readonly PermissionKey RoleCreate = new("iam.role.create");
    public static readonly PermissionKey RoleEdit = new("iam.role.edit");
    public static readonly PermissionKey GrantView = new("iam.grant.view");
    public static readonly PermissionKey GrantAssign = new("iam.grant.assign");
    public static readonly PermissionKey GrantRevoke = new("iam.grant.revoke");
    public static readonly PermissionKey Approve = new("iam.grant.approve_sensitive");
    public static readonly PermissionKey UserInvite = new("iam.user.invite");
    public static readonly PermissionKey UserView = new("iam.user.view");
    public static readonly PermissionKey UserSuspend = new("iam.user.suspend");
    public static readonly PermissionKey MembershipEnd = new("iam.membership.end");
    public static readonly PermissionKey SessionView = new("iam.session.view");
    public static readonly PermissionKey SessionRevoke = new("iam.session.revoke");
    public static readonly PermissionKey AuthPolicyConfigure = new("iam.auth_policy.configure");
}

public sealed class IamPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(IamPermissions.RoleView, "IAM-03", "Xem role và permission registry", false),
        new(IamPermissions.RoleCreate, "IAM-03", "Tạo role", true),
        new(IamPermissions.RoleEdit, "IAM-03", "Đề xuất sửa/giảm quyền và retire role", true),
        new(IamPermissions.GrantView, "IAM-03", "Xem grant", false),
        new(IamPermissions.GrantAssign, "IAM-03", "Đề xuất gán role", true),
        new(IamPermissions.GrantRevoke, "IAM-03", "Thu hồi grant", true),
        new(IamPermissions.Approve, "IAM-03", "Duyệt quyền nhạy cảm độc lập", true),
        new(IamPermissions.UserInvite, "IAM-02", "Mời người dùng vào tenant và hủy lời mời", true),
        new(IamPermissions.UserView, "IAM-02", "Tra cứu thành viên để phân quyền", false),
        new(IamPermissions.UserSuspend, "IAM-02", "Khóa membership và thu hồi grant trong tenant", true),
        new(IamPermissions.MembershipEnd, "IAM-02", "Kết thúc membership và thu hồi grant trong tenant", true),
        new(IamPermissions.SessionView, "IAM-01", "Xem session đã truy cập tenant", false),
        new(IamPermissions.SessionRevoke, "IAM-01", "Thu hồi session trong tenant", true),
        new(IamPermissions.AuthPolicyConfigure, "IAM-01", "Cấu hình chính sách xác thực MFA/step-up và thời hạn phiên", true),
    ];
    public IEnumerable<SodRule> SodRules => [];
}
