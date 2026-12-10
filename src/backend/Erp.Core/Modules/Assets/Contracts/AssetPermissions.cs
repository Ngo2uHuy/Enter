using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Assets.Contracts;

public static class AssetPermissions
{
    public static readonly PermissionKey AssetView = new("ast.asset.view");
    public static readonly PermissionKey AssetCreate = new("ast.asset.create");
    public static readonly PermissionKey AssetEdit = new("ast.asset.edit");
    public static readonly PermissionKey AssetAssignCustodian = new("ast.asset.assign_custodian");
    public static readonly PermissionKey AssetGroupConfigure = new("ast.asset.group.configure");
    public static readonly PermissionKey CapitalizationView = new("ast.capitalization.view");
    public static readonly PermissionKey CapitalizationCreate = new("ast.capitalization.create");
    public static readonly PermissionKey CapitalizationApprove = new("ast.capitalization.approve");
    public static readonly PermissionKey CapitalizationPost = new("ast.capitalization.post");
    public static readonly PermissionKey CapitalizationReverse = new("ast.capitalization.reverse");
    public static readonly PermissionKey DepPolicyView = new("ast.depreciation.policy.view");
    public static readonly PermissionKey DepPolicyConfigure = new("ast.depreciation.policy.configure");
    public static readonly PermissionKey DepPolicyApprove = new("ast.depreciation.policy.approve");
    public static readonly PermissionKey DepView = new("ast.depreciation.view");
    public static readonly PermissionKey DepRun = new("ast.depreciation.run");
    public static readonly PermissionKey DepPost = new("ast.depreciation.post");
    public static readonly PermissionKey DepReverse = new("ast.depreciation.reverse");
    public static readonly PermissionKey DisposalView = new("ast.disposal.view");
    public static readonly PermissionKey DisposalCreate = new("ast.disposal.create");
    public static readonly PermissionKey DisposalApprove = new("ast.disposal.approve");
    public static readonly PermissionKey DisposalPost = new("ast.disposal.post");
    public static readonly PermissionKey DisposalReverse = new("ast.disposal.reverse");
    public static readonly PermissionKey PrepaidView = new("ast.prepaid.view");
    public static readonly PermissionKey PrepaidCreate = new("ast.prepaid.create");
    public static readonly PermissionKey PrepaidApprove = new("ast.prepaid.approve");
    public static readonly PermissionKey PrepaidPost = new("ast.prepaid.post");
    public static readonly PermissionKey CcdcView = new("ast.ccdc.view");
    public static readonly PermissionKey CcdcIssue = new("ast.ccdc.issue");
    public static readonly PermissionKey CcdcReturn = new("ast.ccdc.return");
    public static readonly PermissionKey CcdcWriteOff = new("ast.ccdc.write_off");
}

public sealed class AssetPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(AssetPermissions.AssetView, "AST-01", "Xem sổ tài sản cố định", false),
        new(AssetPermissions.AssetCreate, "AST-01", "Tạo hồ sơ tài sản cố định", false),
        new(AssetPermissions.AssetEdit, "AST-01", "Sửa hồ sơ tài sản chưa ghi tăng", false),
        new(AssetPermissions.AssetAssignCustodian, "AST-01", "Bàn giao người quản lý và vị trí tài sản", false),
        new(AssetPermissions.AssetGroupConfigure, "AST-01", "Cấu hình nhóm tài sản cố định", true),
        new(AssetPermissions.CapitalizationView, "AST-02", "Xem chứng từ ghi tăng tài sản", false),
        new(AssetPermissions.CapitalizationCreate, "AST-02", "Lập đề xuất ghi tăng/vốn hóa tài sản", false),
        new(AssetPermissions.CapitalizationApprove, "AST-02", "Phê duyệt ghi tăng tài sản độc lập", true),
        new(AssetPermissions.CapitalizationPost, "AST-02", "Ghi sổ tăng nguyên giá tài sản", true),
        new(AssetPermissions.CapitalizationReverse, "AST-02", "Đảo bút toán ghi tăng tài sản", true),
        new(AssetPermissions.DepPolicyView, "AST-03", "Xem chính sách khấu hao", false),
        new(AssetPermissions.DepPolicyConfigure, "AST-03", "Cấu hình phương pháp và thời gian khấu hao", true),
        new(AssetPermissions.DepPolicyApprove, "AST-03", "Duyệt chính sách khấu hao độc lập", true),
        new(AssetPermissions.DepView, "AST-04", "Xem bảng khấu hao kỳ", false),
        new(AssetPermissions.DepRun, "AST-04", "Tính thử khấu hao kỳ", false),
        new(AssetPermissions.DepPost, "AST-04", "Ghi sổ khấu hao kỳ idempotent", true),
        new(AssetPermissions.DepReverse, "AST-04", "Đảo bút toán khấu hao kỳ", true),
        new(AssetPermissions.DisposalView, "AST-06", "Xem chứng từ thanh lý/nhượng bán tài sản", false),
        new(AssetPermissions.DisposalCreate, "AST-06", "Lập đề nghị thanh lý tài sản", false),
        new(AssetPermissions.DisposalApprove, "AST-06", "Phê duyệt thanh lý tài sản độc lập", true),
        new(AssetPermissions.DisposalPost, "AST-06", "Ghi sổ thanh lý và lãi/lỗ tài sản", true),
        new(AssetPermissions.DisposalReverse, "AST-06", "Đảo bút toán thanh lý tài sản", true),
        new(AssetPermissions.PrepaidView, "AST-09", "Xem chi phí chờ phân bổ 242", false),
        new(AssetPermissions.PrepaidCreate, "AST-09", "Tạo lịch phân bổ chi phí 242", false),
        new(AssetPermissions.PrepaidApprove, "AST-09", "Duyệt lịch phân bổ 242 độc lập", true),
        new(AssetPermissions.PrepaidPost, "AST-09", "Ghi sổ phân bổ chi phí 242 định kỳ", true),
        new(AssetPermissions.CcdcView, "AST-09", "Xem công cụ dụng cụ đang dùng", false),
        new(AssetPermissions.CcdcIssue, "AST-09", "Xuất dùng CCDC theo người/vị trí", false),
        new(AssetPermissions.CcdcReturn, "AST-09", "Thu hồi CCDC", false),
        new(AssetPermissions.CcdcWriteOff, "AST-09", "Báo hỏng/ghi giảm CCDC", true),
    ];

    public IEnumerable<SodRule> SodRules => [];
}
