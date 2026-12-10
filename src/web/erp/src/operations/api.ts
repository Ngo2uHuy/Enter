import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const uuid = z.string().uuid();
const str = z.string();

const consent = z.object({ id: uuid, subjectRef: str, purposeCode: str, consentVersion: str, granted: z.boolean(), proofHash: str, recordedAt: str, withdrawnAt: str.nullable(), version: int });
const dsr = z.object({ id: uuid, requestNo: str, subjectRef: str, requestKind: str, preservesStatutoryFinance: z.boolean(), slaDueAt: str, status: str, resolutionNote: str.nullable(), createdBy: uuid, approvedBy: uuid.nullable(), version: int });
const breach = z.object({ id: uuid, incidentNo: str, severity: str, affectedSummary: str, discoveredAt: str, notifyDeadlineAt: str, status: str, recordedBy: uuid, approvedBy: uuid.nullable(), notifiedAt: str.nullable(), version: int });
const dpa = z.object({ id: uuid, processorName: str, roleKind: str, scopeSummary: str, signedDate: str, status: str, version: int });
const imp = z.object({ id: uuid, entityType: str, templateCode: str, sourceFilename: str, sourceSha256: str, mode: str, totalRows: int, errorRows: int, errorsJson: str, status: str, createdBy: uuid, committedBy: uuid.nullable(), version: int });
const outbox = z.object({ eventId: uuid, eventType: str, streamId: str, status: str, attempts: int, createdAt: str });
const alertRule = z.object({ id: uuid, metricKey: str, thresholdText: str, ownerTeam: str, status: str, version: int });
const backup = z.object({ id: uuid, backupRef: str, pitrTargetAt: str, checksumSha256: str, status: str, requestedBy: uuid, approvedBy: uuid.nullable(), executedBy: uuid.nullable(), version: int });
const quota = z.object({ id: uuid, rpmLimit: int, burstLimit: int, concurrencyLimit: int, updatedBy: uuid, version: int }).nullable();
const job = z.object({ id: uuid, jobType: str, status: str, attempts: int, runAt: str });
const failover = z.object({ id: uuid, cellId: str, targetRegion: str, mode: str, rpoTargetSec: int, rtoTargetSec: int, fencingToken: str, status: str, requestedBy: uuid, approvedBy: uuid.nullable(), version: int });
const sec = z.object({ id: uuid, artifactKind: str, artifactRef: str, blockerCount: int, exceptionReason: str.nullable(), exceptionExpiresAt: str.nullable(), status: str, recordedBy: uuid, approvedBy: uuid.nullable(), version: int });
const pref = z.object({ userId: uuid, density: str, pinnedRoutesJson: str, onboardingStepsJson: str, version: int });

export type PrivacyDsrDto = z.infer<typeof dsr>;
export type ImportJobDto = z.infer<typeof imp>;
export type OpsBackupRestoreDto = z.infer<typeof backup>;
export type OpsFailoverDrillDto = z.infer<typeof failover>;
export type OpsSecurityEvidenceDto = z.infer<typeof sec>;

async function dec<T>(r: ReturnType<typeof apiFetch<unknown>>, s: z.ZodType<T>): Promise<T> {
  try { return s.parse((await r).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const lst = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });
const post = <T>(u: string, v: number, k: string, s: z.ZodType<T>, body?: unknown) => dec(apiFetch(u, { method: 'POST', body, ifMatch: `"${v}"`, sideEffect: true, idempotencyKey: k }), s);

export const listConsents = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/privacy/consents`, { signal }), lst(consent));
export const listDsrs = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/privacy/dsrs`, { signal }), lst(dsr));
export const approveDsr = (t: string, x: PrivacyDsrDto, k: string) => post(`${t}/privacy/dsrs/${x.id}/approve`, x.version, k, dsr, { resolutionNote: 'Verified statutory retention' });
export const listBreaches = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/privacy/breaches`, { signal }), lst(breach));
export const listDpas = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/privacy/dpas`, { signal }), lst(dpa));
export const listImportJobs = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/integration/imports`, { signal }), lst(imp));
export const commitImportJob = (t: string, x: ImportJobDto, k: string) => post(`${t}/integration/imports/${x.id}/commit`, x.version, k, imp);
export const listOutbox = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/integration/outbox`, { signal }), lst(outbox));
export const listOpsAlerts = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/operations/alerts`, { signal }), lst(alertRule));
export const listOpsBackups = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/operations/backups`, { signal }), lst(backup));
export const approveOpsBackup = (t: string, x: OpsBackupRestoreDto, k: string) => post(`${t}/operations/backups/${x.id}/approve`, x.version, k, backup);
export const getOpsQuota = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/operations/quotas`, { signal }), quota);
export const listOpsJobs = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/operations/jobs`, { signal }), lst(job));
export const listOpsFailover = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/operations/failover`, { signal }), lst(failover));
export const approveOpsFailover = (t: string, x: OpsFailoverDrillDto, k: string) => post(`${t}/operations/failover/${x.id}/approve`, x.version, k, failover);
export const listOpsSecurity = (t: string, signal: AbortSignal) => dec(apiFetch(`${t}/operations/security-scans`, { signal }), lst(sec));
export const getWorkspacePref = (c: string, signal: AbortSignal) => dec(apiFetch(`${c}/workspace/preferences`, { signal }), pref);
export const saveWorkspacePref = (c: string, density: string, pinnedRoutesJson: string, onboardingStepsJson: string, k: string) =>
  dec(apiFetch(`${c}/workspace/preferences`, { method: 'PUT', body: { density, pinnedRoutesJson, onboardingStepsJson }, sideEffect: true, idempotencyKey: k }), pref);
