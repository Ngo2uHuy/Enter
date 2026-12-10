import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const party = z.object({ id: z.string().uuid(), code: z.string(), legalName: z.string(), partyKind: z.string(), isCustomer: z.boolean(), isSupplier: z.boolean(), taxId: z.string().nullable(), nationalId: z.string().nullable(), addressLine: z.string().nullable(), adminUnitCode: z.string().nullable(), status: z.string(), mergedIntoPartyId: z.string().uuid().nullable(), version: int });
const uom = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), category: z.string(), decimalPrecision: int, status: z.string(), version: int });
const item = z.object({ id: z.string().uuid(), sku: z.string(), name: z.string(), itemType: z.string(), categoryCode: z.string().nullable(), baseUomId: z.string().uuid(), baseUomCode: z.string(), valuationMethod: z.string(), defaultInventoryRole: z.string().nullable(), defaultRevenueRole: z.string().nullable(), defaultCogsRole: z.string().nullable(), status: z.string(), version: int });
const fxRate = z.object({ id: z.string().uuid(), rateType: z.string(), fromCurrency: z.string(), toCurrency: z.string(), quoteBasis: z.string(), rate: z.string(), effectiveDate: z.string(), sourceName: z.string(), status: z.string(), createdBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });
const term = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), netDays: int, cutoffDay: int.nullable(), holidayPolicy: z.string(), status: z.string(), version: int });
const coaAccount = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), accountType: z.string(), normalSide: z.string(), postable: z.boolean(), status: z.string(), effectiveFrom: z.string(), effectiveTo: z.string().nullable(), parentId: z.string().uuid().nullable(), usedInJournals: z.boolean(), version: int });

export type PartyDto = z.infer<typeof party>;
export type UomDto = z.infer<typeof uom>;
export type ItemDto = z.infer<typeof item>;
export type ExchangeRateDto = z.infer<typeof fxRate>;
export type PaymentTermDto = z.infer<typeof term>;
export type CoaAccountDto = z.infer<typeof coaAccount>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const page = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s), nextCursor: z.string().nullable().optional() });

export const listParties = (t: string, signal: AbortSignal) => decode(apiFetch(`${t}/master-data/parties`, { signal }), page(party));
export const createParty = (t: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${t}/master-data/parties`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), party);
export const mergeParties = (t: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${t}/master-data/parties/merge`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), z.object({ id: z.string().uuid() }));
export const listUoms = (t: string, signal: AbortSignal) => decode(apiFetch(`${t}/master-data/uoms`, { signal }), page(uom));
export const createUom = (t: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${t}/master-data/uoms`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), uom);
export const listItems = (t: string, signal: AbortSignal) => decode(apiFetch(`${t}/master-data/items`, { signal }), page(item));
export const createItem = (t: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${t}/master-data/items`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), item);
export const listTerms = (t: string, signal: AbortSignal) => decode(apiFetch(`${t}/master-data/terms`, { signal }), page(term));
export const createTerm = (t: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${t}/master-data/terms`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), term);
export const listFxRates = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/master-data/fx-rates`, { signal }), page(fxRate));
export const createFxRate = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/master-data/fx-rates`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), fxRate);
export const approveFxRate = (c: string, cur: ExchangeRateDto, key: string) => decode(apiFetch(`${c}/master-data/fx-rates/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), fxRate);
export const listCoaAccounts = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/master-data/coa/accounts`, { signal }), page(coaAccount));
export const createCoaAccount = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/master-data/coa/accounts`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), coaAccount);
