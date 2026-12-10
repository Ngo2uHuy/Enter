using Erp.Core.Platform.Authorization;

namespace Erp.Core.Modules.Treasury.Contracts;

public static class TreasuryPermissions
{
    public static readonly PermissionKey AccountView = new("cas.account.view");
    public static readonly PermissionKey AccountCreate = new("cas.account.create");
    public static readonly PermissionKey AccountEdit = new("cas.account.edit");
    public static readonly PermissionKey AccountClose = new("cas.account.close");
    public static readonly PermissionKey SignerConfigure = new("cas.signer.configure");
    public static readonly PermissionKey AccountBalanceView = new("cas.account.balance.view");
    public static readonly PermissionKey PaymentView = new("cas.payment.view");
    public static readonly PermissionKey PaymentCreate = new("cas.payment.create");
    public static readonly PermissionKey PaymentSubmit = new("cas.payment.submit");
    public static readonly PermissionKey PaymentApprove = new("cas.payment.approve");
    public static readonly PermissionKey PaymentRelease = new("cas.payment.release");
    public static readonly PermissionKey PaymentReverse = new("cas.payment.reverse");
    public static readonly PermissionKey ReceiptView = new("cas.receipt.view");
    public static readonly PermissionKey ReceiptCreate = new("cas.receipt.create");
    public static readonly PermissionKey ReceiptPost = new("cas.receipt.post");
    public static readonly PermissionKey PaymentExportBankFile = new("cas.payment.export_bank_file");
    public static readonly PermissionKey TransferView = new("cas.transfer.view");
    public static readonly PermissionKey TransferCreate = new("cas.transfer.create");
    public static readonly PermissionKey TransferApprove = new("cas.transfer.approve");
    public static readonly PermissionKey TransferPost = new("cas.transfer.post");
    public static readonly PermissionKey StatementView = new("cas.statement.view");
    public static readonly PermissionKey StatementImport = new("cas.statement.import");
    public static readonly PermissionKey StatementDelete = new("cas.statement.delete");
    public static readonly PermissionKey ReconView = new("cas.recon.view");
    public static readonly PermissionKey ReconMatch = new("cas.recon.match");
    public static readonly PermissionKey ReconUnmatch = new("cas.recon.unmatch");
    public static readonly PermissionKey ReconApprove = new("cas.recon.approve");
    public static readonly PermissionKey ReconPostAdjustment = new("cas.recon.post_adjustment");
    public static readonly PermissionKey LoanView = new("cas.loan.view");
    public static readonly PermissionKey LoanCreate = new("cas.loan.create");
    public static readonly PermissionKey LoanEdit = new("cas.loan.edit");
    public static readonly PermissionKey LoanApprove = new("cas.loan.approve");
    public static readonly PermissionKey LoanPost = new("cas.loan.post");
    public static readonly PermissionKey LoanScheduleConfigure = new("cas.loan.schedule.configure");
}
