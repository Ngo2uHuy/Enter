import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const integer = z.number().int().nonnegative().refine(Number.isSafeInteger);
const role = z.object({ id: z.string().uuid(), code: z.string(), name: z.string(), version: integer,
  policyVersion: integer, lastRevision: integer, state: z.string(), permissions: z.array(z.string()) });
const change = z.object({ id: z.string().uuid(), roleId: z.string().uuid(), revision: integer, basePolicyVersion: integer,
  name: z.string(), permissions: z.array(z.string()), requiresApproval: z.boolean(), status: z.string(), proposedBy: z.string().uuid(), checksum: z.string(), reason: z.string() });
const result = z.object({ role, change });
export type IamRole = z.infer<typeof role>;
export type IamChange = z.infer<typeof change>;
export type PermissionOption = { key: string; capabilityId: string; description: string; sensitive: boolean };
const member = z.object({ id: z.string().uuid(), userId: z.string().uuid(), displayName: z.string(), state: z.string(),
  effectiveFrom: z.string().datetime({ offset: true }), effectiveTo: z.string().datetime({ offset: true }).nullable(), version: integer, userState: z.string() });
const grant = z.object({ id: z.string().uuid(), membershipId: z.string().uuid(), userId: z.string().uuid(), roleId: z.string().uuid(),
  rolePolicyVersion: integer, companyId: z.string().uuid().nullable(), effectiveFrom: z.string().datetime({ offset: true }), effectiveTo: z.string().datetime({ offset: true }).nullable(),
  state: z.string(), version: integer, requiresApproval: z.boolean(), proposedBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(), checksum: z.string(), reason: z.string(),
  display: z.object({ memberName: z.string(), roleCode: z.string(), roleName: z.string(), companyCode: z.string().nullable(), companyName: z.string().nullable(),
    currentRolePolicyVersion: integer, revokedBy: z.string().uuid().nullable(), revokedAt: z.string().datetime({ offset: true }).nullable(), revokedReason: z.string().nullable() }).nullable(),
});
export type IamMember = z.infer<typeof member>;
export type IamGrant = z.infer<typeof grant>;
const browserSession = z.object({ id: z.string().uuid(), userId: z.string().uuid(), membershipId: z.string().uuid(), displayName: z.string(),
  createdAt: z.string().datetime({ offset: true }), lastSeenAt: z.string().datetime({ offset: true }), idleExpiresAt: z.string().datetime({ offset: true }),
  absoluteExpiresAt: z.string().datetime({ offset: true }), state: z.enum(['active', 'expired', 'revoked']), version: integer,
  current: z.boolean(), revokedAt: z.string().datetime({ offset: true }).nullable(), revokedBy: z.string().uuid().nullable(), revokedReason: z.string().nullable() });
export type IamBrowserSession = z.infer<typeof browserSession>;

export async function browserSessions(base: string, mine: boolean, afterId: string | undefined, signal: AbortSignal) {
  return z.object({ items: z.array(browserSession), nextCursor: z.string().nullable() }).parse(
    (await apiFetch<unknown>(`${base}/iam/sessions`, { signal, query: { mine, afterId, limit: 50 } })).data);
}
export function revokeBrowserSession(base: string, current: IamBrowserSession, reason: string, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/sessions/${current.id}/revoke`, {
    method: 'POST', body: { reason }, ifMatch: `"${current.version}"`, sideEffect: true, idempotencyKey: key,
  }), browserSession);
}

export async function members(base: string, afterId: string | undefined, signal: AbortSignal) {
  return z.object({ items: z.array(member), nextCursor: z.string().nullable() }).parse((await apiFetch<unknown>(`${base}/iam/members`, { signal, query: { afterId } })).data);
}
export async function grants(base: string, afterId: string | undefined, signal: AbortSignal) {
  return z.object({ items: z.array(grant), nextCursor: z.string().nullable() }).parse((await apiFetch<unknown>(`${base}/iam/grants`, { signal, query: { afterId } })).data);
}
export function changeMemberState(base: string, current: IamMember, action: 'lock' | 'end', reason: string, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/members/${current.id}/${action}`, {
    method: 'POST', body: { reason }, ifMatch: `"${current.version}"`, sideEffect: true, idempotencyKey: key,
  }), member);
}
export function assignGrant(base: string, body: { membershipId: string; membershipVersion: number; roleId: string; rolePolicyVersion: number;
  companyId: string | null; effectiveFrom: string | null; effectiveTo: string | null; reason: string }, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/grants`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), grant);
}
export function reviewGrant(base: string, current: IamGrant, action: 'approve' | 'revoke', reason: string, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/grants/${current.id}/${action}`, {
    method: 'POST', body: { checksum: current.checksum, reason }, ifMatch: `"${current.version}"`, sideEffect: true, idempotencyKey: key,
  }), grant);
}

export async function roles(base: string, afterCode: string | undefined, signal: AbortSignal) {
  return z.object({ items: z.array(role), nextCursor: z.string().nullable() }).parse((await apiFetch<unknown>(`${base}/iam/roles`, { signal, query: { afterCode } })).data);
}
export async function getRole(base: string, id: string, signal: AbortSignal) {
  return role.parse((await apiFetch<unknown>(`${base}/iam/roles/${id}`, { signal })).data);
}
export async function permissionCatalog(base: string, signal: AbortSignal) {
  return z.array(z.object({ key: z.string(), capabilityId: z.string(), description: z.string(), sensitive: z.boolean() })).parse((await apiFetch<unknown>(`${base}/iam/permission-catalog`, { signal })).data);
}
export async function roleChanges(base: string, id: string, beforeRevision: string | undefined, signal: AbortSignal) {
  return z.object({ items: z.array(change), nextCursor: z.string().nullable() }).parse((await apiFetch<unknown>(`${base}/iam/roles/${id}/changes`, { signal, query: { beforeRevision } })).data);
}
async function decode<T>(request: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await request).data); }
  catch (error) { if (isApiError(error)) throw error; throw new ApiError({ kind: 'unknownOutcome', cause: error }); }
}
export function saveRole(base: string, current: IamRole | null, body: { code: string; name: string; permissions: string[]; reason: string }, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/roles${current ? `/${current.id}` : ''}`, {
    method: current ? 'PUT' : 'POST', body, ifMatch: current ? `"${current.version}"` : undefined, sideEffect: true, idempotencyKey: key,
  }), result);
}
export function approveRole(base: string, current: IamRole, revision: IamChange, reason: string, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/roles/${current.id}/changes/${revision.id}/approve`, {
    method: 'POST', body: { checksum: revision.checksum, reason }, ifMatch: `"${current.version}"`, sideEffect: true, idempotencyKey: key,
  }), result);
}
export function retireRole(base: string, current: IamRole, reason: string, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/roles/${current.id}/retire`, {
    method: 'POST', body: { reason }, ifMatch: `"${current.version}"`, sideEffect: true, idempotencyKey: key,
  }), role);
}

const invitation = z.object({
  id: z.string().uuid(), recipientEmail: z.string(), recipientDisplayName: z.string().nullable(), targetUserId: z.string().uuid().nullable(),
  initialRoleId: z.string().uuid().nullable(), initialRolePolicyVersion: integer.nullable(), initialCompanyId: z.string().uuid().nullable(),
  initialRequiresApproval: z.boolean(), effectiveFrom: z.string().datetime({ offset: true }), effectiveTo: z.string().datetime({ offset: true }).nullable(),
  expiresAt: z.string().datetime({ offset: true }), status: z.enum(['pending', 'accepted', 'revoked', 'expired']),
  invitedBy: z.string().uuid(), createdAt: z.string().datetime({ offset: true }), acceptedBy: z.string().uuid().nullable(),
  acceptedAt: z.string().datetime({ offset: true }).nullable(), membershipId: z.string().uuid().nullable(),
  revokedBy: z.string().uuid().nullable(), revokedAt: z.string().datetime({ offset: true }).nullable(), revokedReason: z.string().nullable(),
  version: integer, checksum: z.string(), reason: z.string(),
  display: z.object({ initialRoleCode: z.string().nullable(), initialRoleName: z.string().nullable(), initialCompanyCode: z.string().nullable(),
    initialCompanyName: z.string().nullable(), targetUserDisplayName: z.string().nullable(), invitedByDisplayName: z.string().nullable() }).nullable(),
});
const createdInvitation = z.object({ invitation, token: z.string().nullable(), acceptPath: z.string().nullable() });
const invitationPreview = z.object({
  invitationId: z.string().uuid(), tenantId: z.string().uuid(), tenantName: z.string(), recipientEmail: z.string(), recipientMatches: z.boolean(),
  expiresAt: z.string().datetime({ offset: true }), status: z.enum(['pending', 'accepted', 'revoked', 'expired']),
  initialRoleCode: z.string().nullable(), initialRoleName: z.string().nullable(), initialCompanyCode: z.string().nullable(),
  initialCompanyName: z.string().nullable(), initialRequiresApproval: z.boolean(), recovery: z.boolean(),
});
const acceptedInvitation = z.object({
  tenantId: z.string().uuid(), tenantName: z.string(), membershipId: z.string().uuid(), membershipState: z.string(), recovered: z.boolean(),
  initialGrantId: z.string().uuid().nullable(), initialGrantState: z.string().nullable(), initialGrantNote: z.string().nullable(),
});
export type IamInvitation = z.infer<typeof invitation>;
export type CreatedInvitation = z.infer<typeof createdInvitation>;
export type InvitationPreview = z.infer<typeof invitationPreview>;
export type AcceptedInvitation = z.infer<typeof acceptedInvitation>;

export async function invitations(base: string, afterId: string | undefined, signal: AbortSignal) {
  return z.object({ items: z.array(invitation), nextCursor: z.string().nullable() }).parse(
    (await apiFetch<unknown>(`${base}/iam/invitations`, { signal, query: { afterId, limit: 50 } })).data);
}
export function createInvitation(base: string, body: {
  recipientEmail: string; recipientDisplayName: string | null; targetMembershipId: string | null; targetMembershipVersion: number | null;
  initialRoleId: string | null; initialRolePolicyVersion: number | null; initialCompanyId: string | null;
  effectiveFrom: string | null; effectiveTo: string | null; expiresInHours: number; reason: string;
}, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/invitations`, { method: 'POST', body, sideEffect: true, idempotencyKey: key }), createdInvitation);
}
export function revokeInvitation(base: string, current: IamInvitation, reason: string, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/invitations/${current.id}/revoke`, {
    method: 'POST', body: { checksum: current.checksum, reason }, ifMatch: `"${current.version}"`, sideEffect: true, idempotencyKey: key,
  }), invitation);
}
export function previewInvitation(token: string, signal?: AbortSignal) {
  return decode(apiFetch<unknown>('/bff/invitations/preview', { method: 'POST', body: { token }, signal }), invitationPreview);
}
export function acceptInvitation(token: string) {
  return decode(apiFetch<unknown>('/bff/invitations/accept', { method: 'POST', body: { token } }), acceptedInvitation);
}

const authPolicy = z.object({
  requireMfaAdminFinance: z.boolean(), requireMfaAllUsers: z.boolean(), stepUpMaxAgeMinutes: integer,
  sessionIdleMinutes: integer, sessionAbsoluteHours: integer, policyVersion: integer, lastRevision: integer, version: integer,
});
const authPolicyChange = z.object({
  id: z.string().uuid(), revision: integer, basePolicyVersion: integer, requireMfaAdminFinance: z.boolean(),
  requireMfaAllUsers: z.boolean(), stepUpMaxAgeMinutes: integer, sessionIdleMinutes: integer, sessionAbsoluteHours: integer,
  requiresApproval: z.boolean(), status: z.string(), proposedBy: z.string().uuid(), approvedBy: z.string().uuid().nullable(),
  checksum: z.string(), reason: z.string(),
});
const authPolicyResult = z.object({ policy: authPolicy, change: authPolicyChange });
export type IamAuthPolicy = z.infer<typeof authPolicy>;
export type IamAuthPolicyChange = z.infer<typeof authPolicyChange>;

export async function getAuthPolicy(base: string, signal: AbortSignal) {
  return authPolicy.parse((await apiFetch<unknown>(`${base}/iam/auth-policy`, { signal })).data);
}
export async function listAuthPolicyChanges(base: string, beforeRevision: string | undefined, signal: AbortSignal) {
  return z.object({ items: z.array(authPolicyChange), nextCursor: z.string().nullable() }).parse(
    (await apiFetch<unknown>(`${base}/iam/auth-policy/changes`, { signal, query: { beforeRevision, limit: 50 } })).data);
}
export function saveAuthPolicy(base: string, current: IamAuthPolicy, body: {
  requireMfaAdminFinance: boolean; requireMfaAllUsers: boolean; stepUpMaxAgeMinutes: number;
  sessionIdleMinutes: number; sessionAbsoluteHours: number; reason: string;
}, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/auth-policy`, {
    method: 'PUT', body, ifMatch: `"${current.version}"`, sideEffect: true, idempotencyKey: key,
  }), authPolicyResult);
}
export function approveAuthPolicyChange(base: string, current: IamAuthPolicy, change: IamAuthPolicyChange, reason: string, key: string) {
  return decode(apiFetch<unknown>(`${base}/iam/auth-policy/changes/${change.id}/approve`, {
    method: 'POST', body: { checksum: change.checksum, reason }, ifMatch: `"${current.version}"`, sideEffect: true, idempotencyKey: key,
  }), authPolicyResult);
}
