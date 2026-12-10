using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Cutover.Contracts;

public static class CutoverPermissions
{
    public static readonly PermissionKey View = new("int.cutover.view");
    public static readonly PermissionKey ImportOpening = new("int.cutover.import_opening");
    public static readonly PermissionKey Reconcile = new("int.cutover.reconcile");
    public static readonly PermissionKey Approve = new("int.cutover.approve");
    public static readonly PermissionKey Lock = new("int.cutover.lock");
    public static readonly PermissionKey Unlock = new("int.cutover.unlock");
}

public sealed class CutoverPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(CutoverPermissions.View, "INT-11", "Xem lô số dư đầu kỳ và đối soát cutover", false),
        new(CutoverPermissions.ImportOpening, "INT-11", "Nhập số dư đầu kỳ GL và chi tiết phân hệ", true),
        new(CutoverPermissions.Reconcile, "INT-11", "Đối soát chi tiết phân hệ với control accounts", false),
        new(CutoverPermissions.Approve, "INT-11", "Phê duyệt lô số dư đầu kỳ độc lập (GD)", true),
        new(CutoverPermissions.Lock, "INT-11", "Khóa lô số dư đầu kỳ trước go-live", true),
        new(CutoverPermissions.Unlock, "INT-11", "Mở khóa số dư đầu kỳ sau khóa (step-up, SOD-10)", true),
    ];

    public IEnumerable<SodRule> SodRules =>
    [
        new("SOD-10", CutoverPermissions.Unlock, FinancePermissions.JournalPost, SodLevel.Block),
    ];
}
