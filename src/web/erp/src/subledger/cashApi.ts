import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const acc = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), accountKind: z.string(), bankName: z.string().nullable(), accountNumber: z.string().nullable(), currencyCode: z.string(), status: z.string(), version: int });
const pay = z.object({ id: z.string().uuid(), direction: z.string(), paymentDate: z.string(), currencyCode: z.string(), amount: z.string(), beneficiarySnapshot: z.string(), purpose: z.string(), state: z.string(), version: int });
const trf = z.object({ id: z.string().uuid(), transferDate: z.string(), amount: z.string(), feeAmount: z.string(), currencyCode: z.string(), state: z.string(), version: int });
const stmt = z.object({ id: z.string().uuid(), statementDate: z.string(), bankRef: z.string(), description: z.string(), amount: z.string(), currencyCode: z.string(), reconciled: z.boolean(), version: int });
const batch = z.object({ id: z.string().uuid(), bankFormat: z.string(), totalAmount: z.string(), currencyCode: z.string(), manifestSha256: z.string(), exportCount: int, status: z.string(), version: int });
const loan = z.object({ id: z.string().uuid(), contractNo: z.string(), lenderName: z.string(), principalAmount: z.string(), outstandingPrincipal: z.string(), annualInterestRate: z.string(), dayCountBasis: int, currencyCode: z.string(), startDate: z.string(), maturityDate: z.string(), status: z.string(), version: int });

export type CashPaymentDto = z.infer<typeof pay>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export const listCashAccounts = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/cash/accounts`, { signal }), list(acc));
export const listCashPayments = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/cash/payments`, { signal }), list(pay));
export const approveCashPayment = (c: string, cur: CashPaymentDto, key: string) => decode(apiFetch(`${c}/cash/payments/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), pay);
export const releaseCashPayment = (c: string, cur: CashPaymentDto, key: string) => decode(apiFetch(`${c}/cash/payments/${cur.id}/release`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), pay);
export const listCashTransfers = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/cash/transfers`, { signal }), list(trf));
export const listBankStatements = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/cash/statements`, { signal }), list(stmt));
export const listPaymentBatches = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/cash/payment-batches`, { signal }), list(batch));
export const listBankLoans = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/cash/loans`, { signal }), list(loan));
