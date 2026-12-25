using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.Crm.Application;
using Erp.Core.Modules.Crm.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.Crm;

public sealed class CrmStore(ErpDbContext db, IExecutionScopeAccessor scopes) : ICrmStore
{
    public async Task<IReadOnlyList<LeadDto>> ListLeadsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,lead_code,full_name,company_name,email,phone,source_channel,owner_user_id,status,converted_party_id,created_by,row_version FROM crm.lead WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadLead, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<LeadDto?> GetLeadAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,lead_code,full_name,company_name,email,phone,source_channel,owner_user_id,status,converted_party_id,created_by,row_version FROM crm.lead WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadLead, ct, C(new SqlParam("id", id)));
    public Task<bool> HasActiveLeadWithEmailAsync(string email, Guid? excludeId, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT EXISTS(SELECT 1 FROM crm.lead WHERE tenant_id=@tenant AND company_id=@company AND lower(email)=lower(@mail) AND status IN ('new','qualified') AND (@ex::uuid IS NULL OR id<>@ex))",
            r => r.GetBoolean(0), ct, C(new SqlParam("mail", email), SqlParam.Uuid("ex", excludeId)));
    public Task InsertLeadAsync(LeadDto l, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO crm.lead (tenant_id,company_id,id,lead_code,full_name,company_name,email,phone,source_channel,owner_user_id,status,created_by) VALUES (@tenant,@company,@id,@code,@name,@comp,@mail,@phone,@src,@owner,@st,@by)",
            ct, C(new SqlParam("id", l.Id), new SqlParam("code", l.LeadCode), new SqlParam("name", l.FullName), SqlParam.Text("comp", l.CompanyName), SqlParam.Text("mail", l.Email), SqlParam.Text("phone", l.Phone), new SqlParam("src", l.SourceChannel), new SqlParam("owner", l.OwnerUserId), new SqlParam("st", l.Status), new SqlParam("by", l.CreatedBy)));
    public async Task UpdateLeadAsync(LeadDto l, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE crm.lead SET status=@st,converted_party_id=@pid,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", l.Id), new SqlParam("ver", l.Version), new SqlParam("st", l.Status), SqlParam.Uuid("pid", l.ConvertedPartyId))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ContactDto>> ListContactsAsync(Guid? partyId, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,party_id,full_name,email,phone,marketing_consent,consent_proof_hash,opt_out,row_version FROM crm.contact WHERE tenant_id=@tenant AND company_id=@company AND (@pid::uuid IS NULL OR party_id=@pid) ORDER BY updated_at DESC LIMIT @lim",
            ReadContact, ct, C(SqlParam.Uuid("pid", partyId), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<ContactDto?> GetContactAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,party_id,full_name,email,phone,marketing_consent,consent_proof_hash,opt_out,row_version FROM crm.contact WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadContact, ct, C(new SqlParam("id", id)));
    public Task InsertContactAsync(ContactDto c, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO crm.contact (tenant_id,company_id,id,party_id,full_name,email,phone,marketing_consent,consent_proof_hash,opt_out) VALUES (@tenant,@company,@id,@pid,@name,@mail,@phone,@mc,@hash,@opt)",
            ct, C(new SqlParam("id", c.Id), new SqlParam("pid", c.PartyId), new SqlParam("name", c.FullName), SqlParam.Text("mail", c.Email), SqlParam.Text("phone", c.Phone), new SqlParam("mc", c.MarketingConsent), SqlParam.Text("hash", c.ConsentProofHash), new SqlParam("opt", c.OptOut)));
    public async Task UpdateContactAsync(ContactDto c, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE crm.contact SET marketing_consent=@mc,consent_proof_hash=@hash,opt_out=@opt,updated_at=now(),row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", c.Id), new SqlParam("ver", c.Version), new SqlParam("mc", c.MarketingConsent), SqlParam.Text("hash", c.ConsentProofHash), new SqlParam("opt", c.OptOut))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<OpportunityDto>> ListOpportunitiesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,opp_code,party_id,title,stage,probability_pct,expected_amount,currency_code,expected_close_date,owner_user_id,approved_by,close_reason,created_by,row_version FROM crm.opportunity WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadOpp, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<OpportunityDto?> GetOpportunityAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,opp_code,party_id,title,stage,probability_pct,expected_amount,currency_code,expected_close_date,owner_user_id,approved_by,close_reason,created_by,row_version FROM crm.opportunity WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadOpp, ct, C(new SqlParam("id", id)));
    public Task InsertOpportunityAsync(OpportunityDto o, decimal prob, decimal amt, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO crm.opportunity (tenant_id,company_id,id,opp_code,party_id,title,stage,probability_pct,expected_amount,currency_code,expected_close_date,owner_user_id,created_by) VALUES (@tenant,@company,@id,@code,@pid,@title,@st,@prob,@amt,@cur,@dt,@owner,@by)",
            ct, C(new SqlParam("id", o.Id), new SqlParam("code", o.OppCode), new SqlParam("pid", o.PartyId), new SqlParam("title", o.Title), new SqlParam("st", o.Stage), new SqlParam("prob", prob), new SqlParam("amt", amt), new SqlParam("cur", o.CurrencyCode), new SqlParam("dt", o.ExpectedCloseDate, NpgsqlDbType.Date), new SqlParam("owner", o.OwnerUserId), new SqlParam("by", o.CreatedBy)));
    public async Task UpdateOpportunityAsync(OpportunityDto o, decimal prob, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE crm.opportunity SET stage=@st,probability_pct=@prob,close_reason=@cr,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", o.Id), new SqlParam("ver", o.Version), new SqlParam("st", o.Stage), new SqlParam("prob", prob), SqlParam.Text("cr", o.CloseReason))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<ActivityDto>> ListActivitiesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,subject_type,subject_id,activity_type,title,due_at,timezone,owner_user_id,delegate_user_id,status,row_version FROM crm.activity WHERE tenant_id=@tenant AND company_id=@company ORDER BY due_at ASC LIMIT @lim",
            ReadAct, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertActivityAsync(ActivityDto a, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO crm.activity (tenant_id,company_id,id,subject_type,subject_id,activity_type,title,due_at,timezone,owner_user_id,delegate_user_id,status) VALUES (@tenant,@company,@id,@st,@sid,@at,@title,@due,@tz,@owner,@del,@status)",
            ct, C(new SqlParam("id", a.Id), new SqlParam("st", a.SubjectType), new SqlParam("sid", a.SubjectId), new SqlParam("at", a.ActivityType), new SqlParam("title", a.Title), new SqlParam("due", a.DueAt), new SqlParam("tz", a.Timezone), new SqlParam("owner", a.OwnerUserId), SqlParam.Uuid("del", a.DelegateUserId), new SqlParam("status", a.Status)));

    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
    private static LeadDto ReadLead(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5), r.GetString(6), r.GetGuid(7), r.GetString(8), r.GetNullableGuid(9), r.GetGuid(10), r.GetInt64(11));
    private static ContactDto ReadContact(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.IsDBNull(3) ? null : r.GetString(3), r.IsDBNull(4) ? null : r.GetString(4), r.GetBoolean(5), r.IsDBNull(6) ? null : r.GetString(6), r.GetBoolean(7), r.GetInt64(8));
    private static OpportunityDto ReadOpp(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), r.GetString(7), r.GetFieldValue<DateOnly>(8), r.GetGuid(9), r.GetNullableGuid(10), r.IsDBNull(11) ? null : r.GetString(11), r.GetGuid(12), r.GetInt64(13));
    private static ActivityDto ReadAct(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), r.GetString(4), r.GetFieldValue<DateTimeOffset>(5), r.GetString(6), r.GetGuid(7), r.GetNullableGuid(8), r.GetString(9), r.GetInt64(10));
}

public static class CrmInfrastructureModule
{
    public static IServiceCollection AddCrmModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, CrmPermissionModule>();
        services.AddScoped<ICrmStore, CrmStore>();
        services.AddScoped<CrmService>();
        return services;
    }
}
