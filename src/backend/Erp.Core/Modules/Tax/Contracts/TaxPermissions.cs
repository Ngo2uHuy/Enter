using Erp.Core.Modules.Receivables.Contracts;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Tax.Contracts;

public static class TaxPermissions
{
    public static readonly PermissionKey CodeView = new("tax.code.view");
    public static readonly PermissionKey CodeConfigure = new("tax.code.configure");
    public static readonly PermissionKey CodeApprove = new("tax.code.approve");
    public static readonly PermissionKey RegisterView = new("tax.register.view");
    public static readonly PermissionKey RegisterExport = new("tax.register.export");
    public static readonly PermissionKey RegisterReconcile = new("tax.register.reconcile");
    public static readonly PermissionKey EinvoiceView = new("tax.einvoice.view");
    public static readonly PermissionKey EinvoiceIssue = new("tax.einvoice.issue");
    public static readonly PermissionKey EinvoiceRetry = new("tax.einvoice.retry");
    public static readonly PermissionKey EinvoiceProviderConfigure = new("tax.einvoice.provider.configure");
    public static readonly PermissionKey EinvoiceCertificateManage = new("tax.einvoice.certificate.manage");
    public static readonly PermissionKey EinvoiceAdjust = new("tax.einvoice.adjust");
    public static readonly PermissionKey EinvoiceReplace = new("tax.einvoice.replace");
    public static readonly PermissionKey EinvoiceVoid = new("tax.einvoice.void");
    public static readonly PermissionKey EinvoiceNotifyError = new("tax.einvoice.notify_error");
    public static readonly PermissionKey ReturnView = new("tax.return.view");
    public static readonly PermissionKey ReturnPrepare = new("tax.return.prepare");
    public static readonly PermissionKey ReturnApprove = new("tax.return.approve");
    public static readonly PermissionKey ReturnExport = new("tax.return.export");
    public static readonly PermissionKey ReturnMarkFiled = new("tax.return.mark_filed");
    public static readonly PermissionKey WithholdingView = new("tax.withholding.view");
    public static readonly PermissionKey WithholdingConfigure = new("tax.withholding.configure");
    public static readonly PermissionKey WithholdingCalculate = new("tax.withholding.calculate");
    public static readonly PermissionKey WithholdingPost = new("tax.withholding.post");
    public static readonly PermissionKey CitView = new("tax.cit.view");
    public static readonly PermissionKey CitPrepare = new("tax.cit.prepare");
    public static readonly PermissionKey CitAdjustNondeductible = new("tax.cit.adjust_nondeductible");
    public static readonly PermissionKey CitApprove = new("tax.cit.approve");
    public static readonly PermissionKey ContractorView = new("tax.contractor.view");
    public static readonly PermissionKey ContractorCalculate = new("tax.contractor.calculate");
    public static readonly PermissionKey ContractorApprove = new("tax.contractor.approve");
    public static readonly PermissionKey ContractorPost = new("tax.contractor.post");
    public static readonly PermissionKey ContractorExport = new("tax.contractor.export");
    public static readonly PermissionKey PitCertView = new("tax.pit_cert.view");
    public static readonly PermissionKey PitCertSensitiveView = new("tax.pit_cert.sensitive.view");
    public static readonly PermissionKey PitCertIssue = new("tax.pit_cert.issue");
    public static readonly PermissionKey PitFinalPrepare = new("tax.pit_final.prepare");
    public static readonly PermissionKey PitFinalApprove = new("tax.pit_final.approve");
    public static readonly PermissionKey PitFinalExport = new("tax.pit_final.export");
    public static readonly PermissionKey EinvoiceLifecycleView = new("tax.einvoice_lifecycle.view");
    public static readonly PermissionKey EinvoiceLifecycleRegister = new("tax.einvoice_lifecycle.register");
    public static readonly PermissionKey EinvoiceLifecycleSeriesConfigure = new("tax.einvoice_lifecycle.series.configure");
    public static readonly PermissionKey EinvoiceLifecycleSign = new("tax.einvoice_lifecycle.sign");
    public static readonly PermissionKey EinvoiceLifecycleSubmitSummary = new("tax.einvoice_lifecycle.submit_summary");
    public static readonly PermissionKey EinvoiceLifecycleNotifyError = new("tax.einvoice_lifecycle.notify_error");
}

public sealed class TaxPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(TaxPermissions.CodeView, "TAX-01", "Xem danh mục mã thuế và hiệu lực", false),
        new(TaxPermissions.CodeConfigure, "TAX-01", "Cấu hình mã thuế theo quốc gia và ngày hiệu lực", true),
        new(TaxPermissions.CodeApprove, "TAX-01", "Phê duyệt mã thuế độc lập trước khi áp dụng", true),
        new(TaxPermissions.RegisterView, "TAX-02", "Xem bảng kê thuế GTGT đầu vào/đầu ra", false),
        new(TaxPermissions.RegisterExport, "TAX-02", "Xuất bảng kê thuế GTGT", true),
        new(TaxPermissions.RegisterReconcile, "TAX-02", "Đối chiếu bảng kê thuế với sổ cái", false),
        new(TaxPermissions.EinvoiceView, "TAX-03", "Xem danh sách hóa đơn điện tử", false),
        new(TaxPermissions.EinvoiceIssue, "TAX-03", "Phát hành hóa đơn điện tử qua adapter", true),
        new(TaxPermissions.EinvoiceRetry, "TAX-03", "Đối soát/thử lại trạng thái HĐĐT an toàn", true),
        new(TaxPermissions.EinvoiceProviderConfigure, "TAX-03", "Cấu hình nhà cung cấp HĐĐT", true),
        new(TaxPermissions.EinvoiceCertificateManage, "TAX-03", "Quản lý chứng thư ký HĐĐT", true),
        new(TaxPermissions.EinvoiceAdjust, "TAX-04", "Lập hóa đơn điều chỉnh sai sót (NĐ254/2026)", true),
        new(TaxPermissions.EinvoiceReplace, "TAX-04", "Lập hóa đơn thay thế sai sót (NĐ254/2026)", true),
        new(TaxPermissions.EinvoiceVoid, "TAX-04", "Xử lý vô hiệu theo quy định pack", true),
        new(TaxPermissions.EinvoiceNotifyError, "TAX-04", "Gửi thông báo sai sót Mẫu 04/SS-HĐĐT", true),
        new(TaxPermissions.ReturnView, "TAX-05", "Xem tờ khai thuế và working paper", false),
        new(TaxPermissions.ReturnPrepare, "TAX-05", "Lập tờ khai thuế theo kỳ", false),
        new(TaxPermissions.ReturnApprove, "TAX-05", "Duyệt tờ khai thuế độc lập", true),
        new(TaxPermissions.ReturnExport, "TAX-05", "Xuất XML tờ khai thuế", true),
        new(TaxPermissions.ReturnMarkFiled, "TAX-05", "Ghi nhận số xác nhận đã nộp CQT và khóa", true),
        new(TaxPermissions.WithholdingView, "TAX-06", "Xem thuế khấu trừ/reverse charge/NK", false),
        new(TaxPermissions.WithholdingConfigure, "TAX-06", "Cấu hình quy tắc khấu trừ thuế", true),
        new(TaxPermissions.WithholdingCalculate, "TAX-06", "Tính thuế khấu trừ theo rule hiệu lực", false),
        new(TaxPermissions.WithholdingPost, "TAX-06", "Ghi sổ thuế khấu trừ", true),
        new(TaxPermissions.CitView, "TAX-09", "Xem tờ khai và chi phí không được trừ TNDN", false),
        new(TaxPermissions.CitPrepare, "TAX-09", "Lập tạm tính và quyết toán TNDN", false),
        new(TaxPermissions.CitAdjustNondeductible, "TAX-09", "Điều chỉnh chi phí không được trừ có evidence", true),
        new(TaxPermissions.CitApprove, "TAX-09", "Duyệt quyết toán TNDN độc lập", true),
        new(TaxPermissions.ContractorView, "TAX-10", "Xem hồ sơ thuế nhà thầu nước ngoài", false),
        new(TaxPermissions.ContractorCalculate, "TAX-10", "Tính thuế nhà thầu net/gross", false),
        new(TaxPermissions.ContractorApprove, "TAX-10", "Duyệt thuế nhà thầu độc lập", true),
        new(TaxPermissions.ContractorPost, "TAX-10", "Ghi sổ thuế nhà thầu (PM-094/095)", true),
        new(TaxPermissions.ContractorExport, "TAX-10", "Xuất bảng kê thuế nhà thầu", true),
        new(TaxPermissions.PitCertView, "TAX-11", "Xem chứng từ khấu trừ TNCN (che PII)", false),
        new(TaxPermissions.PitCertSensitiveView, "TAX-11", "Xem đầy đủ MST/CCCD chứng từ TNCN", true),
        new(TaxPermissions.PitCertIssue, "TAX-11", "Phát hành chứng từ khấu trừ TNCN điện tử", true),
        new(TaxPermissions.PitFinalPrepare, "TAX-11", "Lập quyết toán thuế TNCN năm", false),
        new(TaxPermissions.PitFinalApprove, "TAX-11", "Duyệt quyết toán thuế TNCN", true),
        new(TaxPermissions.PitFinalExport, "TAX-11", "Xuất file quyết toán TNCN (step-up)", true),
        new(TaxPermissions.EinvoiceLifecycleView, "TAX-12", "Xem vòng đời và đăng ký HĐĐT VN", false),
        new(TaxPermissions.EinvoiceLifecycleRegister, "TAX-12", "Đăng ký sử dụng HĐĐT với CQT", true),
        new(TaxPermissions.EinvoiceLifecycleSeriesConfigure, "TAX-12", "Cấu hình mẫu số và ký hiệu HĐĐT", true),
        new(TaxPermissions.EinvoiceLifecycleSign, "TAX-12", "Ký số phát hành HĐĐT (step-up)", true),
        new(TaxPermissions.EinvoiceLifecycleSubmitSummary, "TAX-12", "Gửi bảng tổng hợp dữ liệu HĐĐT", true),
        new(TaxPermissions.EinvoiceLifecycleNotifyError, "TAX-12", "Thông báo sai sót vòng đời HĐĐT", true),
    ];

    public IEnumerable<SodRule> SodRules =>
    [
        new("SOD-11", ArPermissions.InvoiceCreate, TaxPermissions.EinvoiceIssue, SodLevel.Warn),
        new("SOD-11", ArPermissions.InvoiceCreate, TaxPermissions.EinvoiceLifecycleSign, SodLevel.Warn),
        new("SOD-11", ArPermissions.InvoiceCreate, TaxPermissions.EinvoiceVoid, SodLevel.Warn),
    ];
}
