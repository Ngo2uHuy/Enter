import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const ledger = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), ledgerType: z.string(), accountingStandard: z.string(), functionalCurrency: z.string(), state: z.string(), version: int });
const sub = z.object({ fiscalPeriodId: z.string().uuid(), subledger: z.string(), state: z.string(), closedBy: z.string().uuid().nullable(), closedAt: z.string().nullable(), version: int });
const period = z.object({ id: z.string().uuid(), ledgerId: z.string().uuid(), fiscalYear: int, periodNo: int, startDate: z.string(), endDate: z.string(), state: z.string(), closedBy: z.string().uuid().nullable(), closedAt: z.string().nullable(), version: int, subledgers: z.array(sub) });

const tbRow = z.object({ accountId: z.string().uuid(), accountCode: z.string(), accountName: z.string(), openingDebit: z.string(), openingCredit: z.string(), periodDebit: z.string(), periodCredit: z.string(), closingDebit: z.string(), closingCredit: z.string() });
const tbTotals = z.object({ openingDebit: z.string(), openingCredit: z.string(), periodDebit: z.string(), periodCredit: z.string(), closingDebit: z.string(), closingCredit: z.string() });
const trialBalance = z.object({ ledgerId: z.string().uuid(), fromDate: z.string(), toDate: z.string(), currency: z.string(), rows: z.array(tbRow), totals: tbTotals, nextCursor: z.string().nullable(), asOf: z.string() });

export type LedgerDto = z.infer<typeof ledger>;
export type FiscalPeriodDto = z.infer<typeof period>;
export type TrialBalanceDto = z.infer<typeof trialBalance>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export const listLedgers = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/ledgers`, { signal }), list(ledger));
export const createLedger = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/finance/ledgers`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), ledger);
export const listPeriods = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/periods`, { signal }), list(period));
export const createPeriod = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/finance/periods`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), period);
export const closeSubledger = (c: string, periodId: string, subledger: string, key: string) => decode(apiFetch(`${c}/finance/periods/${periodId}/subledgers/${subledger}/close`, { method: 'POST', sideEffect: true, idempotencyKey: key }), period);
export const softClosePeriod = (c: string, cur: FiscalPeriodDto, key: string) => decode(apiFetch(`${c}/finance/periods/${cur.id}/soft-close`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), period);
export const hardClosePeriod = (c: string, cur: FiscalPeriodDto, key: string) => decode(apiFetch(`${c}/finance/periods/${cur.id}/hard-close`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), period);
export const getTrialBalance = (c: string, ledgerId: string, fromDate: string, toDate: string, signal: AbortSignal) =>
  decode(apiFetch(`${c}/finance/trial-balance?ledgerId=${encodeURIComponent(ledgerId)}&fromDate=${encodeURIComponent(fromDate)}&toDate=${encodeURIComponent(toDate)}`, { signal }), trialBalance);
