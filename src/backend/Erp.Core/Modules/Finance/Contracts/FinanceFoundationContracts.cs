namespace Erp.Core.Modules.Finance.Contracts;

public sealed record LedgerDto(Guid Id, string Code, string Name, string LedgerType, string AccountingStandard,
    string FunctionalCurrency, string State, long Version);

public sealed record SubledgerPeriodDto(Guid FiscalPeriodId, string Subledger, string State, Guid? ClosedBy, DateTimeOffset? ClosedAt, long Version);

public sealed record FiscalPeriodDto(Guid Id, Guid LedgerId, int FiscalYear, int PeriodNo, DateOnly StartDate,
    DateOnly EndDate, string State, Guid? ClosedBy, DateTimeOffset? ClosedAt, long Version, IReadOnlyList<SubledgerPeriodDto> Subledgers);

public sealed record PeriodReopenRequestDto(Guid Id, Guid FiscalPeriodId, string Reason, Guid RequestedBy,
    DateTimeOffset RequestedAt, string Status, Guid? ApprovedBy, DateTimeOffset? ApprovedAt, bool StepUpVerified, long Version);

public sealed record FinanceDimensionTypeDto(Guid Id, string Code, string Name, string Status);
public sealed record FinanceDimensionValueDto(Guid Id, Guid DimensionTypeId, string Code, string Name, string Status);
