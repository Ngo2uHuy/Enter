using Erp.Core.Modules.Finance.Contracts;

namespace Erp.Core.Modules.Finance.Application.Ports;

public sealed record CreateLedgerCommand(string Code, string Name, string LedgerType, string AccountingStandard, string FunctionalCurrency);
public sealed record CreateFiscalPeriodCommand(Guid LedgerId, int FiscalYear, int PeriodNo, DateOnly StartDate, DateOnly EndDate);
public sealed record RequestPeriodReopenCommand(Guid FiscalPeriodId, string Reason);

public interface IFinanceFoundationStore
{
    Task<IReadOnlyList<LedgerDto>> ListLedgersAsync(int limit, CancellationToken ct);
    Task<LedgerDto?> GetLedgerByIdAsync(Guid id, CancellationToken ct);
    Task InsertLedgerAsync(LedgerDto ledger, CancellationToken ct);

    Task<IReadOnlyList<FinanceDimensionTypeDto>> ListDimensionTypesAsync(CancellationToken ct);
    Task InsertDimensionTypeAsync(FinanceDimensionTypeDto type, CancellationToken ct);
    Task<IReadOnlyList<FinanceDimensionValueDto>> ListDimensionValuesAsync(Guid? typeId, CancellationToken ct);
    Task InsertDimensionValueAsync(FinanceDimensionValueDto value, CancellationToken ct);

    Task<IReadOnlyList<FiscalPeriodDto>> ListPeriodsAsync(Guid? ledgerId, int? fiscalYear, int limit, CancellationToken ct);
    Task<FiscalPeriodDto?> GetPeriodAsync(Guid id, CancellationToken ct);
    Task<bool> HasOverlappingPeriodAsync(Guid ledgerId, DateOnly startDate, DateOnly endDate, CancellationToken ct);
    Task InsertPeriodAsync(FiscalPeriodDto period, CancellationToken ct);
    Task CloseSubledgerAsync(Guid periodId, string subledger, Guid closedBy, DateTimeOffset closedAt, CancellationToken ct);
    Task UpdatePeriodStateAsync(FiscalPeriodDto period, string nextState, Guid? closedBy, DateTimeOffset? closedAt, CancellationToken ct);

    Task<IReadOnlyList<PeriodReopenRequestDto>> ListReopenRequestsAsync(Guid? periodId, int limit, CancellationToken ct);
    Task<PeriodReopenRequestDto?> GetReopenRequestAsync(Guid id, CancellationToken ct);
    Task InsertReopenRequestAsync(PeriodReopenRequestDto request, CancellationToken ct);
    Task ApproveReopenRequestAsync(PeriodReopenRequestDto request, FiscalPeriodDto period, Guid approvedBy, DateTimeOffset approvedAt, CancellationToken ct);
}
