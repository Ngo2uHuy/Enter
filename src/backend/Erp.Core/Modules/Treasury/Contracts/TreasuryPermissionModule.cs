using Erp.Core.Modules.Finance.Contracts;
using Erp.Core.Modules.MasterData.Contracts;
using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Treasury.Contracts;

public sealed class TreasuryPermissionModule : IPermissionModule
{
    public IEnumerable<PermissionDefinition> Permissions =>
    [
        new(TreasuryPermissions.AccountView, "CAS-01", "Xem tài khoản tiền mặt và ngân hàng", false),
        new(TreasuryPermissions.AccountCreate, "CAS-01", "Tạo tài khoản tiền/ngân hàng", true),
        new(TreasuryPermissions.AccountEdit, "CAS-01", "Sửa tài khoản ngân hàng", true),
        new(TreasuryPermissions.AccountClose, "CAS-01", "Đóng tài khoản tiền/ngân hàng", true),
        new(TreasuryPermissions.SignerConfigure, "CAS-01", "Cấu hình người ký ủy quyền tài khoản", true),
        new(TreasuryPermissions.AccountBalanceView, "CAS-01", "Xem số dư tài khoản tiền", true),
        new(TreasuryPermissions.PaymentView, "CAS-02", "Xem đề nghị chi và lệnh chi tiền", false),
        new(TreasuryPermissions.PaymentCreate, "CAS-02", "Tạo đề nghị chi tiền", false),
        new(TreasuryPermissions.PaymentSubmit, "CAS-02", "Gửi duyệt đề nghị chi tiền", false),
        new(TreasuryPermissions.PaymentApprove, "CAS-02", "Duyệt đề nghị chi tiền", true),
        new(TreasuryPermissions.PaymentRelease, "CAS-02", "Thực hiện chi/release tiền (thủ quỹ)", true),
        new(TreasuryPermissions.PaymentReverse, "CAS-02", "Đảo chứng từ thu chi tiền", true),
        new(TreasuryPermissions.ReceiptView, "CAS-02", "Xem phiếu thu quỹ", false),
        new(TreasuryPermissions.ReceiptCreate, "CAS-02", "Tạo phiếu thu quỹ", false),
        new(TreasuryPermissions.ReceiptPost, "CAS-02", "Ghi sổ phiếu thu quỹ", true),
        new(TreasuryPermissions.PaymentExportBankFile, "CAS-06", "Xuất file thanh toán ngân hàng (step-up)", true),
        new(TreasuryPermissions.TransferView, "CAS-03", "Xem chuyển tiền nội bộ", false),
        new(TreasuryPermissions.TransferCreate, "CAS-03", "Tạo lệnh chuyển tiền nội bộ", false),
        new(TreasuryPermissions.TransferApprove, "CAS-03", "Duyệt chuyển tiền nội bộ", true),
        new(TreasuryPermissions.TransferPost, "CAS-03", "Ghi sổ chuyển tiền qua 113", true),
        new(TreasuryPermissions.StatementView, "CAS-04", "Xem sao kê ngân hàng", false),
        new(TreasuryPermissions.StatementImport, "CAS-04", "Nhập sao kê ngân hàng chống trùng", true),
        new(TreasuryPermissions.StatementDelete, "CAS-04", "Xóa sao kê chưa đối chiếu (audit)", true),
        new(TreasuryPermissions.ReconView, "CAS-05", "Xem đối chiếu ngân hàng", false),
        new(TreasuryPermissions.ReconMatch, "CAS-05", "Khớp dòng sao kê và sổ cái", true),
        new(TreasuryPermissions.ReconUnmatch, "CAS-05", "Gỡ khớp đối chiếu ngân hàng", true),
        new(TreasuryPermissions.ReconApprove, "CAS-05", "Duyệt đối chiếu ngân hàng", true),
        new(TreasuryPermissions.ReconPostAdjustment, "CAS-05", "Ghi sổ chênh lệch đối chiếu", true),
        new(TreasuryPermissions.LoanView, "CAS-11", "Xem hợp đồng vay và lịch trả nợ", false),
        new(TreasuryPermissions.LoanCreate, "CAS-11", "Tạo hợp đồng vay ngân hàng", true),
        new(TreasuryPermissions.LoanEdit, "CAS-11", "Sửa hợp đồng vay chưa duyệt", true),
        new(TreasuryPermissions.LoanApprove, "CAS-11", "Duyệt hợp đồng vay ngân hàng", true),
        new(TreasuryPermissions.LoanPost, "CAS-11", "Ghi sổ giải ngân/dồn tích lãi/trả nợ", true),
        new(TreasuryPermissions.LoanScheduleConfigure, "CAS-11", "Cấu hình lịch trả gốc lãi", true),
    ];

    public IEnumerable<SodRule> SodRules =>
    [
        new("SOD-01", MasterDataPermissions.PartyBankEdit, TreasuryPermissions.PaymentRelease, SodLevel.Block),
        new("SOD-06", TreasuryPermissions.PaymentRelease, TreasuryPermissions.ReconMatch, SodLevel.Block),
        new("SOD-06", TreasuryPermissions.PaymentRelease, FinancePermissions.JournalPost, SodLevel.Block),
    ];
}
