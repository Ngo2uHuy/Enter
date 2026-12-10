import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const tenantInfo = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), state: z.string(), onboardingState: z.string(), planId: z.string(), homeRegion: z.string(), cellId: z.string(), routingVersion: int, ownerUserId: z.string().uuid().nullable(), createdAt: z.string().datetime({ offset: true }), version: int });
const entitlement = z.object({ tenantId: z.string().uuid(), planCode: z.string(), maxUsers: int, maxCompanies: int, maxStorageGb: int, apiRpmLimit: int, enabledModules: z.array(z.string()), graceDays: int, graceUntil: z.string().datetime({ offset: true }).nullable(), state: z.string(), version: int, activeUsers: int, activeCompanies: int });
const legalEntity = z.object({ id: z.string().uuid(), groupId: z.string().uuid().nullable(), code: z.string(), legalName: z.string(), taxRegistration: z.string().nullable(), countryCode: z.string(), functionalCurrency: z.string(), timezone: z.string(), fiscalYearStartMonth: int, accountingRegime: z.string(), state: z.string(), version: int, hasPostedJournals: z.boolean() });
const legalChange = z.object({ id: z.string().uuid(), companyId: z.string().uuid(), baseVersion: int, legalName: z.string(), taxRegistration: z.string().nullable(), functionalCurrency: z.string(), accountingRegime: z.string(), status: z.string(), proposedBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), checksum: z.string(), reason: z.string() });
const orgUnit = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), unitType: z.string(), parentId: z.string().uuid().nullable(), parentCode: z.string().nullable(), taxRegistration: z.string().nullable(), state: z.string(), effectiveFrom: z.string(), effectiveTo: z.string().nullable(), version: int });
const warehouse = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), orgUnitId: z.string().uuid().nullable(), orgUnitCode: z.string().nullable(), warehouseType: z.string(), allowNegativeStock: z.boolean(), state: z.string(), version: int });
const location = z.object({ id: z.string().uuid(), warehouseId: z.string().uuid(), code: z.string(), name: z.string(), locationType: z.string(), state: z.string(), version: int });
const companyMember = z.object({ membershipId: z.string().uuid(), userId: z.string().uuid(), displayName: z.string(), state: z.string(), roleCodes: z.array(z.string()) });

export type TenantInfo = z.infer<typeof tenantInfo>;
export type TenantEntitlement = z.infer<typeof entitlement>;
export type LegalEntity = z.infer<typeof legalEntity>;
export type LegalEntityChange = z.infer<typeof legalChange>;
export type OrgUnit = z.infer<typeof orgUnit>;
export type Warehouse = z.infer<typeof warehouse>;
export type WarehouseLocation = z.infer<typeof location>;
export type CompanyMember = z.infer<typeof companyMember>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const page = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s), nextCursor: z.string().nullable() });
export const getTenantInfo = (t: string, signal: AbortSignal) => decode(apiFetch(`${t}/foundation/tenant`, { signal }), tenantInfo);
export const getEntitlement = (t: string, signal: AbortSignal) => decode(apiFetch(`${t}/foundation/entitlement`, { signal }), entitlement);
export const listLegalEntities = (t: string, afterCode: string | undefined, signal: AbortSignal) => decode(apiFetch(`${t}/foundation/legal-entities`, { signal, query: { afterCode } }), page(legalEntity));
export const createLegalEntity = (t: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${t}/foundation/legal-entities`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), legalEntity);
export const listLegalEntityChanges = (t: string, id: string, signal: AbortSignal) => decode(apiFetch(`${t}/foundation/legal-entities/${id}/changes`, { signal }), page(legalChange));
export const proposeLegalEntityChange = (t: string, cur: LegalEntity, body: Record<string, unknown>, key: string) => decode(apiFetch(`${t}/foundation/legal-entities/${cur.id}/changes`, { method: 'POST', body, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), legalChange);
export const approveLegalEntityChange = (t: string, cur: LegalEntity, ch: LegalEntityChange, reason: string, key: string) => decode(apiFetch(`${t}/foundation/legal-entities/${cur.id}/changes/${ch.id}/approve`, { method: 'POST', body: { checksum: ch.checksum, reason }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), legalEntity);
export const listOrgUnits = (c: string, asOf: string | undefined, signal: AbortSignal) => decode(apiFetch(`${c}/foundation/org-units`, { signal, query: { asOf } }), page(orgUnit));
export const createOrgUnit = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/foundation/org-units`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), orgUnit);
export const listWarehouses = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/foundation/warehouses`, { signal }), page(warehouse));
export const createWarehouse = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/foundation/warehouses`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), warehouse);
export const listLocations = (c: string, whId: string, signal: AbortSignal) => decode(apiFetch(`${c}/foundation/warehouses/${whId}/locations`, { signal }), page(location));
export const createLocation = (c: string, whId: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/foundation/warehouses/${whId}/locations`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), location);
export const listCompanyMembers = (c: string, afterId: string | undefined, signal: AbortSignal) => decode(apiFetch(`${c}/foundation/memberships`, { signal, query: { afterId } }), page(companyMember));
