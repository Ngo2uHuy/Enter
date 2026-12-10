using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.MasterData.Contracts;

public static class MasterDataPermissions
{
    public static readonly PermissionKey PartyView = new("mdm.party.view");
    public static readonly PermissionKey PartyCreate = new("mdm.party.create");
    public static readonly PermissionKey PartyEdit = new("mdm.party.edit");
    public static readonly PermissionKey PartyBankView = new("mdm.party.bank.view");
    public static readonly PermissionKey PartyBankEdit = new("mdm.party.bank.edit");
    public static readonly PermissionKey PartyMerge = new("mdm.party.merge");
    public static readonly PermissionKey ItemView = new("mdm.item.view");
    public static readonly PermissionKey ItemCreate = new("mdm.item.create");
    public static readonly PermissionKey ItemEdit = new("mdm.item.edit");
    public static readonly PermissionKey ItemDeactivate = new("mdm.item.deactivate");
    public static readonly PermissionKey UomView = new("mdm.uom.view");
    public static readonly PermissionKey UomConfigure = new("mdm.uom.configure");
    public static readonly PermissionKey FxRateView = new("mdm.fx_rate.view");
    public static readonly PermissionKey FxRateEdit = new("mdm.fx_rate.edit");
    public static readonly PermissionKey FxRateImport = new("mdm.fx_rate.import");
    public static readonly PermissionKey FxRateApprove = new("mdm.fx_rate.approve");
    public static readonly PermissionKey TermsView = new("mdm.terms.view");
    public static readonly PermissionKey TermsConfigure = new("mdm.terms.configure");
    public static readonly PermissionKey AddressEdit = new("mdm.address.edit");
    public static readonly PermissionKey TaxRegEdit = new("mdm.tax_reg.edit");
    public static readonly PermissionKey CoaView = new("mdm.coa.view");
    public static readonly PermissionKey CoaCreate = new("mdm.coa.create");
    public static readonly PermissionKey CoaEdit = new("mdm.coa.edit");
    public static readonly PermissionKey CoaDeactivate = new("mdm.coa.deactivate");
    public static readonly PermissionKey DimensionConfigure = new("mdm.dimension.configure");
}

public sealed class MasterDataPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(MasterDataPermissions.PartyView, "MDM-01", "Xem danh mục đối tác", false),
        new(MasterDataPermissions.PartyCreate, "MDM-01", "Tạo đối tác khách hàng/nhà cung cấp", false),
        new(MasterDataPermissions.PartyEdit, "MDM-01", "Sửa thông tin đối tác", false),
        new(MasterDataPermissions.PartyBankView, "MDM-01", "Xem đầy đủ tài khoản ngân hàng đối tác", true),
        new(MasterDataPermissions.PartyBankEdit, "MDM-01", "Thêm/sửa/duyệt tài khoản ngân hàng đối tác (SOD-01)", true),
        new(MasterDataPermissions.PartyMerge, "MDM-08", "Gộp đối tác trùng không mất chứng từ", true),
        new(MasterDataPermissions.ItemView, "MDM-02", "Xem danh mục hàng hóa dịch vụ", false),
        new(MasterDataPermissions.ItemCreate, "MDM-02", "Tạo hàng hóa dịch vụ", false),
        new(MasterDataPermissions.ItemEdit, "MDM-02", "Sửa hàng hóa dịch vụ và tài khoản mặc định", false),
        new(MasterDataPermissions.ItemDeactivate, "MDM-02", "Ngừng kinh doanh hàng hóa dịch vụ", false),
        new(MasterDataPermissions.UomView, "MDM-03", "Xem đơn vị tính và quy đổi", false),
        new(MasterDataPermissions.UomConfigure, "MDM-03", "Cấu hình đơn vị tính và tỷ lệ quy đổi", false),
        new(MasterDataPermissions.FxRateView, "MDM-04", "Xem bảng tỷ giá", false),
        new(MasterDataPermissions.FxRateEdit, "MDM-04", "Nhập/đề xuất tỷ giá", false),
        new(MasterDataPermissions.FxRateImport, "MDM-04", "Import bảng tỷ giá", false),
        new(MasterDataPermissions.FxRateApprove, "MDM-04", "Duyệt tỷ giá hiệu lực", true),
        new(MasterDataPermissions.TermsView, "MDM-05", "Xem điều khoản thanh toán", false),
        new(MasterDataPermissions.TermsConfigure, "MDM-05", "Cấu hình điều khoản thanh toán", false),
        new(MasterDataPermissions.AddressEdit, "MDM-05", "Cập nhật địa chỉ theo đơn vị hành chính", false),
        new(MasterDataPermissions.TaxRegEdit, "MDM-05", "Cập nhật thông tin đăng ký thuế đối tác", true),
        new(MasterDataPermissions.CoaView, "MDM-06", "Xem hệ thống tài khoản và dimension", false),
        new(MasterDataPermissions.CoaCreate, "MDM-06", "Tạo tài khoản kế toán", false),
        new(MasterDataPermissions.CoaEdit, "MDM-06", "Sửa tài khoản kế toán và mapping vai trò", true),
        new(MasterDataPermissions.CoaDeactivate, "MDM-06", "Ngừng sử dụng tài khoản kế toán chưa phát sinh", true),
        new(MasterDataPermissions.DimensionConfigure, "MDM-06", "Cấu hình dimension kế toán", true),
    ];
    public IEnumerable<SodRule> SodRules => [];
}
