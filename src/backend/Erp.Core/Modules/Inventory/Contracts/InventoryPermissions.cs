using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Inventory.Contracts;

public static class InventoryPermissions
{
    public static readonly PermissionKey StockView = new("inv.stock.view");
    public static readonly PermissionKey StockViewValue = new("inv.stock.view_value");

    public static readonly PermissionKey MovementView = new("inv.movement.view");
    public static readonly PermissionKey MovementCreate = new("inv.movement.create");
    public static readonly PermissionKey MovementPost = new("inv.movement.post");
    public static readonly PermissionKey MovementReverse = new("inv.movement.reverse");

    public static readonly PermissionKey TransferView = new("inv.transfer.view");
    public static readonly PermissionKey TransferCreate = new("inv.transfer.create");
    public static readonly PermissionKey TransferSubmit = new("inv.transfer.submit");
    public static readonly PermissionKey TransferShip = new("inv.transfer.ship");
    public static readonly PermissionKey TransferReceive = new("inv.transfer.receive");
    public static readonly PermissionKey TransferCancel = new("inv.transfer.cancel");

    public static readonly PermissionKey AdjustmentView = new("inv.adjustment.view");
    public static readonly PermissionKey AdjustmentCreate = new("inv.adjustment.create");
    public static readonly PermissionKey AdjustmentSubmit = new("inv.adjustment.submit");
    public static readonly PermissionKey AdjustmentApprove = new("inv.adjustment.approve");
    public static readonly PermissionKey AdjustmentPost = new("inv.adjustment.post");
    public static readonly PermissionKey AdjustmentReverse = new("inv.adjustment.reverse");

    public static readonly PermissionKey CountView = new("inv.count.view");
    public static readonly PermissionKey CountCreate = new("inv.count.create");
    public static readonly PermissionKey CountFreeze = new("inv.count.freeze");
    public static readonly PermissionKey CountRecord = new("inv.count.record");
    public static readonly PermissionKey CountApproveVariance = new("inv.count.approve_variance");
    public static readonly PermissionKey CountPost = new("inv.count.post");

    public static readonly PermissionKey CostingView = new("inv.costing.view");
    public static readonly PermissionKey CostingConfigure = new("inv.costing.configure");
    public static readonly PermissionKey CostingRun = new("inv.costing.run");
    public static readonly PermissionKey CostingAdjust = new("inv.costing.adjust");
    public static readonly PermissionKey CostingClose = new("inv.costing.close");

    public static readonly PermissionKey TransferDocCreate = new("inv.transfer_doc.create");
    public static readonly PermissionKey TransferDocIssue = new("inv.transfer_doc.issue");
    public static readonly PermissionKey TransferDocView = new("inv.transfer_doc.view");
    public static readonly PermissionKey TransferDocCancel = new("inv.transfer_doc.cancel");
}
