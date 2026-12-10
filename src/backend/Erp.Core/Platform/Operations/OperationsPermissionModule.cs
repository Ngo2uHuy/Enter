using Erp.Core.Platform.Authorization;

namespace Erp.Core.Platform.Operations;

public sealed class OperationsPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(OperationsPermissions.PrivacyConsentView, "GRC-09", "Xem hồ sơ đồng ý xử lý dữ liệu cá nhân", false),
        new(OperationsPermissions.PrivacyConsentConfigure, "GRC-09", "Cấu hình/ghi nhận consent có bằng chứng", true),
        new(OperationsPermissions.PrivacyDsrView, "GRC-09", "Xem yêu cầu của chủ thể dữ liệu (DSR)", false),
        new(OperationsPermissions.PrivacyDsrCreate, "GRC-09", "Tạo yêu cầu DSR có SLA", false),
        new(OperationsPermissions.PrivacyDsrProcess, "GRC-09", "Xử lý yêu cầu DSR giữ lịch sử kế toán bắt buộc", true),
        new(OperationsPermissions.PrivacyDsrApprove, "GRC-09", "Phê duyệt yêu cầu DSR độc lập", true),
        new(OperationsPermissions.PrivacyBreachRecord, "GRC-09", "Ghi nhận sự cố vi phạm dữ liệu cá nhân", true),
        new(OperationsPermissions.PrivacyBreachNotify, "GRC-09", "Phê duyệt và gửi thông báo vi phạm dữ liệu", true),
        new(OperationsPermissions.PrivacyDpaView, "GRC-09", "Xem hợp đồng xử lý dữ liệu (DPA)", false),
        new(OperationsPermissions.ImportView, "INT-01", "Xem lịch sử import/export dữ liệu", false),
        new(OperationsPermissions.ImportDryRun, "INT-01", "Chạy kiểm tra thử (dry-run) file import", false),
        new(OperationsPermissions.ImportCommit, "INT-01", "Ghi nhận commit lô import đã hợp lệ", true),
        new(OperationsPermissions.ExportRun, "INT-01", "Chạy xuất dữ liệu theo quyền thực thể", true),
        new(OperationsPermissions.TemplateConfigure, "INT-01", "Cấu hình mẫu import/export", true),
        new(OperationsPermissions.OutboxView, "INT-04", "Xem trạng thái hàng đợi outbox sự kiện", false),
        new(OperationsPermissions.OutboxRetry, "INT-04", "Thử lại bản ghi outbox an toàn theo event ID", true),
        new(OperationsPermissions.DeployView, "OPS-01", "Xem lịch sử phát hành và schema cell", false),
        new(OperationsPermissions.DeployExecute, "OPS-01", "Thực thi phát hành theo quy trình duyệt", true),
        new(OperationsPermissions.MigrationApprove, "OPS-01", "Phê duyệt migration độc lập", true),
        new(OperationsPermissions.ObservabilityView, "OPS-02", "Xem chỉ số sức khỏe và observability", false),
        new(OperationsPermissions.AlertConfigure, "OPS-02", "Cấu hình quy tắc cảnh báo vận hành", true),
        new(OperationsPermissions.AuditLogView, "OPS-02", "Xem nhật ký kiểm toán tenant", false),
        new(OperationsPermissions.AuditLogExport, "OPS-02", "Xuất nhật ký kiểm toán tenant (có audit)", true),
        new(OperationsPermissions.BackupView, "OPS-03", "Xem trạng thái sao lưu và PITR", false),
        new(OperationsPermissions.RestoreRequest, "OPS-03", "Đề xuất khôi phục dữ liệu PITR", true),
        new(OperationsPermissions.RestoreApprove, "OPS-03", "Phê duyệt khôi phục dữ liệu độc lập", true),
        new(OperationsPermissions.RestoreExecute, "OPS-03", "Thực thi khôi phục dữ liệu tách người đề xuất", true),
        new(OperationsPermissions.KeysManage, "OPS-03", "Quản lý khóa mã hóa nền tảng", true),
        new(OperationsPermissions.QuotaView, "OPS-04", "Xem hạn mức và rate limit tenant", false),
        new(OperationsPermissions.QuotaConfigure, "OPS-04", "Cấu hình hạn mức sử dụng tenant", true),
        new(OperationsPermissions.RateLimitConfigure, "OPS-04", "Cấu hình rate limit và backpressure", true),
        new(OperationsPermissions.JobView, "OPS-05", "Xem danh sách tác vụ nền và DLQ", false),
        new(OperationsPermissions.JobRetry, "OPS-05", "Chạy lại tác vụ nền idempotent", true),
        new(OperationsPermissions.JobCancel, "OPS-05", "Hủy tác vụ nền đang chờ", true),
        new(OperationsPermissions.FailoverRequest, "OPS-06", "Đề xuất diễn tập/chuyển đổi dự phòng HA/DR", true),
        new(OperationsPermissions.FailoverApprove, "OPS-06", "Phê duyệt chuyển đổi dự phòng độc lập", true),
        new(OperationsPermissions.FailoverExecute, "OPS-06", "Thực thi chuyển đổi dự phòng có fencing", true),
        new(OperationsPermissions.SecurityScanView, "OPS-08", "Xem kết quả quét bảo mật SAST/SCA/secret", false),
        new(OperationsPermissions.SbomView, "OPS-08", "Xem SBOM và danh mục license", false),
        new(OperationsPermissions.SecurityExceptionApprove, "OPS-08", "Duyệt ngoại lệ bảo mật có thời hạn", true),
        new(OperationsPermissions.WorkspaceView, "UXD-03", "Xem không gian việc cần làm theo quyền", false),
        new(OperationsPermissions.WorkspaceConfigure, "UXD-03", "Cấu hình bố cục không gian làm việc", false),
        new(OperationsPermissions.OnboardingView, "UXD-12", "Xem danh sách thiết lập ban đầu theo vai trò", false),
        new(OperationsPermissions.OnboardingConfigure, "UXD-12", "Cấu hình checklist thiết lập ban đầu", true),
    ];

    public IEnumerable<SodRule> SodRules => [];
}
