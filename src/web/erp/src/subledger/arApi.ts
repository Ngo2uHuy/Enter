import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const inv = z.object({ id: z.string().uuid(), partyId: z.string().uuid(), invoiceNumber: z.string().nullable(), invoiceDate: z.string(), dueDate: z.string(), currencyCode: z.string(), totalAmount: z.string(), openAmount: z.string(), state: z.string(), version: int });
const rcpt = z.object({ id: z.string().uuid(), partyId: z.string().uuid(), receiptDate: z.string(), currencyCode: z.string(), amount: z.string(), unappliedAmount: z.string(), state: z.string(), version: int });
const note = z.object({ id: z.string().uuid(), originalInvoiceId: z.string().uuid(), noteKind: z.string(), noteDate: z.string(), amount: z.string(), taxAmount: z.string(), reason: z.string(), state: z.string(), version: int });
const aging = z.object({ partyId: z.string().uuid(), current: z.string(), days1To30: z.string(), days31To60: z.string(), days61To90: z.string(), over90: z.string(), totalOpen: z.string() });

export type ArInvoiceDto = z.infer<typeof inv>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export const listArInvoices = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/receivables/invoices`, { signal }), list(inv));
export const postArInvoice = (c: string, cur: ArInvoiceDto, key: string) => decode(apiFetch(`${c}/receivables/invoices/${cur.id}/post`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), inv);
export const listArReceipts = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/receivables/receipts`, { signal }), list(rcpt));
export const listArNotes = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/receivables/notes`, { signal }), list(note));
export const getArAging = (c: string, partyId: string, asOf: string, signal: AbortSignal) => decode(apiFetch(`${c}/receivables/aging?partyId=${encodeURIComponent(partyId)}&asOf=${encodeURIComponent(asOf)}`, { signal }), aging);
