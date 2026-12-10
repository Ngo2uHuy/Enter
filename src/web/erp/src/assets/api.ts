import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);

const depPolicy = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), method: z.string(), usefulLifeMonths: int, residualRate: z.string(), effectiveFrom: z.string(), status: z.string(), createdBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });
const fixedAsset = z.object({ id: z.string().uuid(), ledgerId: z.string().uuid(), assetCode: z.string(), name: z.string(), assetGroup: z.string(), policyId: z.string().uuid(), sourceInvoiceId: z.string().uuid().nullable(), custodianUserId: z.string().uuid().nullable(), locationName: z.string().nullable(), capitalizationDate: z.string(), originalCost: z.string(), residualValue: z.string(), accumulatedDepreciation: z.string(), usefulLifeMonths: int, currencyCode: z.string(), status: z.string(), createdBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });
const depRun = z.object({ id: z.string().uuid(), assetId: z.string().uuid(), fiscalPeriodId: z.string().uuid(), periodKey: z.string(), depreciationAmount: z.string(), status: z.string(), journalId: z.string().uuid().nullable(), version: int });
const disposal = z.object({ id: z.string().uuid(), assetId: z.string().uuid(), disposalDate: z.string(), disposalKind: z.string(), proceedsAmount: z.string(), disposalCost: z.string(), nbvAtDisposal: z.string(), gainLoss: z.string(), relatedParty: z.boolean(), status: z.string(), journalId: z.string().uuid().nullable(), createdBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });
const prepaid = z.object({ id: z.string().uuid(), ledgerId: z.string().uuid(), code: z.string(), name: z.string(), itemKind: z.string(), custodianUserId: z.string().uuid().nullable(), locationName: z.string().nullable(), startDate: z.string(), totalAmount: z.string(), allocatedAmount: z.string(), totalPeriods: int, allocatedPeriods: int, currencyCode: z.string(), status: z.string(), createdBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });

export type DepreciationPolicyDto = z.infer<typeof depPolicy>;
export type FixedAssetDto = z.infer<typeof fixedAsset>;
export type AssetDisposalDto = z.infer<typeof disposal>;
export type PrepaidToolItemDto = z.infer<typeof prepaid>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export const listDepPolicies = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/assets/policies`, { signal }), list(depPolicy));
export const approveDepPolicy = (c: string, cur: DepreciationPolicyDto, key: string) => decode(apiFetch(`${c}/assets/policies/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), depPolicy);
export const listFixedAssets = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/assets/items`, { signal }), list(fixedAsset));
export const capitalizeFixedAsset = (c: string, cur: FixedAssetDto, key: string) => decode(apiFetch(`${c}/assets/items/${cur.id}/capitalize`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), fixedAsset);
export const listDepreciationRuns = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/assets/depreciation`, { signal }), list(depRun));
export const listAssetDisposals = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/assets/disposals`, { signal }), list(disposal));
export const approveAssetDisposal = (c: string, cur: AssetDisposalDto, key: string) => decode(apiFetch(`${c}/assets/disposals/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), disposal);
export const listPrepaidTools = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/assets/prepaid`, { signal }), list(prepaid));
export const allocatePrepaidPeriod = (c: string, cur: PrepaidToolItemDto, key: string) => decode(apiFetch(`${c}/assets/prepaid/${cur.id}/allocate`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), prepaid);
export const transitionCcdc = (c: string, cur: PrepaidToolItemDto, targetStatus: 'returned' | 'written_off', key: string) => decode(apiFetch(`${c}/assets/prepaid/${cur.id}/transition`, { method: 'POST', body: { targetStatus }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), prepaid);
