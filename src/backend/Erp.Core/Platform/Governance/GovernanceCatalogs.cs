namespace Erp.Core.Platform.Governance;

public static class GovernanceCatalogs
{
    public static readonly IReadOnlyList<FieldMaskingRule> DefaultFieldPolicies =
    [
        new("hr.salary.amount", "salary", "full", "pay.insurance.sensitive.view", true, 1, "Baseline IAM-05"),
        new("party.bank.account_number", "bank_account", "last4", "mdm.party.bank.view", true, 1, "Baseline IAM-05"),
        new("cas.account.number", "bank_account", "last4", "cas.account.view", true, 1, "Baseline IAM-05"),
        new("person.national_id", "national_id", "last4", "tax.pit_cert.sensitive.view", true, 1, "Baseline IAM-05"),
        new("person.personal_tax_id", "tax_id", "last4", "tax.pit_cert.sensitive.view", true, 1, "Baseline IAM-05"),
    ];

    public static readonly IReadOnlyList<SodRuleDefinition> BaselineSodRules =
    [
        new("SOD-01", "block", true, "block", true, "mdm.party.bank.edit + cas.payment.release", "NCC giả hoặc đổi TK rồi tự chi", "GD duyệt đổi bank NCC + đối chiếu độc lập", 1),
        new("SOD-02", "warn", false, "warn", true, "ar.invoice.post + ar.receipt.allocate", "Che giấu thu tiền (lapping)", "Đối chiếu sao kê hằng tuần bởi người độc lập", 1),
        new("SOD-03", "block", true, "block", true, "submit + approve (cùng chứng từ)", "Tự duyệt chứng từ từ ngưỡng N0", "Người duyệt độc lập (D1: N0 = 0)", 1),
        new("SOD-04", "block", true, "block", true, "approve + post (chứng từ tài chính)", "Tự duyệt và tự ghi sổ", "Tách người duyệt (KTT/GD) và người ghi sổ", 1),
        new("SOD-05", "block", true, "block", true, "iam.grant.assign + dùng quyền nhạy cảm tự cấp", "Tự cấp quyền và sử dụng", "Chặn tự gán; review quyền định kỳ", 1),
        new("SOD-06", "block", true, "block", true, "cas.payment.release + cas.recon.match", "Chi tiền rồi che giấu bằng đối chiếu", "Tách thủ quỹ và kế toán đối chiếu", 1),
        new("SOD-07", "block", true, "block", true, "inv.adjustment.create + inv.adjustment.approve", "Điều chỉnh tồn giấu thất thoát", "Tách thủ kho và kế toán kho/KTT", 1),
        new("SOD-08", "block", true, "block", true, "hr.employee.create + pay.insurance.approve", "Nhân viên ma trên bảng lương", "Đối chiếu nhân sự và tài khoản nhận lương", 1),
        new("SOD-09", "block", true, "block", true, "pur.order.create + pur.order.approve + pur.receipt.post", "Thông đồng mua – nhận – thanh toán", "Tách mua hàng, duyệt PO và nhận kho", 1),
        new("SOD-10", "block", true, "block", true, "fin.period.reopen + fin.journal.post", "Mở khóa kỳ rồi tự sửa số liệu", "GD duyệt reopen + step-up MFA", 1),
        new("SOD-11", "warn", false, "warn", true, "tax.einvoice.issue/void + ar.invoice.create", "Phát hành/hủy hóa đơn khống", "Báo cáo hóa đơn hủy/điều chỉnh hằng tuần", 1),
        new("SOD-12", "block", true, "block", true, "cfg.change.submit + cfg.change.approve", "Tự thay đổi cấu hình kiểm soát", "Người duyệt độc lập + step-up", 1),
        new("SOD-13", "block", true, "block", true, "cfg.secret.reveal + đọc dữ liệu tenant", "Lấy bí mật/khóa và đọc dữ liệu", "Break-glass có đồng ý tenant và thời hạn", 1),
        new("SOD-14", "warn", false, "warn", true, "iam.grant.assign + fin.journal.post/cas.payment.release", "Admin kỹ thuật thao tác tài chính", "Tách tài khoản admin và nghiệp vụ", 1),
        new("SOD-15", "block", true, "block", true, "iam.grant.assign + iam.grant.approve_sensitive", "ADM leo thang tự duyệt gán quyền nhạy cảm", "Người thứ hai độc lập duyệt gán quyền", 1),
        new("SOD-16", "warn", false, "warn", true, "mdm.party.create + ap.invoice.post/cas.payment.create", "Tạo NCC giả rồi ghi nợ/đề nghị chi", "Rà soát NCC mới có hóa đơn trong 30 ngày", 1),
    ];

    public static bool IsHardBlock(string ruleId)
        => BaselineSodRules.FirstOrDefault(r => r.RuleId == ruleId)?.HardBlockLocked ?? true;
}
