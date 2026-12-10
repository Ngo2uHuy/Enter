import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const taxCode = z.object({ id: z.string().uuid(), countryCode: z.string(), code: z.string(), name: z.string(), taxKind: z.string(), rate: z.string(), priceMode: z.string(), roundingMode: z.string(), recoverable: z.boolean(), accountRole: z.string(), effectiveFrom: z.string(), effectiveTo: z.string().nullable(), legalBasis: z.string(), status: z.string(), createdBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });

export type TaxCodeDto = z.infer<typeof taxCode>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}

export const listTaxCodes = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/tax/codes`, { signal }), z.object({ items: z.array(taxCode) }));
export const createTaxCode = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/tax/codes`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), taxCode);
export const approveTaxCode = (c: string, cur: TaxCodeDto, key: string) => decode(apiFetch(`${c}/tax/codes/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), taxCode);
