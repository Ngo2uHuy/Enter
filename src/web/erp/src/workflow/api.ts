import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const policy = z.object({ id: z.string().uuid(), documentType: z.string(), revision: int, currencyCode: z.string(), n0Amount: z.string(), n1Amount: z.string(), n2Amount: z.string(), level1RoleCode: z.string(), level2RoleCode: z.string(), level3RoleCode: z.string(), requireStepUpAboveN1: z.boolean(), status: z.string(), proposedBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), checksum: z.string(), reason: z.string(), version: int });
const delegation = z.object({ id: z.string().uuid(), delegatorUserId: z.string().uuid(), delegateUserId: z.string().uuid(), documentTypes: z.array(z.string()), maxAmount: z.string(), currencyCode: z.string(), startsAt: z.string(), endsAt: z.string(), status: z.string(), reason: z.string(), revokedBy: z.string().uuid().nullable(), revokedAt: z.string().nullable(), version: int });

const step = z.object({ id: z.string().uuid(), instanceId: z.string().uuid(), levelNo: int, requiredRoleCode: z.string(), state: z.string(), actorUserId: z.string().uuid().nullable(), delegatorUserId: z.string().uuid().nullable(), delegationId: z.string().uuid().nullable(), decisionReason: z.string().nullable(), decidedAt: z.string().nullable() });
const request = z.object({ id: z.string().uuid(), documentType: z.string(), documentId: z.string().uuid(), documentVersion: int, documentChecksum: z.string(), grossAmount: z.string(), currencyCode: z.string(), approvalRate: z.string(), grossAmountVnd: z.string(), policyId: z.string().uuid().nullable(), requiredLevels: int, currentLevel: int, state: z.string(), submittedBy: z.string().uuid(), submittedAt: z.string(), completedAt: z.string().nullable(), reason: z.string().nullable(), version: int, steps: z.array(step) });

export type ApprovalPolicyDto = z.infer<typeof policy>;
export type ApprovalDelegationDto = z.infer<typeof delegation>;
export type ApprovalInstanceDto = z.infer<typeof request>;

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export const listPolicies = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/workflow/policies`, { signal }), list(policy));
export const proposePolicy = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/workflow/policies`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), policy);
export const approvePolicy = (c: string, cur: ApprovalPolicyDto, key: string) => decode(apiFetch(`${c}/workflow/policies/${cur.id}/approve`, { method: 'POST', ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), policy);
export const listDelegations = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/workflow/delegations`, { signal }), list(delegation));
export const createDelegation = (c: string, body: Record<string, unknown>, key: string) => decode(apiFetch(`${c}/workflow/delegations`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), delegation);
export const revokeDelegation = (c: string, cur: ApprovalDelegationDto, reason: string, key: string) => decode(apiFetch(`${c}/workflow/delegations/${cur.id}/revoke`, { method: 'POST', body: { reason }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), delegation);
export const listApprovalRequests = (c: string, signal: AbortSignal, state?: string) => decode(apiFetch(`${c}/workflow/requests${state ? `?state=${encodeURIComponent(state)}` : ''}`, { signal }), list(request));
export const decideApprovalRequest = (c: string, cur: ApprovalInstanceDto, action: 'approve' | 'reject', reason: string, key: string) =>
  decode(apiFetch(`${c}/workflow/requests/${cur.id}/${action}`, { method: 'POST', body: { expectedDocumentVersion: cur.documentVersion, expectedDocumentChecksum: cur.documentChecksum, reason, delegationId: null }, ifMatch: `"${cur.version}"`, sideEffect: true, idempotencyKey: key }), request);
