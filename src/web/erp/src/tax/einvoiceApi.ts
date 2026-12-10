import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);

const einvSeries = z.object({ id: z.string().uuid(), providerCode: z.string(), formCode: z.string(), seriesCode: z.string(), hasTaxAuthorityCode: z.boolean(), isPosCashRegister: z.boolean(), xmlSchemaVersion: z.string(), numberingOwner: z.string(), effectiveFrom: z.string(), status: z.string(), createdBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });
const einvDoc = z.object({ id: z.string().uuid(), seriesId: z.string().uuid(), sourceInvoiceId: z.string().uuid(), internalRequestRef: z.string(), providerInvoiceNo: z.string().nullable(), taxAuthorityCode: z.string().nullable(), paymentMethod: z.string(), isPosCashRegister: z.boolean(), isRegisteredAsset: z.boolean(), xmlSchemaVersion: z.string(), totalAmount: z.string(), vatAmount: z.string(), status: z.string(), lockedCorrectionMethod: z.string().nullable(), signedBy: z.string().uuid().nullable(), issuedBy: z.string().uuid(), version: int });
const einvCorr = z.object({ id: z.string().uuid(), originalDocumentId: z.string().uuid(), correctionMethod: z.string(), reason: z.string(), deltaAmount: z.string(), notice04ssRef: z.string().nullable(), status: z.string(), proposedBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });

export type EinvoiceSeriesDto = z.infer<typeof einvSeries>;
export type EinvoiceCorrectionDto = z.infer<typeof einvCorr>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export const listEinvoiceSeries = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/tax/einvoice-series`, { signal }), list(einvSeries));
export const approveEinvoiceSeries = (c: string, cur: EinvoiceSeriesDto, key: string) => decode(apiFetch(`${c}/tax/einvoice-series/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), einvSeries);
export const listEinvoices = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/tax/einvoices`, { signal }), list(einvDoc));
export const listEinvoiceCorrections = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/tax/einvoice-corrections`, { signal }), list(einvCorr));
export const approveEinvoiceCorrection = (c: string, cur: EinvoiceCorrectionDto, key: string) => decode(apiFetch(`${c}/tax/einvoice-corrections/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), einvCorr);
