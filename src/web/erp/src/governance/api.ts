import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const dataScope = z.object({ id: z.string().uuid(), membershipId: z.string().uuid(), memberName: z.string(), scopeKind: z.string(), orgUnitId: z.string().uuid().nullable(), orgUnitCode: z.string().nullable(), warehouseId: z.string().uuid().nullable(), warehouseCode: z.string().nullable(), state: z.string(), grantedBy: z.string().uuid(), reason: z.string(), version: int });
const fieldRule = z.object({ fieldKey: z.string(), classification: z.string(), maskStrategy: z.string(), unmaskPermissionKey: z.string(), mandatory: z.boolean(), version: int, reason: z.string() });
const sodRule = z.object({ ruleId: z.string(), defaultEnforcement: z.string(), hardBlockLocked: z.boolean(), enforcement: z.string(), enabled: z.boolean(), conflictPair: z.string(), risk: z.string(), compensatingControl: z.string(), version: int });
const sodException = z.object({ id: z.string().uuid(), ruleId: z.string(), membershipId: z.string().uuid(), memberName: z.string(), memberUserId: z.string().uuid(), companyId: z.string().uuid().nullable(), companyCode: z.string().nullable(), compensatingControl: z.string(), reason: z.string(), effectiveFrom: z.string().datetime({ offset: true }), expiresAt: z.string().datetime({ offset: true }), status: z.string(), requestedBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), checksum: z.string(), version: int });

export type DataScopeGrant = z.infer<typeof dataScope>;
export type FieldMaskingRule = z.infer<typeof fieldRule>;
export type SodRuleDefinition = z.infer<typeof sodRule>;
export type SodExceptionRecord = z.infer<typeof sodException>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}

export const listDataScopes = (cBase: string, signal: AbortSignal) => decode(apiFetch(`${cBase}/iam/scopes`, { signal }), z.object({ items: z.array(dataScope) }));
export const createDataScope = (cBase: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${cBase}/iam/scopes`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), dataScope);
export const revokeDataScope = (cBase: string, cur: DataScopeGrant, reason: string, key: string) => decode(apiFetch(`${cBase}/iam/scopes/${cur.id}/revoke`, { method: 'POST', body: { reason }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), dataScope);
export const listFieldPolicies = (tBase: string, signal: AbortSignal) => decode(apiFetch(`${tBase}/iam/field-policies`, { signal }), z.object({ items: z.array(fieldRule) }));
export const saveFieldPolicy = (tBase: string, cur: FieldMaskingRule, maskStrategy: string, reason: string, key: string) => decode(apiFetch(`${tBase}/iam/field-policies/${encodeURIComponent(cur.fieldKey)}`, { method: 'PUT', body: { maskStrategy, reason }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), fieldRule);
export const listSodRules = (tBase: string, signal: AbortSignal) => decode(apiFetch(`${tBase}/iam/sod-rules`, { signal }), z.object({ items: z.array(sodRule) }));
export const saveSodRule = (tBase: string, cur: SodRuleDefinition, body: { enforcement: string; enabled: boolean; reason: string }, key: string) => decode(apiFetch(`${tBase}/iam/sod-rules/${encodeURIComponent(cur.ruleId)}`, { method: 'PUT', body, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), sodRule);
export const listSodExceptions = (tBase: string, afterId: string | undefined, signal: AbortSignal) => decode(apiFetch(`${tBase}/governance/sod-exceptions`, { signal, query: { afterId } }), z.object({ items: z.array(sodException), nextCursor: z.string().nullable() }));
export const createSodException = (tBase: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${tBase}/governance/sod-exceptions`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), sodException);
export const reviewSodException = (tBase: string, cur: SodExceptionRecord, action: 'approve' | 'revoke', reason: string, key: string) => decode(apiFetch(`${tBase}/governance/sod-exceptions/${cur.id}/${action}`, { method: 'POST', body: { checksum: cur.checksum, reason }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), sodException);
