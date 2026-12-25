using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Crm.Contracts;

public sealed record LeadDto(Guid Id, string LeadCode, string FullName, string? CompanyName, string? Email, string? Phone,
    string SourceChannel, Guid OwnerUserId, string Status, Guid? ConvertedPartyId, Guid CreatedBy, long Version);

public sealed record ContactDto(Guid Id, Guid PartyId, string FullName, string? Email, string? Phone,
    bool MarketingConsent, string? ConsentProofHash, bool OptOut, long Version);

public sealed record OpportunityDto(Guid Id, string OppCode, Guid PartyId, string Title, string Stage,
    string ProbabilityPct, string ExpectedAmount, string CurrencyCode, DateOnly ExpectedCloseDate,
    Guid OwnerUserId, Guid? ApprovedBy, string? CloseReason, Guid CreatedBy, long Version);

public sealed record ActivityDto(Guid Id, string SubjectType, Guid SubjectId, string ActivityType, string Title,
    DateTimeOffset DueAt, string Timezone, Guid OwnerUserId, Guid? DelegateUserId, string Status, long Version);

public static class CrmPermissions
{
    public static readonly PermissionKey LeadView = new("crm.lead.view");
    public static readonly PermissionKey LeadCreate = new("crm.lead.create");
    public static readonly PermissionKey LeadEdit = new("crm.lead.edit");
    public static readonly PermissionKey LeadAssign = new("crm.lead.assign");
    public static readonly PermissionKey LeadConvert = new("crm.lead.convert");
    public static readonly PermissionKey LeadImport = new("crm.lead.import");
    public static readonly PermissionKey LeadExport = new("crm.lead.export");
    public static readonly PermissionKey AccountView = new("crm.account.view");
    public static readonly PermissionKey AccountCreate = new("crm.account.create");
    public static readonly PermissionKey AccountEdit = new("crm.account.edit");
    public static readonly PermissionKey ContactView = new("crm.contact.view");
    public static readonly PermissionKey ContactEdit = new("crm.contact.edit");
    public static readonly PermissionKey ConsentEdit = new("crm.consent.edit");
    public static readonly PermissionKey OpportunityView = new("crm.opportunity.view");
    public static readonly PermissionKey OpportunityCreate = new("crm.opportunity.create");
    public static readonly PermissionKey OpportunityEdit = new("crm.opportunity.edit");
    public static readonly PermissionKey OpportunityAdvance = new("crm.opportunity.advance");
    public static readonly PermissionKey OpportunityClose = new("crm.opportunity.close");
    public static readonly PermissionKey ActivityView = new("crm.activity.view");
    public static readonly PermissionKey ActivityCreate = new("crm.activity.create");
    public static readonly PermissionKey ActivityEdit = new("crm.activity.edit");
}

public sealed class CrmPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(CrmPermissions.LeadView, "CRM-01", "Xem khách hàng tiềm năng (lead)", false),
        new(CrmPermissions.LeadCreate, "CRM-01", "Tạo lead", false),
        new(CrmPermissions.LeadEdit, "CRM-01", "Sửa lead", false),
        new(CrmPermissions.LeadAssign, "CRM-01", "Phân công owner cho lead", false),
        new(CrmPermissions.LeadConvert, "CRM-01", "Chuyển đổi lead sang đối tác (chống trùng)", false),
        new(CrmPermissions.LeadImport, "CRM-01", "Nhập danh sách lead", true),
        new(CrmPermissions.LeadExport, "CRM-01", "Xuất danh sách lead (PII)", true),
        new(CrmPermissions.AccountView, "CRM-02", "Xem tài khoản khách hàng CRM", false),
        new(CrmPermissions.AccountCreate, "CRM-02", "Tạo tài khoản khách hàng CRM", false),
        new(CrmPermissions.AccountEdit, "CRM-02", "Sửa tài khoản khách hàng CRM", false),
        new(CrmPermissions.ContactView, "CRM-02", "Xem người liên hệ", false),
        new(CrmPermissions.ContactEdit, "CRM-02", "Sửa người liên hệ", false),
        new(CrmPermissions.ConsentEdit, "CRM-02", "Cập nhật đồng ý tiếp thị / opt-out (GRC-09)", true),
        new(CrmPermissions.OpportunityView, "CRM-03", "Xem cơ hội bán hàng", false),
        new(CrmPermissions.OpportunityCreate, "CRM-03", "Tạo cơ hội bán hàng", false),
        new(CrmPermissions.OpportunityEdit, "CRM-03", "Sửa cơ hội bán hàng", false),
        new(CrmPermissions.OpportunityAdvance, "CRM-03", "Chuyển giai đoạn cơ hội theo policy", false),
        new(CrmPermissions.OpportunityClose, "CRM-03", "Đóng cơ hội bán hàng (won/lost)", true),
        new(CrmPermissions.ActivityView, "CRM-04", "Xem hoạt động và lịch hẹn CRM", false),
        new(CrmPermissions.ActivityCreate, "CRM-04", "Tạo hoạt động và lịch hẹn CRM", false),
        new(CrmPermissions.ActivityEdit, "CRM-04", "Sửa / hoàn tất hoạt động CRM", false),
    ];
    public IEnumerable<SodRule> SodRules => [];
}
