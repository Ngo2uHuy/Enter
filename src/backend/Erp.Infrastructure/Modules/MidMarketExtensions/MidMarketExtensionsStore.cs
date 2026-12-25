using System.Data.Common;
using Erp.BuildingBlocks.Errors;
using Erp.BuildingBlocks.Numerics;
using Erp.BuildingBlocks.Scope;
using Erp.Core.Modules.MidMarketExtensions.Application;
using Erp.Core.Modules.MidMarketExtensions.Contracts;
using Erp.Core.Platform.Authorization;
using Erp.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using NpgsqlTypes;

namespace Erp.Infrastructure.Modules.MidMarketExtensions;

public sealed class MidMarketExtensionsStore(ErpDbContext db, IExecutionScopeAccessor scopes) : IMidMarketExtensionsStore
{
    public async Task<IReadOnlyList<ConfigOverrideDto>> ListConfigOverridesAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,scope_level,scope_ref_id,config_key,value_json::text,source_version,effective_from,status,row_version FROM extensions.config_override WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            r => new ConfigOverrideDto(r.GetGuid(0), r.GetString(1), r.GetGuid(2), r.GetString(3), r.GetString(4), r.GetInt32(5), DateOnly.FromDateTime(r.GetDateTime(6)), r.GetString(7), r.GetInt64(8)), ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertConfigOverrideAsync(ConfigOverrideDto d, Guid createdBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO extensions.config_override (tenant_id,company_id,id,scope_level,scope_ref_id,config_key,value_json,source_version,effective_from,status,created_by) VALUES (@tenant,@company,@id,@sl,@sr,@k,@vj::jsonb,@sv,@ef,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sl", d.ScopeLevel), new SqlParam("sr", d.ScopeRefId), new SqlParam("k", d.ConfigKey), new SqlParam("vj", d.ValueJson), new SqlParam("sv", d.SourceVersion), new SqlParam("ef", d.EffectiveFrom, NpgsqlDbType.Date), new SqlParam("st", d.Status), new SqlParam("by", createdBy)));

    public async Task<IReadOnlyList<CustomFieldDefDto>> ListCustomFieldsAsync(string? entityType, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,entity_type,stable_field_id,data_type,is_indexed,is_pii,is_required,rule_expression,status,row_version FROM extensions.custom_field_def WHERE tenant_id=@tenant AND company_id=@company AND (@et::text IS NULL OR entity_type=@et) ORDER BY created_at DESC LIMIT @lim",
            r => new CustomFieldDefDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetBoolean(4), r.GetBoolean(5), r.GetBoolean(6), r.IsDBNull(7) ? null : r.GetString(7), r.GetString(8), r.GetInt64(9)), ct, C(SqlParam.Text("et", entityType), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<int> CountIndexedFieldsAsync(string entityType, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT count(*)::int FROM extensions.custom_field_def WHERE tenant_id=@tenant AND company_id=@company AND entity_type=@et AND is_indexed=true AND status='active'", r => r.GetInt32(0), ct, C(new SqlParam("et", entityType)));
    public Task InsertCustomFieldAsync(CustomFieldDefDto d, Guid createdBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO extensions.custom_field_def (tenant_id,company_id,id,entity_type,stable_field_id,data_type,is_indexed,is_pii,is_required,rule_expression,status,created_by) VALUES (@tenant,@company,@id,@et,@sf,@dt,@ix,@pii,@req,@re,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("et", d.EntityType), new SqlParam("sf", d.StableFieldId), new SqlParam("dt", d.DataType), new SqlParam("ix", d.IsIndexed), new SqlParam("pii", d.IsPii), new SqlParam("req", d.IsRequired), SqlParam.Text("re", d.RuleExpression), new SqlParam("st", d.Status), new SqlParam("by", createdBy)));

    public async Task<IReadOnlyList<FeatureFlagDto>> ListFeatureFlagsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,flag_key,rollout_percent,kill_switch,cohort_seed,cache_version,row_version FROM extensions.feature_flag WHERE tenant_id=@tenant ORDER BY flag_key LIMIT @lim",
            r => new FeatureFlagDto(r.GetGuid(0), r.GetString(1), r.GetInt32(2), r.GetBoolean(3), r.GetString(4), r.GetInt64(5), r.GetInt64(6)), ct, T(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task UpsertFeatureFlagAsync(FeatureFlagDto d, Guid updatedBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO extensions.feature_flag (tenant_id,id,flag_key,rollout_percent,kill_switch,cohort_seed,cache_version,updated_by) VALUES (@tenant,@id,@fk,@rp,@ks,@cs,1,@by) ON CONFLICT (tenant_id,flag_key) DO UPDATE SET rollout_percent=EXCLUDED.rollout_percent,kill_switch=EXCLUDED.kill_switch,cohort_seed=EXCLUDED.cohort_seed,cache_version=extensions.feature_flag.cache_version+1,updated_by=EXCLUDED.updated_by,row_version=extensions.feature_flag.row_version+1",
            ct, T(new SqlParam("id", d.Id), new SqlParam("fk", d.FlagKey), new SqlParam("rp", d.RolloutPercent), new SqlParam("ks", d.KillSwitch), new SqlParam("cs", d.CohortSeed), new SqlParam("by", updatedBy)));

    public async Task<IReadOnlyList<WebhookEndpointDto>> ListWebhooksAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,endpoint_code,target_url,event_topics,signing_secret_ref,replay_window_seconds,status,row_version FROM extensions.webhook_endpoint WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            r => new WebhookEndpointDto(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetInt32(5), r.GetString(6), r.GetInt64(7)), ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task InsertWebhookAsync(WebhookEndpointDto d, Guid createdBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO extensions.webhook_endpoint (tenant_id,company_id,id,endpoint_code,target_url,event_topics,signing_secret_ref,replay_window_seconds,status,created_by) VALUES (@tenant,@company,@id,@ec,@url,@top,@sec,@rw,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ec", d.EndpointCode), new SqlParam("url", d.TargetUrl), new SqlParam("top", d.EventTopics), new SqlParam("sec", d.SigningSecretRef), new SqlParam("rw", d.ReplayWindowSeconds), new SqlParam("st", d.Status), new SqlParam("by", createdBy)));

    public Task<OcrDraftDto?> GetOcrDraftAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,source_document_id,document_kind,extracted_amount,extracted_tax,currency_code,provenance_hash,status,verified_by,created_by,row_version FROM extensions.ocr_draft WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            r => new OcrDraftDto(r.GetGuid(0), r.GetGuid(1), r.GetString(2), DecimalText.Format(r.GetDecimal(3)), DecimalText.Format(r.GetDecimal(4)), r.GetString(5), r.GetString(6), r.GetString(7), r.IsDBNull(8) ? null : r.GetGuid(8), r.GetGuid(9), r.GetInt64(10)), ct, C(new SqlParam("id", id)));
    public Task InsertOcrDraftAsync(OcrDraftDto d, decimal amt, decimal tax, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO extensions.ocr_draft (tenant_id,company_id,id,source_document_id,document_kind,extracted_amount,extracted_tax,currency_code,provenance_hash,status,created_by) VALUES (@tenant,@company,@id,@sd,@dk,@am,@tx,@cc,@ph,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("sd", d.SourceDocumentId), new SqlParam("dk", d.DocumentKind), new SqlParam("am", amt, NpgsqlDbType.Numeric), new SqlParam("tx", tax, NpgsqlDbType.Numeric), new SqlParam("cc", d.CurrencyCode), new SqlParam("ph", d.ProvenanceHash), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateOcrDraftAsync(OcrDraftDto d, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE extensions.ocr_draft SET status=@st,verified_by=@vb,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("st", d.Status), SqlParam.Uuid("vb", d.VerifiedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<BlanketContractDto>> ListBlanketContractsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,contract_no,direction,party_id,currency_code,committed_amount,released_amount,valid_from,valid_to,status,created_by,approved_by,row_version FROM sales.blanket_contract WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadBlanket, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<BlanketContractDto?> GetBlanketContractAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,contract_no,direction,party_id,currency_code,committed_amount,released_amount,valid_from,valid_to,status,created_by,approved_by,row_version FROM sales.blanket_contract WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadBlanket, ct, C(new SqlParam("id", id)));
    public Task InsertBlanketContractAsync(BlanketContractDto d, decimal committed, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO sales.blanket_contract (tenant_id,company_id,id,contract_no,direction,party_id,currency_code,committed_amount,released_amount,valid_from,valid_to,status,created_by) VALUES (@tenant,@company,@id,@cn,@dir,@pid,@cc,@ca,0,@vf,@vt,@st,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("cn", d.ContractNo), new SqlParam("dir", d.Direction), new SqlParam("pid", d.PartyId), new SqlParam("cc", d.CurrencyCode), new SqlParam("ca", committed, NpgsqlDbType.Numeric), new SqlParam("vf", d.ValidFrom, NpgsqlDbType.Date), new SqlParam("vt", d.ValidTo, NpgsqlDbType.Date), new SqlParam("st", d.Status), new SqlParam("by", d.CreatedBy)));
    public async Task UpdateBlanketContractAsync(BlanketContractDto d, decimal released, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE sales.blanket_contract SET released_amount=@ra,status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("ra", released, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    public async Task<IReadOnlyList<LotSerialControlDto>> ListLotsAsync(int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,item_id,lot_or_serial_no,tracking_kind,ownership_type,quality_status,standard_cost,expiry_date,row_version FROM inventory.lot_serial_control WHERE tenant_id=@tenant AND company_id=@company ORDER BY created_at DESC LIMIT @lim",
            ReadLot, ct, C(new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<LotSerialControlDto?> GetLotAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,item_id,lot_or_serial_no,tracking_kind,ownership_type,quality_status,standard_cost,expiry_date,row_version FROM inventory.lot_serial_control WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadLot, ct, C(new SqlParam("id", id)));
    public Task InsertLotAsync(LotSerialControlDto d, decimal stdCost, Guid createdBy, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO inventory.lot_serial_control (tenant_id,company_id,id,item_id,lot_or_serial_no,tracking_kind,ownership_type,quality_status,standard_cost,expiry_date,created_by) VALUES (@tenant,@company,@id,@iid,@ls,@tk,@ot,@qs,@sc,@ed,@by)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("iid", d.ItemId), new SqlParam("ls", d.LotOrSerialNo), new SqlParam("tk", d.TrackingKind), new SqlParam("ot", d.OwnershipType), new SqlParam("qs", d.QualityStatus), new SqlParam("sc", stdCost, NpgsqlDbType.Numeric), d.ExpiryDate is null ? new SqlParam("ed", null, NpgsqlDbType.Date) : new SqlParam("ed", d.ExpiryDate.Value, NpgsqlDbType.Date), new SqlParam("by", createdBy)));

    public async Task<IReadOnlyList<CloseAllocationControlDto>> ListCloseControlsAsync(string? periodYm, int limit, CancellationToken ct)
        => await db.QueryAsync("SELECT id,record_kind,code,period_ym,source_amount,allocated_amount,status,owner_user_id,approved_by,row_version FROM finance.close_allocation_control WHERE tenant_id=@tenant AND company_id=@company AND (@ym::text IS NULL OR period_ym=@ym) ORDER BY created_at DESC LIMIT @lim",
            ReadClose, ct, C(SqlParam.Text("ym", periodYm), new SqlParam("lim", limit))).ConfigureAwait(false);
    public Task<CloseAllocationControlDto?> GetCloseControlAsync(Guid id, CancellationToken ct)
        => db.QuerySingleOrDefaultAsync("SELECT id,record_kind,code,period_ym,source_amount,allocated_amount,status,owner_user_id,approved_by,row_version FROM finance.close_allocation_control WHERE tenant_id=@tenant AND company_id=@company AND id=@id",
            ReadClose, ct, C(new SqlParam("id", id)));
    public Task InsertCloseControlAsync(CloseAllocationControlDto d, decimal src, decimal alloc, CancellationToken ct)
        => db.ExecuteAsync("INSERT INTO finance.close_allocation_control (tenant_id,company_id,id,record_kind,code,period_ym,source_amount,allocated_amount,status,owner_user_id) VALUES (@tenant,@company,@id,@rk,@cd,@ym,@sa,@aa,@st,@ow)",
            ct, C(new SqlParam("id", d.Id), new SqlParam("rk", d.RecordKind), new SqlParam("cd", d.Code), new SqlParam("ym", d.PeriodYm), new SqlParam("sa", src, NpgsqlDbType.Numeric), new SqlParam("aa", alloc, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), new SqlParam("ow", d.OwnerUserId)));
    public async Task UpdateCloseControlAsync(CloseAllocationControlDto d, decimal alloc, CancellationToken ct)
    {
        var n = await db.ExecuteAsync("UPDATE finance.close_allocation_control SET allocated_amount=@aa,status=@st,approved_by=@ab,row_version=row_version+1 WHERE tenant_id=@tenant AND company_id=@company AND id=@id AND row_version=@ver",
            ct, C(new SqlParam("id", d.Id), new SqlParam("ver", d.Version), new SqlParam("aa", alloc, NpgsqlDbType.Numeric), new SqlParam("st", d.Status), SqlParam.Uuid("ab", d.ApprovedBy))).ConfigureAwait(false);
        if (n != 1) throw new ErpException(PlatformErrors.VersionMismatch());
    }

    private static BlanketContractDto ReadBlanket(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetGuid(3), r.GetString(4), DecimalText.Format(r.GetDecimal(5)), DecimalText.Format(r.GetDecimal(6)), DateOnly.FromDateTime(r.GetDateTime(7)), DateOnly.FromDateTime(r.GetDateTime(8)), r.GetString(9), r.GetGuid(10), r.IsDBNull(11) ? null : r.GetGuid(11), r.GetInt64(12));
    private static LotSerialControlDto ReadLot(DbDataReader r) => new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), DecimalText.Format(r.GetDecimal(6)), r.IsDBNull(7) ? null : DateOnly.FromDateTime(r.GetDateTime(7)), r.GetInt64(8));
    private static CloseAllocationControlDto ReadClose(DbDataReader r) => new(r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetString(3), DecimalText.Format(r.GetDecimal(4)), DecimalText.Format(r.GetDecimal(5)), r.GetString(6), r.GetGuid(7), r.IsDBNull(8) ? null : r.GetGuid(8), r.GetInt64(9));
    private SqlParam[] C(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), new("company", scopes.Current.RequiredCompany.Value), .. extra];
    private SqlParam[] T(params SqlParam[] extra) => [new("tenant", scopes.Current.RequiredTenant.Value), .. extra];
}

public static class MidMarketExtensionsInfrastructureModule
{
    public static IServiceCollection AddMidMarketExtensionsModule(this IServiceCollection services)
    {
        services.AddSingleton<IPermissionModule, MidMarketPermissionModule>();
        services.AddScoped<IMidMarketExtensionsStore, MidMarketExtensionsStore>();
        services.AddScoped<MidMarketExtensionsService>();
        return services;
    }
}
