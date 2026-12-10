using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Receivables.Application;
using Erp.Core.Modules.Receivables.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Receivables;

public sealed partial class ArStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IArStore
{
    private const string InvSel = "SELECT id, ledger_id, party_id, invoice_number, invoice_date, due_date, currency_code, exchange_rate, subtotal_amount, tax_amount, total_amount, open_amount, state, journal_id, created_by, approved_by, row_version FROM receivables.customer_invoice WHERE tenant_id = @tenant AND company_id = @company ";

    public async Task<IReadOnlyList<CustomerInvoiceDto>> ListInvoicesAsync(Guid? partyId, int limit, CancellationToken ct)
        => await db.QueryAsync(InvSel + "AND (@pid::uuid IS NULL OR party_id = @pid) ORDER BY invoice_date DESC LIMIT @lim", ReadInv, ct, C(SqlParam.Uuid("pid", partyId), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CustomerInvoiceDto?> GetInvoiceAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync(InvSel + "AND id = @id", ReadInv, ct, C(new SqlParam("id", id)));
    public Task InsertInvoiceAsync(CustomerInvoiceDto i, decimal sub, decimal tax, decimal tot, decimal rate, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO receivables.customer_invoice (tenant_id, company_id, id, ledger_id, party_id, invoice_number, invoice_date, due_date, currency_code, exchange_rate, subtotal_amount, tax_amount, total_amount, open_amount, state, created_by) VALUES (@tenant, @company, @id, @lid, @pid, @no, @dt, @dd, @cur, @rt, @sub, @tax, @tot, @tot, 'draft', @by)",
            ct, C(new SqlParam("id", i.Id), new SqlParam("lid", i.LedgerId), new SqlParam("pid", i.PartyId), SqlParam.Text("no", i.InvoiceNumber), new SqlParam("dt", i.InvoiceDate, NpgsqlDbType.Date), new SqlParam("dd", i.DueDate, NpgsqlDbType.Date), new SqlParam("cur", i.CurrencyCode), new SqlParam("rt", rate), new SqlParam("sub", sub), new SqlParam("tax", tax), new SqlParam("tot", tot), new SqlParam("by", i.CreatedBy)));
    public async Task UpdateInvoiceAsync(CustomerInvoiceDto i, decimal openAmount, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE receivables.customer_invoice SET state = @st, invoice_number = @no, journal_id = @jid, open_amount = @oa, row_version = row_version + 1 WHERE tenant_id = @tenant AND company_id = @company AND id = @id AND row_version = @ver", ct, C(new SqlParam("id", i.Id), new SqlParam("ver", i.Version), new SqlParam("st", i.State), SqlParam.Text("no", i.InvoiceNumber), SqlParam.Uuid("jid", i.JournalId), new SqlParam("oa", openAmount))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private SqlParam[] C(params SqlParam[] extra) => [new SqlParam("tenant", scopes.Current.RequiredTenant.Value), new SqlParam("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static CustomerInvoiceDto ReadInv(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetGuid(2), r.IsDBNull(3) ? null : r.GetString(3), r.GetFieldValue<DateOnly>(4), r.GetFieldValue<DateOnly>(5), r.GetString(6), DecimalText.Format(r.GetDecimal(7)), DecimalText.Format(r.GetDecimal(8)), DecimalText.Format(r.GetDecimal(9)), DecimalText.Format(r.GetDecimal(10)), DecimalText.Format(r.GetDecimal(11)), r.GetString(12), r.GetNullableGuid(13), r.GetGuid(14), r.GetNullableGuid(15), r.GetInt64(16));
}

public static class ReceivablesInfrastructureModule
{
    public static IServiceCollection AddReceivablesModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, ArPermissionModule>();
        services.AddScoped<IArStore, ArStore>();
        services.AddScoped<ArService>();
        services.AddScoped<ArNotesAndAgingService>();
        return services;
    }
}
