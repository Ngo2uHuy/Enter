using System.Text.Json;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Ids;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.BuildingBlocks.Traceability;
using Erp.Core.Modules.Payables.Contracts;
using Erp.Core.Platform.Audit;
using Erp.Core.Platform.Authorization;
using Erp.Core.Platform.Idempotency;
using Erp.Core.Platform.Transactions;

namespace Erp.Core.Modules.Payables.Application;

[Capability("AP-10")]
public sealed class ApInboundInvoiceService(ITransactionRunner transactions, IApStore store,
    IPermissionService permissions, IExecutionScopeAccessor scopes, IIdGenerator ids, IAuditWriter audit, IdempotencyCompletion idempotency)
{
    public Task<IReadOnlyList<InboundInvoiceDto>> ListAsync(int limit, CancellationToken ct)
        => transactions.ReadAsync(async c => { RequireCompany(); await permissions.RequireAsync(ApPermissions.InboundInvoiceView, c).ConfigureAwait(false); return await store.ListInboundInvoicesAsync(Math.Clamp(limit, 1, 100), c).ConfigureAwait(false); }, ct);

    public Task<InboundInvoiceDto> VerifyAsync(string mst, string ser, string no, DateOnly date, string grossText, string vatText, string payMethod, string mstStatus, string ruleVer, string portal, CancellationToken cancellationToken)
    {
        var taxId = Text(mst, "sellerTaxId", 32); var s = Text(ser, "invoiceSeries", 32); var n = Text(no, "invoiceNumber", 32);
        if (!DecimalText.TryParse(grossText, 8, 20, out var gross) || gross < 0m || !DecimalText.TryParse(vatText, 8, 20, out var vat) || vat < 0m) throw Invalid("totalGross", "Invalid.");
        if (payMethod is not ("cash" or "bank_transfer" or "offset" or "mixed")) throw Invalid("paymentMethod", "Invalid.");
        return transactions.ExecuteAsync(async ct =>
        {
            RequireCompany();
            await permissions.RequireAsync(ApPermissions.InboundInvoiceVerify, ct).ConfigureAwait(false);
            var prior = payMethod == "cash" ? await store.SumSameSellerSameDayCashGrossAsync(taxId, date, ct).ConfigureAwait(false) : 0m;
            var status = ApComplianceRules.EvaluateInboundDeductibility(mstStatus, payMethod, prior + gross);
            var dto = new InboundInvoiceDto(ids.NewId(), taxId, s, n, date, DecimalText.Format(gross), DecimalText.Format(vat), payMethod, mstStatus.Trim(), status, Text(ruleVer, "ruleVersion", 64), Text(portal, "sourcePortal", 64), null, 1);
            await store.InsertInboundInvoiceAsync(dto, gross, vat, ct).ConfigureAwait(false);
            await audit.WriteAsync(new AuditEntry("ap.inbound.verified", "ap.inbound", dto.Id, "AP-10", status, After: JsonSerializer.SerializeToElement(dto)), ct).ConfigureAwait(false);
            await idempotency.CompleteAsync(new(201, "ap.inbound", dto.Id, 1, null, null, null, null), ct).ConfigureAwait(false);
            return dto;
        }, cancellationToken);
    }

    private void RequireCompany() { if (scopes.Current.Kind != ScopeKind.Company || scopes.Current.Company is null) throw new ErpException(PlatformErrors.Forbidden("ap.company_scope")); _ = scopes.Current.RequiredTenant; }
    private static string Text(string? v, string f, int max) => string.IsNullOrWhiteSpace(v) || v.Trim().Length > max ? throw Invalid(f, $"1..{max}.") : v.Trim();
    private static ErpException Invalid(string f, string m) => new(PlatformErrors.InvalidField(f, "ap.input.invalid", m));
}
