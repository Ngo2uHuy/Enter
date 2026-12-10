using Erp.Core.Platform.Authorization;

namespace Erp.Core.Platform.Governance;

public static class GovernancePermissions
{
    public static readonly PermissionKey ScopeView = new("iam.scope.view");
    public static readonly PermissionKey ScopeConfigure = new("iam.scope.configure");
    public static readonly PermissionKey FieldPolicyView = new("iam.field_policy.view");
    public static readonly PermissionKey FieldPolicyConfigure = new("iam.field_policy.configure");
    public static readonly PermissionKey SodRuleView = new("iam.sod_rule.view");
    public static readonly PermissionKey SodRuleConfigure = new("iam.sod_rule.configure");
    public static readonly PermissionKey SodExceptionView = new("grc.sod_exception.view");
    public static readonly PermissionKey SodExceptionCreate = new("grc.sod_exception.create");
    public static readonly PermissionKey SodExceptionApprove = new("grc.sod_exception.approve");
}

public sealed class GovernancePermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(GovernancePermissions.ScopeView, "IAM-04", "Xem phạm vi dữ liệu theo chi nhánh/kho/own", false),
        new(GovernancePermissions.ScopeConfigure, "IAM-04", "Cấu hình phạm vi dữ liệu chi nhánh/kho/own", true),
        new(GovernancePermissions.FieldPolicyView, "IAM-05", "Xem chính sách che trường nhạy cảm", false),
        new(GovernancePermissions.FieldPolicyConfigure, "IAM-05", "Cấu hình chính sách che trường nhạy cảm", true),
        new(GovernancePermissions.SodRuleView, "IAM-06", "Xem danh mục và cấu hình quy tắc SoD", false),
        new(GovernancePermissions.SodRuleConfigure, "IAM-06", "Cấu hình quy tắc SoD trong guardrail", true),
        new(GovernancePermissions.SodExceptionView, "GRC-02", "Xem danh sách ngoại lệ SoD mức CB", false),
        new(GovernancePermissions.SodExceptionCreate, "GRC-02", "Đề xuất ngoại lệ SoD mức CB có hạn", true),
        new(GovernancePermissions.SodExceptionApprove, "GRC-02", "Phê duyệt ngoại lệ SoD mức CB độc lập", true),
    ];
    public IEnumerable<SodRule> SodRules => [];
}
