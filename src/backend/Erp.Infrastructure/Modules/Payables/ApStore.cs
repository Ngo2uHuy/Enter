using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Payables.Application;
using Erp.Core.Modules.Payables.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Payables;

public sealed partial class ApStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IApStore
{
    private const string InvSel = "SELECT id, ledger_id, party_id, supplier_invoice_no, invoice_date, due_date, currency_code, exchange_rate, subtotal_amount, tax_amount, total_amount, open_amount, match_status, is_held, hold_reason, state, journal_id, created_by, approved_by, row_version FROM payables.supplier_invoice WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<SupplierInvoiceDto>> ListInvoicesAsync(Guid? partyId, int limit, CancellationToken ct)
        => await db.QueryAsync(InvSel + "AND (@pid::uuid IS NULL OR party_id = @pid) ORDER BY invoice_date DESC LIMIT @lim", ReadInv, ct, C(SqlParam.Uuid("pid", partyId), new SqlParam("lim", limit))).ConfigureAwait(false);
    public async Task<SupplierInvoiceDto?> GetInvoiceAsync(Guid id, CancellationToken ct)
    {
        var invoice = await db.QuerySingleOrDefaultAsync(InvSel + "AND id = @id", ReadInv, ct, C(new SqlParam("id", id))).ConfigureAwait(false);
        if (invoice is null) return null;
        return invoice with { Lines = await ListInvoiceLinesAsync(id, ct).ConfigureAwait(false), MatchReady = await IsInvoiceMatchReadyAsync(id, ct).ConfigureAwait(false) };
    }
    public Task InsertInvoiceAsync(SupplierInvoiceDto i, decimal sub, decimal tax, decimal tot, decimal rate, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO payables.supplier_invoice (tenant_id, company_id, id, ledger_id, party_id, supplier_invoice_no, invoice_date, due_date, currency_code, exchange_rate, subtotal_amount, tax_amount, total_amount, open_amount, match_status, is_held, hold_reason, state, created_by, lines_sealed) VALUES (@tenant, @company, @id, @lid, @pid, @no, @dt, @dd, @cur, @rt, @sub, @tax, @tot, @tot, @ms, @h, @hr, 'draft', @by, false)",
            ct, C(new SqlParam("id", i.Id), new SqlParam("lid", i.LedgerId), new SqlParam("pid", i.PartyId), new SqlParam("no", i.SupplierInvoiceNo), new SqlParam("dt", i.InvoiceDate, NpgsqlDbType.Date), new SqlParam("dd", i.DueDate, NpgsqlDbType.Date), new SqlParam("cur", i.CurrencyCode), new SqlParam("rt", rate), new SqlParam("sub", sub), new SqlParam("tax", tax), new SqlParam("tot", tot), new SqlParam("ms", i.MatchStatus), new SqlParam("h", i.IsHeld), SqlParam.Text("hr", i.HoldReason), new SqlParam("by", i.CreatedBy)));
    public async Task UpdateInvoiceAsync(SupplierInvoiceDto i, decimal openAmount, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE payables.supplier_invoice SET match_status = @ms, is_held = @h, hold_reason = @hr, state = @st, journal_id = @jid, approved_by = COALESCE(@ab, approved_by), open_amount = @oa, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", i.Id), new SqlParam("ver", i.Version), new SqlParam("ms", i.MatchStatus), new SqlParam("h", i.IsHeld), SqlParam.Text("hr", i.HoldReason), new SqlParam("st", i.State), SqlParam.Uuid("jid", i.JournalId), SqlParam.Uuid("ab", i.ApprovedBy), new SqlParam("oa", openAmount))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static SupplierInvoiceDto ReadInv(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.GetString(3), r.GetFieldValue<DateOnly>(4), r.GetFieldValue<DateOnly>(5), r.GetString(6), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), DecimalText.Format(r.GetDecimal(11)), r.GetString(12), r.GetBoolean(13), r.IsDBNull(14) ? null : r.GetString(14), r.GetString(15), r.GetNullableGuid(16), r.GetGuid(17), r.GetNullableGuid(18), r.GetInt64(19));
}

public static class PayablesInfrastructureModule
{
    public static IServiceCollection AddPayablesModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, ApPermissionModule>();
        services.AddScoped<IApStore, ApStore>();
        services.AddScoped<ApInvoiceService>();
        services.AddScoped<ApAdvanceService>();
        services.AddScoped<ApInboundInvoiceService>();
        return services;
    }
}
