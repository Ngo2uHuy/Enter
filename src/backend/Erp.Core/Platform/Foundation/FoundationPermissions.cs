using Erp.Core.Platform.Authorization;

namespace Erp.Core.Platform.Foundation;

public static class FoundationPermissions
{
    public static readonly PermissionKey TenantCreate = new("fnd.tenant.create");
    public static readonly PermissionKey TenantView = new("fnd.tenant.view");
    public static readonly PermissionKey TenantSuspend = new("fnd.tenant.suspend");
    public static readonly PermissionKey LegalEntityView = new("fnd.legal_entity.view");
    public static readonly PermissionKey LegalEntityCreate = new("fnd.legal_entity.create");
    public static readonly PermissionKey LegalEntityEdit = new("fnd.legal_entity.edit");
    public static readonly PermissionKey LegalEntityConfigure = new("fnd.legal_entity.configure");
    public static readonly PermissionKey OrgUnitView = new("fnd.org_unit.view");
    public static readonly PermissionKey OrgUnitCreate = new("fnd.org_unit.create");
    public static readonly PermissionKey OrgUnitEdit = new("fnd.org_unit.edit");
    public static readonly PermissionKey WarehouseView = new("fnd.warehouse.view");
    public static readonly PermissionKey WarehouseCreate = new("fnd.warehouse.create");
    public static readonly PermissionKey WarehouseEdit = new("fnd.warehouse.edit");
    public static readonly PermissionKey MembershipView = new("fnd.membership.view");
    public static readonly PermissionKey ContextSwitch = new("fnd.context.switch");
    public static readonly PermissionKey EntitlementView = new("fnd.entitlement.view");
    public static readonly PermissionKey EntitlementConfigure = new("fnd.entitlement.configure");
}

public sealed class FoundationPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(FoundationPermissions.TenantCreate, "FND-01", "Khởi tạo tenant mới (platform operator)", true),
        new(FoundationPermissions.TenantView, "FND-01", "Xem thông tin tenant và trạng thái onboarding", false),
        new(FoundationPermissions.TenantSuspend, "FND-01", "Tạm ngưng tenant (platform operator)", true),
        new(FoundationPermissions.LegalEntityView, "FND-02", "Xem danh sách tập đoàn và pháp nhân", false),
        new(FoundationPermissions.LegalEntityCreate, "FND-02", "Khai báo tập đoàn và pháp nhân mới", true),
        new(FoundationPermissions.LegalEntityEdit, "FND-02", "Đề xuất sửa thông tin pháp nhân", true),
        new(FoundationPermissions.LegalEntityConfigure, "FND-02", "Duyệt thay đổi nhạy cảm và cấu hình pháp nhân", true),
        new(FoundationPermissions.OrgUnitView, "FND-03", "Xem cây đơn vị tổ chức", false),
        new(FoundationPermissions.OrgUnitCreate, "FND-03", "Tạo chi nhánh, phòng ban, trung tâm chi phí", false),
        new(FoundationPermissions.OrgUnitEdit, "FND-03", "Sửa đơn vị tổ chức và ngày hiệu lực", false),
        new(FoundationPermissions.WarehouseView, "FND-04", "Xem danh sách kho và vị trí kho", false),
        new(FoundationPermissions.WarehouseCreate, "FND-04", "Tạo kho và vị trí kho", false),
        new(FoundationPermissions.WarehouseEdit, "FND-04", "Sửa cấu hình kho", false),
        new(FoundationPermissions.MembershipView, "FND-05", "Xem danh sách thành viên công ty", false),
        new(FoundationPermissions.ContextSwitch, "FND-05", "Chuyển ngữ cảnh công ty trong phiên", false),
        new(FoundationPermissions.EntitlementView, "FND-06", "Xem hạn mức gói dịch vụ và mức sử dụng", false),
        new(FoundationPermissions.EntitlementConfigure, "FND-06", "Cấu hình hạn mức gói dịch vụ (platform operator)", true),
    ];
    public IEnumerable<SodRule> SodRules => [];
}
