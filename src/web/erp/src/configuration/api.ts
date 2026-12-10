import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const integer = z.number().int().nonnegative().refine(Number.isSafeInteger);
const value = z.union([z.string(), z.object({ n0: z.string(), n1: z.string(), n2: z.string() })]);
const entry = z.object({
  key: z.string(), description: z.string(), sensitive: z.boolean(), latestRevision: integer,
  resolved: z.object({ value, source: z.string(), revision: integer, checksum: z.string().nullable() }),
});
const registryEntry = z.object({
  key: z.string(), description: z.string(), schemaVersion: integer, valueType: z.string(), defaultValue: value,
  allowedScopes: z.array(z.enum(['tenant', 'company'])), sensitive: z.boolean(), owner: z.string(), mergePolicy: z.string(),
});
const change = z.object({
  id: z.string().uuid(), key: z.string(), revision: integer, version: integer, status: z.string(),
  checksum: z.string(), value, effectiveFrom: z.string().datetime({ offset: true }), createdBy: z.string().uuid(),
  approvedBy: z.string().uuid().nullable(), reason: z.string(), requiresApproval: z.boolean(),
});
export type ConfigEntry = z.infer<typeof entry>;
export type ConfigChange = z.infer<typeof change>;
export type ConfigValue = ConfigEntry['resolved']['value'];
export type ConfigAction = 'approve' | 'publish' | 'cancel' | 'rollback';

// Response lỗi schema/JSON sau POST vẫn có thể đã commit: giữ request key để retry an toàn.
async function mutationResult(request: ReturnType<typeof apiFetch<unknown>>) {
  try { return change.parse((await request).data); }
  catch (error) { if (isApiError(error)) throw error; throw new ApiError({ kind: 'unknownOutcome', cause: error }); }
}

export async function listConfig(basePath: string, signal: AbortSignal) {
  return z.array(entry).parse((await apiFetch<unknown>(`${basePath}/configuration/`, { signal })).data);
}
export async function configRegistry(basePath: string, signal: AbortSignal) {
  return z.array(registryEntry).parse((await apiFetch<unknown>(`${basePath}/configuration/registry`, { signal })).data);
}
export async function configHistory(basePath: string, key: string, signal: AbortSignal, beforeRevision?: number) {
  return z.object({ items: z.array(change), nextCursor: integer.nullable() }).parse(
    (await apiFetch<unknown>(`${basePath}/configuration/${encodeURIComponent(key)}/revisions`, { signal, query: { beforeRevision } })).data);
}
export async function proposeConfig(basePath: string, key: string, body: {
  value: ConfigValue; baseRevision: number; effectiveFrom: string | null; reason: string;
}, idempotencyKey: string) {
  return mutationResult(apiFetch<unknown>(`${basePath}/configuration/${encodeURIComponent(key)}/revisions`, {
    method: 'POST', body, sideEffect: true, idempotencyKey,
  }));
}
export async function transitionConfig(basePath: string, row: ConfigChange, action: Exclude<ConfigAction, 'rollback'>, reason: string, idempotencyKey: string) {
  return mutationResult(apiFetch<unknown>(`${basePath}/configuration/${encodeURIComponent(row.key)}/revisions/${row.id}/${action}`, {
    method: 'POST', body: { checksum: row.checksum, reason }, ifMatch: `"${row.version}"`, sideEffect: true, idempotencyKey,
  }));
}
export async function rollbackConfig(basePath: string, row: ConfigChange, baseRevision: number, reason: string, idempotencyKey: string) {
  return mutationResult(apiFetch<unknown>(`${basePath}/configuration/${encodeURIComponent(row.key)}/revisions/${row.id}/rollback`, {
    method: 'POST', body: { baseRevision, reason, effectiveFrom: null }, sideEffect: true, idempotencyKey,
  }));
}

const snapshot = z.object({ id: z.string().uuid(), documentType: z.string(), documentId: z.string().uuid(), snapshotHash: z.string(), createdBy: z.string().uuid(), createdAt: z.string().datetime({ offset: true }) });
const secretRef = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), provider: z.string(), vaultUri: z.string(), ownerRole: z.string(), keyVersion: integer, rotationDays: integer, lastRotatedAt: z.string().datetime({ offset: true }), expiresAt: z.string().datetime({ offset: true }).nullable(), state: z.string(), version: integer, reason: z.string() });
export type PolicySnapshot = z.infer<typeof snapshot>;
export type SecretReference = z.infer<typeof secretRef>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
export const listSnapshots = (cBase: string, signal: AbortSignal) => decode(apiFetch(`${cBase}/configuration/snapshots`, { signal }), z.object({ items: z.array(snapshot) }));
export const listSecrets = (tBase: string, signal: AbortSignal) => decode(apiFetch(`${tBase}/configuration/secrets`, { signal }), z.object({ items: z.array(secretRef), nextCursor: z.string().nullable() }));
export const createSecret = (tBase: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${tBase}/configuration/secrets`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), secretRef);
export const rotateSecret = (tBase: string, cur: SecretReference, vaultUri: string, reason: string, key: string) => decode(apiFetch(`${tBase}/configuration/secrets/${cur.id}/rotate`, { method: 'POST', body: { vaultUri, expiresAt: cur.expiresAt, reason }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), secretRef);
export const revokeSecret = (tBase: string, cur: SecretReference, reason: string, key: string) => decode(apiFetch(`${tBase}/configuration/secrets/${cur.id}/revoke`, { method: 'POST', body: { reason }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), secretRef);

