import { z } from 'zod';
import { apiFetch } from '../api/http';
import { ApiError, isApiError } from '../api/problem';

const int = z.number().int().nonnegative().refine(Number.isSafeInteger);
const lead = z.object({ id: z.guid(), leadCode: z.string(), fullName: z.string(), companyName: z.string().nullable(), email: z.string().nullable(), sourceChannel: z.string(), status: z.string(), version: int });
const contact = z.object({ id: z.guid(), partyId: z.guid(), fullName: z.string(), email: z.string().nullable(), marketingConsent: z.boolean(), optOut: z.boolean(), version: int });
const opp = z.object({ id: z.guid(), oppCode: z.string(), partyId: z.guid(), title: z.string(), stage: z.string(), probabilityPct: z.string(), expectedAmount: z.string(), currencyCode: z.string(), expectedCloseDate: z.string(), version: int });
const act = z.object({ id: z.guid(), subjectType: z.string(), activityType: z.string(), title: z.string(), dueAt: z.string(), timezone: z.string(), status: z.string(), version: int });
const insDecl = z.object({ id: z.guid(), periodYm: z.string(), declarationType: z.string(), employeeExternalRef: z.string(), maskedNationalId: z.string(), salaryBasis: z.string(), bhxhAmount: z.string(), bhytAmount: z.string(), bhtnAmount: z.string(), kpcdAmount: z.string(), status: z.string(), version: int });
const savedRep = z.object({ id: z.guid(), code: z.string(), name: z.string(), sourceModule: z.string(), asOfMode: z.string(), status: z.string(), version: int });
const dashCfg = z.object({ id: z.guid(), roleCode: z.string(), title: z.string(), freshnessSlaSeconds: int, status: z.string(), updatedAt: z.string(), version: int });
const cmsPage = z.object({ id: z.guid(), slug: z.string(), locale: z.string(), pageKind: z.string(), title: z.string(), canonicalUrl: z.string(), indexable: z.boolean(), revisionNo: int, status: z.string(), version: int });
const redirect = z.object({ id: z.guid(), sourcePath: z.string(), targetPath: z.string().nullable(), statusCode: int, isActive: z.boolean(), version: int });
const seoGov = z.object({ id: z.guid(), robotsTxt: z.string(), privateRoutePrefixes: z.array(z.string()), allowedQueryParams: z.array(z.string()), analyticsConsentRequired: z.boolean(), cachePurgedAt: z.string().nullable(), version: int }).nullable();

async function decode<T>(req: ReturnType<typeof apiFetch<unknown>>, schema: z.ZodType<T>): Promise<T> {
  try { return schema.parse((await req).data); }
  catch (e) { if (isApiError(e)) throw e; throw new ApiError({ kind: 'unknownOutcome', cause: e }); }
}
const list = <T extends z.ZodTypeAny>(s: T) => z.object({ items: z.array(s) });

export const listLeads = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/crm/leads`, { signal }), list(lead));
export const listContacts = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/crm/contacts`, { signal }), list(contact));
export const listOpportunities = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/crm/opportunities`, { signal }), list(opp));
export const listActivities = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/crm/activities`, { signal }), list(act));
export const listInsuranceDeclarations = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/payroll/insurance/declarations`, { signal }), list(insDecl));
export const listSavedReports = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/analytics/reports`, { signal }), list(savedRep));
export const listDashboards = (c: string, signal: AbortSignal) => decode(apiFetch(`${c}/analytics/dashboards`, { signal }), list(dashCfg));
export const listWebPages = (t: string, signal: AbortSignal) => decode(apiFetch(`${t}/web/pages`, { signal }), list(cmsPage));
export const listWebRedirects = (t: string, signal: AbortSignal) => decode(apiFetch(`${t}/web/redirects`, { signal }), list(redirect));
export const getWebSeoGovernance = (t: string, signal: AbortSignal) => decode(apiFetch(`${t}/web/governance`, { signal }), seoGov);
