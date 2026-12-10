using Erp.Core.Modules.Tax.Contracts;

namespace Erp.Core.Modules.Tax.Application;

public interface ITaxComplianceStore
{
    Task<IReadOnlyList<VatFactDto>> ListVatFactsAsync(string? periodKey, int limit, CancellationToken ct);
    Task InsertVatFactAsync(VatFactDto f, decimal net, decimal tax, CancellationToken ct);
    Task<IReadOnlyList<EinvoiceSeriesDto>> ListSeriesAsync(int limit, CancellationToken ct);
    Task<EinvoiceSeriesDto?> GetSeriesAsync(Guid id, CancellationToken ct);
    Task InsertSeriesAsync(EinvoiceSeriesDto s, CancellationToken ct);
    Task ActivateSeriesAsync(EinvoiceSeriesDto s, Guid approvedBy, CancellationToken ct);
    Task<IReadOnlyList<EinvoiceDocumentDto>> ListEinvoicesAsync(int limit, CancellationToken ct);
    Task<EinvoiceDocumentDto?> GetEinvoiceAsync(Guid id, CancellationToken ct);
    Task<EinvoiceDocumentDto?> FindEinvoiceByRequestRefAsync(string requestRef, CancellationToken ct);
    Task InsertEinvoiceAsync(EinvoiceDocumentDto d, decimal tot, decimal vat, CancellationToken ct);
    Task UpdateEinvoiceAsync(EinvoiceDocumentDto d, CancellationToken ct);
    Task<IReadOnlyList<EinvoiceCorrectionDto>> ListCorrectionsAsync(int limit, CancellationToken ct);
    Task<EinvoiceCorrectionDto?> GetCorrectionAsync(Guid id, CancellationToken ct);
    Task InsertCorrectionAsync(EinvoiceCorrectionDto c, decimal delta, CancellationToken ct);
    Task ApproveCorrectionAsync(EinvoiceCorrectionDto c, Guid approvedBy, CancellationToken ct);
    Task<IReadOnlyList<TaxReturnDto>> ListReturnsAsync(int limit, CancellationToken ct);
    Task<TaxReturnDto?> GetReturnAsync(Guid id, CancellationToken ct);
    Task InsertReturnAsync(TaxReturnDto r, decimal payable, CancellationToken ct);
    Task UpdateReturnAsync(TaxReturnDto r, CancellationToken ct);
    Task<IReadOnlyList<WithholdingFactDto>> ListWithholdingsAsync(int limit, CancellationToken ct);
    Task InsertWithholdingAsync(WithholdingFactDto w, decimal gross, decimal rate, decimal withheld, CancellationToken ct);
    Task<IReadOnlyList<CitWorkingPaperDto>> ListCitAsync(int limit, CancellationToken ct);
    Task<CitWorkingPaperDto?> GetCitAsync(Guid id, CancellationToken ct);
    Task InsertCitAsync(CitWorkingPaperDto c, decimal accProfit, decimal nonded, decimal taxable, decimal rate, decimal citExp, CancellationToken ct);
    Task ApproveCitAsync(CitWorkingPaperDto c, Guid approvedBy, CancellationToken ct);
    Task<IReadOnlyList<FctRecordDto>> ListFctAsync(int limit, CancellationToken ct);
    Task<FctRecordDto?> GetFctAsync(Guid id, CancellationToken ct);
    Task InsertFctAsync(FctRecordDto f, decimal amt, decimal vr, decimal cr, decimal fv, decimal fc, CancellationToken ct);
    Task ApproveFctAsync(FctRecordDto f, Guid approvedBy, CancellationToken ct);
    Task<IReadOnlyList<PitCertificateDto>> ListPitCertificatesAsync(int limit, CancellationToken ct);
    Task InsertPitCertificateAsync(PitCertificateDto p, decimal taxable, decimal withheld, CancellationToken ct);
}
