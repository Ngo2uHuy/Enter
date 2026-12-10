import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const journal = z.object({ id: z.string().uuid(), postingDate: z.string(), journalType: z.string(), state: z.string(), documentNumber: z.string().nullable(), description: z.string(), totalDebit: z.string(), version: int, createdAt: z.string() });
const journalDetail = journal.extend({ ledgerId: z.string().uuid(), reference: z.string().nullable(), currency: z.string(), totalCredit: z.string(),
  lines: z.array(z.object({ lineNo: int, accountId: z.string().uuid(), accountCode: z.string(), description: z.string().nullable(), debit: z.string(), credit: z.string() })),
  sources: z.array(z.object({ sourceType: z.string(), sourceId: z.string().uuid(), sourceVersion: int, postingPurpose: z.string() })),
});
const mapping = z.object({ id: z.string().uuid(), eventType: z.string(), regimeId: z.string(), versionNo: int, debitRole: z.string(), creditRole: z.string(), taxRole: z.string().nullable(), description: z.string(), status: z.string(), version: int });
const recurring = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), ledgerId: z.string().uuid(), frequency: z.string(), autoReverseNextPeriod: z.boolean(), nextRunDate: z.string(), status: z.string(), lastRunPeriodKey: z.string().nullable(), version: int });
const cfPol = z.object({ id: z.string().uuid(), ledgerId: z.string().uuid(), method: z.string(), mappingVersion: int, status: z.string(), version: int });
const fxRun = z.object({ id: z.string().uuid(), ledgerId: z.string().uuid(), fiscalPeriodId: z.string().uuid(), revalDate: z.string(), currencyCode: z.string(), closingBuyRate: z.string(), closingSellRate: z.string(), postingMode: z.string(), netGainLoss: z.string(), status: z.string(), version: int });
const statRep = z.object({ id: z.string().uuid(), ledgerId: z.string().uuid(), regimeId: z.string(), reportRole: z.string(), fiscalYear: int, periodFrom: z.string(), periodTo: z.string(), snapshotSha256: z.string(), status: z.string(), version: int });
const closeRun = z.object({ id: z.string().uuid(), ledgerId: z.string().uuid(), fiscalPeriodId: z.string().uuid(), closingKind: z.string(), netResult: z.string(), status: z.string(), version: int });
const ibTx = z.object({ id: z.string().uuid(), sourceBranchId: z.string().uuid(), targetBranchId: z.string().uuid(), postingDate: z.string(), txKind: z.string(), amount: z.string(), currencyCode: z.string(), reconciled: z.boolean(), status: z.string(), version: int });
const transRun = z.object({ id: z.string().uuid(), sourceCurrency: z.string(), targetCurrency: z.string(), closingRate: z.string(), averageRate: z.string(), historicalRate: z.string(), translationEquityDiff: z.string(), status: z.string(), version: int });
const prov = z.object({ id: z.string().uuid(), provisionKind: z.string(), basisSummary: z.string(), amount: z.string(), currencyCode: z.string(), status: z.string(), version: int });
const cutBatch = z.object({ id: z.string().uuid(), ledgerId: z.string().uuid(), cutoffDate: z.string(), sourceHash: z.string(), revisionNo: int, glTotalDebit: z.string(), glTotalCredit: z.string(), reconciled: z.boolean(), status: z.string(), version: int });

export type PostingMappingDto = z.infer<typeof mapping>;
export type RecurringDto = z.infer<typeof recurring>;
export type StatutoryReportDto = z.infer<typeof statRep>;
export type InterbranchDto = z.infer<typeof ibTx>;
export type ProvisionDto = z.infer<typeof prov>;
export type CutoverBatchDto = z.infer<typeof cutBatch>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export interface JournalFilters { ledgerId?: string; accountId?: string; fromDate?: string; toDate?: string; state?: string; cursor?: string }
export const listJournals = (c: string, signal: AbortSignal, filters: JournalFilters = {}) => decode(apiFetch(`${c}/finance/journals`, { signal, query: { ...filters } }), z.object({ items: z.array(journal), nextCursor: z.string().nullable() }));
export const getJournal = (c: string, id: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/journals/${encodeURIComponent(id)}`, { signal }), journalDetail);
export const listMappings = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/posting-mappings`, { signal }), list(mapping));
export const createMapping = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/finance/posting-mappings`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), mapping);
export const approveMapping = (c: string, m: PostingMappingDto, key: string) => decode(apiFetch(`${c}/finance/posting-mappings/${m.id}/approve`, { method: 'POST', ifMatch: `"${m.version}"`, sideEffect: true, idempotencyKey: key }), mapping);
export const listRecurring = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/recurring`, { signal }), list(recurring));
export const createRecurring = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/finance/recurring`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), recurring);
export const approveRecurring = (c: string, r: RecurringDto, key: string) => decode(apiFetch(`${c}/finance/recurring/${r.id}/approve`, { method: 'POST', ifMatch: `"${r.version}"`, sideEffect: true, idempotencyKey: key }), recurring);
export const listCashflowPolicies = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/cashflow-policies`, { signal }), list(cfPol));
export const proposeCashflow = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/finance/cashflow-policies`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), cfPol);
export const listFxRevals = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/fx-revaluations`, { signal }), list(fxRun));
export const listStatutory = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/statutory-reports`, { signal }), list(statRep));
export const generateStatutory = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/finance/statutory-reports`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), statRep);
export const approveStatutory = (c: string, s: StatutoryReportDto, key: string) => decode(apiFetch(`${c}/finance/statutory-reports/${s.id}/approve`, { method: 'POST', ifMatch: `"${s.version}"`, sideEffect: true, idempotencyKey: key }), statRep);
export const listClosing = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/closing-entries`, { signal }), list(closeRun));
export const listInterbranch = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/interbranch`, { signal }), list(ibTx));
export const reconcileInterbranch = (c: string, x: InterbranchDto, key: string) => decode(apiFetch(`${c}/finance/interbranch/${x.id}/reconcile`, { method: 'POST', ifMatch: `"${x.version}"`, sideEffect: true, idempotencyKey: key }), ibTx);
export const listTranslations = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/translations`, { signal }), list(transRun));
export const listProvisions = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/finance/provisions`, { signal }), list(prov));
export const approveProvision = (c: string, p: ProvisionDto, key: string) => decode(apiFetch(`${c}/finance/provisions/${p.id}/approve`, { method: 'POST', ifMatch: `"${p.version}"`, sideEffect: true, idempotencyKey: key }), prov);
export const listCutover = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/integration/cutover/batches`, { signal }), list(cutBatch));
export const importCutover = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/integration/cutover/batches`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), cutBatch);
export const approveCutover = (c: string, b: CutoverBatchDto, key: string) => decode(apiFetch(`${c}/integration/cutover/batches/${b.id}/approve`, { method: 'POST', ifMatch: `"${b.version}"`, sideEffect: true, idempotencyKey: key }), cutBatch);
export const lockCutover = (c: string, b: CutoverBatchDto, key: string) => decode(apiFetch(`${c}/integration/cutover/batches/${b.id}/lock`, { method: 'POST', ifMatch: `"${b.version}"`, sideEffect: true, idempotencyKey: key }), cutBatch);
