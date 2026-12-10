import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);

const vatFact = z.object({ id: z.string().uuid(), direction: z.string(), sourceType: z.string(), sourceId: z.string().uuid(), taxCode: z.string(), taxDate: z.string(), taxPeriodKey: z.string(), netAmount: z.string(), taxAmount: z.string(), recoverable: z.boolean(), currencyCode: z.string() });
const taxRet = z.object({ id: z.string().uuid(), returnKind: z.string(), taxPeriodKey: z.string(), schemaVersion: z.string(), payableAmount: z.string(), payloadJson: z.string(), status: z.string(), filingConfirmationNo: z.string().nullable(), filedAt: z.string().nullable(), preparedBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });
const whtFact = z.object({ id: z.string().uuid(), kind: z.string(), partyRef: z.string(), taxDate: z.string(), grossAmount: z.string(), taxRate: z.string(), withheldAmount: z.string(), currencyCode: z.string(), ruleVersion: z.string(), status: z.string(), version: int });
const citWp = z.object({ id: z.string().uuid(), fiscalYear: int, periodKind: z.string(), accountingProfit: z.string(), nondeductibleExpenses: z.string(), nondeductibleReasonCode: z.string().nullable(), taxableIncome: z.string(), citRate: z.string(), citExpense: z.string(), status: z.string(), preparedBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });
const fctRec = z.object({ id: z.string().uuid(), contractorName: z.string(), contractMode: z.string(), contractAmount: z.string(), vatRate: z.string(), citRate: z.string(), fctVatAmount: z.string(), fctCitAmount: z.string(), currencyCode: z.string(), status: z.string(), createdBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });
const pitCert = z.object({ id: z.string().uuid(), certificateNo: z.string(), recipientName: z.string(), recipientTaxId: z.string(), taxPeriodKey: z.string(), taxableIncome: z.string(), pitWithheld: z.string(), policyVersion: z.string(), status: z.string(), version: int });

export type TaxReturnDto = z.infer<typeof taxRet>;
export type CitWorkingPaperDto = z.infer<typeof citWp>;
export type FctRecordDto = z.infer<typeof fctRec>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export const listVatFacts = (c: string, signal: AbortSignal, periodKey?: string) => decode(apiFetch(`${c}/tax/vat-facts${periodKey ? `?periodKey=${encodeURIComponent(periodKey)}` : ''}`, { signal }), list(vatFact));
export const listTaxReturns = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/tax/returns`, { signal }), list(taxRet));
export const approveTaxReturn = (c: string, cur: TaxReturnDto, key: string) => decode(apiFetch(`${c}/tax/returns/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), taxRet);
export const exportTaxReturn = (c: string, cur: TaxReturnDto, key: string) => decode(apiFetch(`${c}/tax/returns/${cur.id}/export`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), taxRet);
export const markTaxReturnFiled = (c: string, cur: TaxReturnDto, filingConfirmationNo: string, key: string) => decode(apiFetch(`${c}/tax/returns/${cur.id}/mark-filed`, { method: 'POST', body: { filingConfirmationNo }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), taxRet);
export const listWithholdings = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/tax/withholdings`, { signal }), list(whtFact));
export const listCitWorkingPapers = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/tax/cit`, { signal }), list(citWp));
export const approveCitWorkingPaper = (c: string, cur: CitWorkingPaperDto, key: string) => decode(apiFetch(`${c}/tax/cit/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), citWp);
export const listFctRecords = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/tax/fct`, { signal }), list(fctRec));
export const approveFctRecord = (c: string, cur: FctRecordDto, key: string) => decode(apiFetch(`${c}/tax/fct/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), fctRec);
export const listPitCertificates = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/tax/pit-certificates`, { signal }), list(pitCert));
