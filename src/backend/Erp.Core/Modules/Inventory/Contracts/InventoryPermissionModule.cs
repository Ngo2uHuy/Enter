using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Inventory.Contracts;

public sealed class InventoryPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(InventoryPermissions.StockView, "INV-01", "Xem số lượng tồn kho/giữ hàng/khả dụng theo kho", false),
        new(InventoryPermissions.StockViewValue, "INV-01", "Xem giá trị tồn kho và đơn giá vốn (nhạy cảm)", true),
        new(InventoryPermissions.MovementView, "INV-02", "Xem biến động nhập xuất kho", false),
        new(InventoryPermissions.MovementCreate, "INV-02", "Tạo chứng từ nhập xuất kho", false),
        new(InventoryPermissions.MovementPost, "INV-02", "Ghi sổ biến động kho bất biến", true),
        new(InventoryPermissions.MovementReverse, "INV-02", "Đảo biến động kho bằng chứng từ đối ứng", true),
        new(InventoryPermissions.TransferView, "INV-03", "Xem phiếu chuyển kho nội bộ", false),
        new(InventoryPermissions.TransferCreate, "INV-03", "Tạo phiếu chuyển kho", false),
        new(InventoryPermissions.TransferSubmit, "INV-03", "Gửi duyệt chuyển kho", false),
        new(InventoryPermissions.TransferShip, "INV-03", "Xuất kho chuyển đi (in-transit)", true),
        new(InventoryPermissions.TransferReceive, "INV-03", "Xác nhận nhận hàng tại kho đích (khác người xuất)", true),
        new(InventoryPermissions.TransferCancel, "INV-03", "Hủy phiếu chuyển kho chưa xuất", false),
        new(InventoryPermissions.AdjustmentView, "INV-04", "Xem phiếu điều chỉnh tồn kho", false),
        new(InventoryPermissions.AdjustmentCreate, "INV-04", "Tạo phiếu điều chỉnh tồn kho có lý do", false),
        new(InventoryPermissions.AdjustmentSubmit, "INV-04", "Gửi duyệt phiếu điều chỉnh tồn kho", false),
        new(InventoryPermissions.AdjustmentApprove, "INV-04", "Duyệt phiếu điều chỉnh tồn kho (SOD-07)", true),
        new(InventoryPermissions.AdjustmentPost, "INV-04", "Ghi sổ điều chỉnh tồn kho (SOD-04)", true),
        new(InventoryPermissions.AdjustmentReverse, "INV-04", "Đảo điều chỉnh tồn kho", true),
        new(InventoryPermissions.CountView, "INV-05", "Xem đợt kiểm kê kho", false),
        new(InventoryPermissions.CountCreate, "INV-05", "Tạo đợt kiểm kê kho", false),
        new(InventoryPermissions.CountFreeze, "INV-05", "Chốt snapshot cutoff tồn kho kiểm kê", true),
        new(InventoryPermissions.CountRecord, "INV-05", "Ghi nhận số liệu đếm thực tế kiểm kê", false),
        new(InventoryPermissions.CountApproveVariance, "INV-05", "Duyệt chênh lệch kiểm kê độc lập", true),
        new(InventoryPermissions.CountPost, "INV-05", "Ghi sổ chênh lệch kiểm kê (SOD-04)", true),
        new(InventoryPermissions.CostingView, "INV-06", "Xem chính sách và kết quả tính giá vốn", false),
        new(InventoryPermissions.CostingConfigure, "INV-06", "Cấu hình phương pháp tính giá vốn (FIFO/BQ/đích danh)", true),
        new(InventoryPermissions.CostingRun, "INV-06", "Chạy tính giá vốn định kỳ và recost-forward", true),
        new(InventoryPermissions.CostingAdjust, "INV-06", "Điều chỉnh chênh lệch giá vốn trong kỳ mở", true),
        new(InventoryPermissions.CostingClose, "INV-06", "Đóng kỳ giá vốn kho", true),
        new(InventoryPermissions.TransferDocCreate, "INV-13", "Tạo phiếu xuất kho kiêm VCNB điện tử", false),
        new(InventoryPermissions.TransferDocIssue, "INV-13", "Phát hành phiếu xuất kho kiêm VCNB điện tử", true),
        new(InventoryPermissions.TransferDocView, "INV-13", "Xem phiếu xuất kho kiêm VCNB điện tử", false),
        new(InventoryPermissions.TransferDocCancel, "INV-13", "Hủy phiếu xuất kho kiêm VCNB điện tử", true),
    ];

    public IEnumerable<SodRule> SodRules => [];
}
