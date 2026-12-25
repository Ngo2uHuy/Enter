using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Finance.Contracts;
using Erp.Infrastructure.Persistence;

namespace Erp.Infrastructure.Modules.Finance;

/// <summary>PM-027 authoritative accounting for PUR-06 purchase returns: reverses GRNI and inventory proportionally to the source receipt.</summary>
public sealed class PurchaseReturnAccounting(ErpDbContext db, IExecutionScopeAccessor scopes, IPostingService posting) : IPurchaseReturnAccounting
{
    public async Task<PurchaseReturnPostingPlan> PreparePurchaseReturnAsync(Guid receiptId, decimal returnQty, DateOnly postingDate, CancellationToken ct)
    {
        if (receiptId == Guid.Empty || returnQty <= 0m)
            throw Conflict("pur.return.invalid_value", "Valid receipt and positive return quantity are required.");

        var ledgers = await db.QueryAsync("""
            SELECT l.id, l.functional_currency, fc.minor_unit, c.accounting_regime
            FROM finance.ledger l
            JOIN platform.company c ON c.tenant_id = l.tenant_id AND c.id = l.company_id
            JOIN platform.currency fc ON fc.code = l.functional_currency
            WHERE l.tenant_id = @tenant AND l.company_id = @company AND l.state = 'active' AND l.ledger_type = 'primary'
                AND c.state = 'active' AND fc.active AND l.functional_scale = fc.minor_unit
                AND l.functional_currency = c.functional_currency AND l.accounting_standard = c.accounting_regime
            ORDER BY l.id LIMIT 2 FOR SHARE OF l, c, fc
            """, r => new Ledger(r.GetGuid(0), r.GetString(1), checked((int)r.GetInt64(2)), r.GetString(3)), ct, C()).ConfigureAwait(false);
        if (ledgers.Count != 1)
            throw Conflict("pur.return.ledger_unresolved", "Exactly one active primary ledger matching company regime/currency is required.");
        var ledger = ledgers[0];
        if (ledger.Regime == "TT58")
            throw Conflict("LEGAL_BINDING_NOT_APPROVED", "TT58 statutory binding has not been verified.");

        var period = await posting.LockPeriodAsync(ledger.Id, postingDate, ct).ConfigureAwait(false);
        var subledgers = await db.QueryAsync("""
            SELECT subledger, state FROM finance.fiscal_period_subledger
            WHERE tenant_id = @tenant AND company_id = @company AND fiscal_period_id = @period AND subledger IN ('AP', 'INV')
            ORDER BY subledger FOR SHARE
            """, r => (Kind: r.GetString(0), State: r.GetString(1)), ct, C(new SqlParam("period", period.FiscalPeriodId))).ConfigureAwait(false);
        if (subledgers.Count != 2 || subledgers.Any(s => s.State != "open"))
            throw Conflict("pur.return.subledger_closed", "AP and INV fiscal subledger periods must both be open.");

        var receipt = await db.QuerySingleOrDefaultAsync("""
            SELECT quantity, functional_amount, grni_account_id, inventory_account_id, unit_cost
            FROM purchasing.goods_receipt
            WHERE tenant_id = @tenant AND company_id = @company AND id = @rid AND status = 'posted'
            FOR SHARE
            """, r => new ReceiptBasis(r.GetDecimal(0), r.IsDBNull(1) ? null : r.GetDecimal(1), r.GetNullableGuid(2), r.GetNullableGuid(3), r.GetDecimal(4)),
            ct, C(new SqlParam("rid", receiptId))).ConfigureAwait(false)
            ?? throw Conflict("pur.return.receipt_not_found", "Posted goods receipt is required for purchase return.");

        if (receipt.BaseQuantity <= 0m || receipt.GrniAccountId is null || receipt.InventoryAccountId is null)
            throw Conflict("ACCOUNT_MAPPING_MISSING", "Source receipt lacks GRNI/inventory account lineage for PM-027 return.");

        var baseFunc = receipt.FunctionalAmount ?? RoundingPolicy.Default.Round(RoundingPolicy.Multiply(receipt.BaseQuantity, receipt.UnitCost, "unitCost"), ledger.Scale);
        var returnFunc = RoundingPolicy.Default.Round(RoundingPolicy.Divide(RoundingPolicy.Multiply(baseFunc, returnQty, "returnQty"), receipt.BaseQuantity, "baseQuantity"), ledger.Scale);
        if (returnFunc <= 0m)
            throw Conflict("pur.return.zero_value", "A positive return value is required for PM-027.");

        var unitCost = RoundingPolicy.Default.Round(RoundingPolicy.Divide(returnFunc, returnQty, "returnQty"), 8);
        PostingLine[] lines =
        [
            new(receipt.GrniAccountId.Value, [], returnFunc, 0m, "PM-027 GRNI reversal"),
            new(receipt.InventoryAccountId.Value, [], 0m, returnFunc, "PM-027 inventory credit"),
        ];

        return new PurchaseReturnPostingPlan(ledger.Id, ledger.Currency, ledger.Scale, returnFunc, unitCost,
            $"{ledger.Regime}/PM-027/receipt:{receiptId:D}", lines);
    }

    private SqlParam[] C(params SqlParam[] parameters) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. parameters];
    private static ErpException Conflict(string code, string message) => new(new ErpError(code, ErrorKind.Conflict, message));
    private sealed record Ledger(Guid Id, string Currency, int Scale, string Regime);
    private sealed record ReceiptBasis(decimal BaseQuantity, decimal? FunctionalAmount, Guid? GrniAccountId, Guid? InventoryAccountId, decimal UnitCost);
}
