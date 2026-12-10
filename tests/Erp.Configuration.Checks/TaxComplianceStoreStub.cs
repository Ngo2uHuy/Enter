using Erp.Core.Modules.Tax.Application;

namespace Erp.Core.Modules.Tax.Contracts;

internal sealed class TaxComplianceStoreStub : ITaxComplianceStore
{
    private readonly List<VatFactDto> _vat = [];
    private readonly Dictionary<Guid, EinvoiceSeriesDto> _ser = [];
    private readonly Dictionary<Guid, EinvoiceDocumentDto> _doc = [];
    private readonly Dictionary<Guid, EinvoiceCorrectionDto> _corr = [];
    private readonly Dictionary<Guid, TaxReturnDto> _ret = [];
    private readonly List<WithholdingFactDto> _wht = [];
    private readonly Dictionary<Guid, CitWorkingPaperDto> _cit = [];
    private readonly Dictionary<Guid, FctRecordDto> _fct = [];
    private readonly List<PitCertificateDto> _pit = [];

    public Task<IReadOnlyList<VatFactDto>> ListVatFactsAsync(string? pk, int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<VatFactDto>>(_vat.Where(x => pk is null || x.TaxPeriodKey == pk).ToList());
    public Task InsertVatFactAsync(VatFactDto f, decimal net, decimal tax, CancellationToken ct) { _vat.Add(f); return Task.CompletedTask; }
    public Task<IReadOnlyList<EinvoiceSeriesDto>> ListSeriesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<EinvoiceSeriesDto>>(_ser.Values.ToList());
    public Task<EinvoiceSeriesDto?> GetSeriesAsync(Guid id, CancellationToken ct) => Task.FromResult(_ser.GetValueOrDefault(id));
    public Task InsertSeriesAsync(EinvoiceSeriesDto s, CancellationToken ct) { _ser[s.Id] = s; return Task.CompletedTask; }
    public Task ActivateSeriesAsync(EinvoiceSeriesDto s, Guid by, CancellationToken ct) { _ser[s.Id] = s with { Status = "active", ApprovedBy = by, Version = s.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<EinvoiceDocumentDto>> ListEinvoicesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<EinvoiceDocumentDto>>(_doc.Values.ToList());
    public Task<EinvoiceDocumentDto?> GetEinvoiceAsync(Guid id, CancellationToken ct) => Task.FromResult(_doc.GetValueOrDefault(id));
    public Task<EinvoiceDocumentDto?> FindEinvoiceByRequestRefAsync(string r, CancellationToken ct) => Task.FromResult(_doc.Values.FirstOrDefault(x => x.InternalRequestRef == r));
    public Task InsertEinvoiceAsync(EinvoiceDocumentDto d, decimal tot, decimal vat, CancellationToken ct) { _doc[d.Id] = d; return Task.CompletedTask; }
    public Task UpdateEinvoiceAsync(EinvoiceDocumentDto d, CancellationToken ct) { _doc[d.Id] = d with { Version = d.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<EinvoiceCorrectionDto>> ListCorrectionsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<EinvoiceCorrectionDto>>(_corr.Values.ToList());
    public Task<EinvoiceCorrectionDto?> GetCorrectionAsync(Guid id, CancellationToken ct) => Task.FromResult(_corr.GetValueOrDefault(id));
    public Task InsertCorrectionAsync(EinvoiceCorrectionDto c, decimal delta, CancellationToken ct) { _corr[c.Id] = c; return Task.CompletedTask; }
    public Task ApproveCorrectionAsync(EinvoiceCorrectionDto c, Guid by, CancellationToken ct) { _corr[c.Id] = c with { Status = "approved", ApprovedBy = by, Version = c.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<TaxReturnDto>> ListReturnsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<TaxReturnDto>>(_ret.Values.ToList());
    public Task<TaxReturnDto?> GetReturnAsync(Guid id, CancellationToken ct) => Task.FromResult(_ret.GetValueOrDefault(id));
    public Task InsertReturnAsync(TaxReturnDto r, decimal pay, CancellationToken ct) { _ret[r.Id] = r; return Task.CompletedTask; }
    public Task UpdateReturnAsync(TaxReturnDto r, CancellationToken ct) { _ret[r.Id] = r with { Version = r.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<WithholdingFactDto>> ListWithholdingsAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<WithholdingFactDto>>(_wht);
    public Task InsertWithholdingAsync(WithholdingFactDto w, decimal g, decimal r, decimal wh, CancellationToken ct) { _wht.Add(w); return Task.CompletedTask; }
    public Task<IReadOnlyList<CitWorkingPaperDto>> ListCitAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<CitWorkingPaperDto>>(_cit.Values.ToList());
    public Task<CitWorkingPaperDto?> GetCitAsync(Guid id, CancellationToken ct) => Task.FromResult(_cit.GetValueOrDefault(id));
    public Task InsertCitAsync(CitWorkingPaperDto c, decimal ap, decimal nd, decimal ti, decimal cr, decimal ce, CancellationToken ct) { _cit[c.Id] = c; return Task.CompletedTask; }
    public Task ApproveCitAsync(CitWorkingPaperDto c, Guid by, CancellationToken ct) { _cit[c.Id] = c with { Status = "approved", ApprovedBy = by, Version = c.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<FctRecordDto>> ListFctAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<FctRecordDto>>(_fct.Values.ToList());
    public Task<FctRecordDto?> GetFctAsync(Guid id, CancellationToken ct) => Task.FromResult(_fct.GetValueOrDefault(id));
    public Task InsertFctAsync(FctRecordDto f, decimal a, decimal vr, decimal cr, decimal fv, decimal fc, CancellationToken ct) { _fct[f.Id] = f; return Task.CompletedTask; }
    public Task ApproveFctAsync(FctRecordDto f, Guid by, CancellationToken ct) { _fct[f.Id] = f with { Status = "approved", ApprovedBy = by, Version = f.Version + 1 }; return Task.CompletedTask; }
    public Task<IReadOnlyList<PitCertificateDto>> ListPitCertificatesAsync(int l, CancellationToken ct) => Task.FromResult<IReadOnlyList<PitCertificateDto>>(_pit);
    public Task InsertPitCertificateAsync(PitCertificateDto p, decimal inc, decimal pit, CancellationToken ct) { _pit.Add(p); return Task.CompletedTask; }
}
