import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const file = z.object({ id: z.string().uuid(), entityType: z.string(), entityId: z.string().uuid(), entityPosted: z.boolean(), fileName: z.string(), contentType: z.string(), sizeBytes: int, sha256Hash: z.string(), storageUri: z.string(), versionNo: int, classification: z.string(), scanStatus: z.string(), status: z.string(), uploadedBy: z.string().uuid(), uploadedAt: z.string(), version: int });
const tpl = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), documentType: z.string(), versionNo: int, locale: z.string(), templateBody: z.string(), checksum: z.string(), status: z.string(), createdBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });
const task = z.object({ id: z.string().uuid(), entityType: z.string(), entityId: z.string().uuid(), title: z.string(), assignedTo: z.string().uuid(), createdBy: z.string().uuid(), dueAt: z.string().nullable(), status: z.string(), completedAt: z.string().nullable(), version: int });
const hit = z.object({ kind: z.string(), id: z.string().uuid(), entityType: z.string(), entityId: z.string().uuid(), title: z.string(), snippet: z.string(), classification: z.string(), createdAt: z.string() });
const cert = z.object({ id: z.string().uuid(), providerCode: z.string(), certificateSerial: z.string(), subjectName: z.string(), issuerName: z.string(), vaultKeyRef: z.string(), signerUserId: z.string().uuid(), validFrom: z.string(), validTo: z.string(), status: z.string(), configuredBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), version: int });
const sig = z.object({ id: z.string().uuid(), entityType: z.string(), entityId: z.string().uuid(), documentSha256: z.string(), certificateId: z.string().uuid(), providerCode: z.string(), providerRequestId: z.string().nullable(), status: z.string(), requestedBy: z.string().uuid(), signedBy: z.string().uuid().nullable(), signedAt: z.string().nullable(), evidenceHash: z.string().nullable(), callbackDedupKey: z.string().nullable(), version: int });

export type FileAssetDto = z.infer<typeof file>;
export type DocumentTemplateDto = z.infer<typeof tpl>;
export type DocumentTaskDto = z.infer<typeof task>;
export type DocumentSearchHitDto = z.infer<typeof hit>;
export type SigningCertificateDto = z.infer<typeof cert>;
export type SignatureRequestDto = z.infer<typeof sig>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export const listFiles = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/documents/files`, { signal }), list(file));
export const uploadFile = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/documents/files`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), file);
export const deleteFile = (c: string, cur: FileAssetDto, reason: string, key: string) => decode(apiFetch(`${c}/documents/files/${cur.id}/delete`, { method: 'POST', body: { reason }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), file);
export const listTemplates = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/documents/templates`, { signal }), list(tpl));
export const createTemplate = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/documents/templates`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), tpl);
export const activateTemplate = (c: string, cur: DocumentTemplateDto, key: string) => decode(apiFetch(`${c}/documents/templates/${cur.id}/activate`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), tpl);
export const listTasks = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/documents/tasks`, { signal }), list(task));
export const createTask = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/documents/tasks`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), task);
export const searchDocs = (c: string, q: string, signal: AbortSignal) => decode(apiFetch(`${c}/documents/search?q=${encodeURIComponent(q)}`, { signal }), list(hit));
export const listCerts = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/documents/certificates`, { signal }), list(cert));
export const listSignatures = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/documents/signatures`, { signal }), list(sig));
export const registerCert = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/documents/certificates`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), cert);
export const executeSign = (c: string, cur: SignatureRequestDto, key: string) => decode(apiFetch(`${c}/documents/signatures/${cur.id}/execute`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), sig);
