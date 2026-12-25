import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const apInvLine = z.object({ id: z.guid(), lineNo: int, description: z.string(), quantity: z.string(), netAmount: z.string(), taxAmount: z.string(), poId: z.guid().nullable(), poLineId: z.guid().nullable(), receiptId: z.guid().nullable() });
const apInv = z.object({ id: z.guid(), partyId: z.guid(), supplierInvoiceNo: z.string(), invoiceDate: z.string(), dueDate: z.string(), currencyCode: z.string(), subtotalAmount: z.string(), taxAmount: z.string(), totalAmount: z.string(), openAmount: z.string(), matchStatus: z.string(), isHeld: z.boolean(), holdReason: z.string().nullable(), state: z.string(), version: int, lines: z.array(apInvLine).optional().default([]), matchReady: z.boolean().optional().default(false) });
const prep = z.object({ id: z.guid(), partyId: z.guid(), prepaymentDate: z.string(), currencyCode: z.string(), amount: z.string(), remainingAmount: z.string(), state: z.string(), version: int });
const note = z.object({ id: z.guid(), originalInvoiceId: z.guid(), noteKind: z.string(), noteDate: z.string(), amount: z.string(), reason: z.string(), state: z.string(), version: int });
const adv = z.object({ id: z.guid(), employeeUserId: z.guid(), advanceDate: z.string(), dueDate: z.string(), currencyCode: z.string(), amount: z.string(), settledAmount: z.string(), purpose: z.string(), state: z.string(), version: int });
const inb = z.object({ id: z.guid(), sellerTaxId: z.string(), invoiceSeries: z.string(), invoiceNumber: z.string(), invoiceDate: z.string(), totalGross: z.string(), vatAmount: z.string(), paymentMethod: z.string(), sellerMstStatus: z.string(), deductibleStatus: z.string(), ruleVersion: z.string(), version: int });

export type ApInvoiceDto = z.infer<typeof apInv>;
export type EmployeeAdvanceDto = z.infer<typeof adv>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export const listApInvoices = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/payables/invoices`, { signal }), list(apInv));
export const getApInvoice = (c: string, id: string, signal: AbortSignal) => decode(apiFetch(`${c}/payables/invoices/${encodeURIComponent(id)}`, { signal }), apInv);
export const postApInvoice = (c: string, cur: ApInvoiceDto, key: string) => decode(apiFetch(`${c}/payables/invoices/${cur.id}/post`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), apInv);
export const toggleApHold = (c: string, cur: ApInvoiceDto, hold: boolean, reason: string, key: string) => decode(apiFetch(`${c}/payables/invoices/${cur.id}/${hold ? 'hold' : 'release-hold'}`, { method: 'POST', body: { reason }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), apInv);
export const listApPrepayments = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/payables/prepayments`, { signal }), list(prep));
export const listApNotes = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/payables/notes`, { signal }), list(note));
export const listAdvances = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/payables/advances`, { signal }), list(adv));
export const approveAdvance = (c: string, cur: EmployeeAdvanceDto, key: string) => decode(apiFetch(`${c}/payables/advances/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), adv);
export const listInboundInvoices = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/payables/inbound-invoices`, { signal }), list(inb));
export const verifyInboundInvoice = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/payables/inbound-invoices/verify`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), inb);
