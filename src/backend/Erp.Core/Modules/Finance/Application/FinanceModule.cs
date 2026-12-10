using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Configuration;

namespace Erp.Core.Modules.Finance.Application;

/// <summary>Đăng ký permission + SoD grant-time của Finance vào registry (deny-by-default).</summary>
[Capability("FIN-01")]
[Capability("FIN-02")]
[Capability("FIN-03")]
[Capability("FIN-06")]
[Capability("FIN-07")]
public sealed class FinancePermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions { get; } =
    [
        new(FinancePermissions.LedgerView, "FIN-01", "Xem danh mục sổ cái", false),
        new(FinancePermissions.LedgerConfigure, "FIN-01", "Cấu hình sổ cái và dimension", true),
        new(FinancePermissions.AccountView, "FIN-01", "Xem tài khoản kế toán trong sổ cái", false),
        new(FinancePermissions.PeriodView, "FIN-02", "Xem lịch tài chính và trạng thái kỳ kế toán", false),
        new(FinancePermissions.PeriodSoftClose, "FIN-02", "Đóng tạm kỳ kế toán (soft-close)", true),
        new(FinancePermissions.PeriodHardClose, "FIN-02", "Khóa cứng kỳ kế toán (hard-close)", true),
        new(FinancePermissions.PeriodReopenRequest, "FIN-02", "Đề nghị mở lại kỳ đã khóa", true),
        new(FinancePermissions.JournalView, "FIN-03", "Xem journal", false),
        new(FinancePermissions.JournalCreate, "FIN-03", "Tạo journal tay (draft)", false),
        new(FinancePermissions.JournalEdit, "FIN-03", "Sửa journal draft", false),
        new(FinancePermissions.JournalSubmit, "FIN-03", "Gửi duyệt journal", false),
        new(FinancePermissions.JournalApprove, "FIN-03", "Duyệt/từ chối journal", true),
        new(FinancePermissions.JournalPost, "FIN-03", "Ghi sổ journal", true),
        new(FinancePermissions.JournalCancel, "FIN-03", "Hủy journal chưa post", false),
        new(FinancePermissions.JournalReverse, "FIN-06", "Đề xuất đảo journal", true),
        new(FinancePermissions.JournalCorrect, "FIN-06", "Điều chỉnh journal", true),
        new(FinancePermissions.PeriodReopen, "FIN-02", "Mở lại kỳ", true),
        new(FinancePermissions.PeriodAdjustInSoftClose, "FIN-02", "Post điều chỉnh trong kỳ soft-close", true),
        new(FinancePermissions.ReportView, "FIN-07", "Xem báo cáo tài chính", false),
        new(FinancePermissions.ReportExport, "FIN-07", "Xuất báo cáo tài chính", true),
        new(FinancePermissions.ReportDrilldown, "FIN-07", "Drill-down báo cáo", false),
        new(FinancePermissions.PostingView, "FIN-04", "Xem cấu hình ghi sổ tự động", false),
        new(FinancePermissions.PostingMappingConfigure, "FIN-04", "Cấu hình quy tắc ánh xạ ghi sổ", true),
        new(FinancePermissions.PostingMappingApprove, "FIN-04", "Duyệt quy tắc ghi sổ độc lập", true),
        new(FinancePermissions.PostingRetry, "FIN-04", "Chạy lại ghi sổ tự động", true),
        new(FinancePermissions.RecurringView, "FIN-05", "Xem mẫu bút toán định kỳ", false),
        new(FinancePermissions.RecurringCreate, "FIN-05", "Tạo mẫu bút toán định kỳ", false),
        new(FinancePermissions.RecurringEdit, "FIN-05", "Sửa mẫu bút toán định kỳ", false),
        new(FinancePermissions.RecurringApprove, "FIN-05", "Duyệt mẫu bút toán định kỳ", true),
        new(FinancePermissions.RecurringRun, "FIN-05", "Thực thi lịch bút toán định kỳ", true),
        new(FinancePermissions.RecurringSuspend, "FIN-05", "Tạm dừng mẫu bút toán định kỳ", true),
        new(FinancePermissions.CashflowView, "FIN-08", "Xem báo cáo lưu chuyển tiền tệ", false),
        new(FinancePermissions.CashflowConfigure, "FIN-08", "Cấu hình phương pháp LCTT", true),
        new(FinancePermissions.CashflowExport, "FIN-08", "Xuất báo cáo lưu chuyển tiền tệ", true),
        new(FinancePermissions.FxRevalView, "FIN-09", "Xem lịch sử đánh giá lại tỷ giá", false),
        new(FinancePermissions.FxRevalRun, "FIN-09", "Chạy tính thử đánh giá lại FX", false),
        new(FinancePermissions.FxRevalPost, "FIN-09", "Ghi sổ đánh giá lại tỷ giá", true),
        new(FinancePermissions.FxRevalReverse, "FIN-09", "Đảo bút toán đánh giá lại FX", true),
        new(FinancePermissions.StatutoryView, "FIN-17", "Xem BCTC mẫu VN", false),
        new(FinancePermissions.StatutoryGenerate, "FIN-17", "Tổng hợp bản chụp BCTC mẫu VN", false),
        new(FinancePermissions.StatutoryApprove, "FIN-17", "Phê duyệt BCTC mẫu VN độc lập", true),
        new(FinancePermissions.StatutoryExport, "FIN-17", "Xuất XML BCTC mẫu VN", true),
        new(FinancePermissions.StatutoryPrint, "FIN-17", "In BCTC mẫu VN", false),
        new(FinancePermissions.ClosingEntryPreview, "FIN-18", "Xem trước kết chuyển 911/421", false),
        new(FinancePermissions.ClosingEntryPost, "FIN-18", "Ghi sổ kết chuyển cuối kỳ/năm", true),
        new(FinancePermissions.ClosingEntryReverse, "FIN-18", "Đảo bút toán kết chuyển", true),
        new(FinancePermissions.BranchLedgerView, "FIN-19", "Xem sổ chi nhánh phụ thuộc", false),
        new(FinancePermissions.BranchLedgerPost, "FIN-19", "Ghi sổ giao dịch nội bộ 136/336", true),
        new(FinancePermissions.InterbranchReconcile, "FIN-19", "Đối chiếu công nợ nội bộ 136/336", false),
        new(FinancePermissions.InterbranchApprove, "FIN-19", "Duyệt đối chiếu 136/336", true),
        new(FinancePermissions.TranslationView, "FIN-20", "Xem báo cáo quy đổi sang VND", false),
        new(FinancePermissions.TranslationConfigure, "FIN-20", "Cấu hình quy đổi BCTC sang VND", true),
        new(FinancePermissions.TranslationRun, "FIN-20", "Chạy quy đổi BCTC sang VND", false),
        new(FinancePermissions.TranslationPost, "FIN-20", "Phê duyệt quy đổi BCTC sang VND", true),
        new(FinancePermissions.ProvisionView, "FIN-21", "Xem trích lập dự phòng", false),
        new(FinancePermissions.ProvisionCalculate, "FIN-21", "Tính đề xuất dự phòng", false),
        new(FinancePermissions.ProvisionApprove, "FIN-21", "Duyệt trích lập dự phòng", true),
        new(FinancePermissions.ProvisionPost, "FIN-21", "Ghi sổ trích lập dự phòng", true),
        new(FinancePermissions.ProvisionReverse, "FIN-21", "Hoàn nhập dự phòng", true),
    ];

    public IEnumerable<SodRule> SodRules { get; } =
    [
        new("SOD-04", FinancePermissions.JournalApprove, FinancePermissions.JournalPost, SodLevel.Block),
        new("SOD-10", FinancePermissions.PeriodReopen, FinancePermissions.JournalPost, SodLevel.Block),
    ];
}

