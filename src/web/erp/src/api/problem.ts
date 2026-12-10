import type { ProblemDetails } from '@erp/api-client';

export type ApiErrorKind =
  | 'unauthenticated' // 401
  | 'forbidden' // 403
  | 'notFound' // 404 (cũng dùng cho resource ngoài scope)
  | 'conflict' // 409
  | 'preconditionFailed' // 412 (If-Match cũ)
  | 'validation' // 400/422
  | 'rateLimited' // 429
  | 'server' // 5xx
  | 'unknownOutcome' // timeout/mạng đứt khi mutation: có thể đã xử lý
  | 'network'
  | 'http';

export class ApiError extends Error {
  readonly kind: ApiErrorKind;
  readonly status: number | null;
  readonly problem: ProblemDetails | null;
  readonly correlationId: string | null;
  readonly retryAfterSeconds: number | null;

  constructor(init: {
    kind: ApiErrorKind; status?: number | null; problem?: ProblemDetails | null;
    correlationId?: string | null; retryAfterSeconds?: number | null; cause?: unknown;
  }) {
    super(init.problem?.title ?? init.problem?.detail ?? init.kind, { cause: init.cause });
    this.name = 'ApiError';
    this.kind = init.kind;
    this.status = init.status ?? null;
    this.problem = init.problem ?? null;
    this.correlationId = init.correlationId ?? init.problem?.correlationId ?? null;
    this.retryAfterSeconds = init.retryAfterSeconds ?? null;
  }

  /** Dạng ProblemDetails cho ErrorState/ConflictState, luôn kèm correlation id nếu có. */
  toProblem(): ProblemDetails {
    return { ...this.problem, correlationId: this.correlationId ?? undefined };
  }
}

export const isApiError = (e: unknown): e is ApiError => e instanceof ApiError;

/** Mutation 5xx hoặc claim đang chạy/mất lease có thể đã commit; giữ payload/key tới khi biết outcome. */
export const isUncertainMutationOutcome = (error: unknown): error is ApiError => isApiError(error)
  && (error.kind === 'unknownOutcome' || error.kind === 'server' || [
    'platform.transaction.outcome_unknown', 'platform.idempotency.in_progress', 'platform.idempotency.claim_lost',
  ].includes(error.problem?.code ?? ''));

export function kindFromStatus(status: number): ApiErrorKind {
  if (status === 401) return 'unauthenticated';
  if (status === 403) return 'forbidden';
  if (status === 404) return 'notFound';
  if (status === 409) return 'conflict';
  if (status === 412) return 'preconditionFailed';
  if (status === 400 || status === 422) return 'validation';
  if (status === 429) return 'rateLimited';
  if (status >= 500) return 'server';
  return 'http';
}

/** 409/412 -> ConflictState; mọi lỗi khác -> ErrorState. */
export const isConflictError = (e: unknown): e is ApiError =>
  isApiError(e) && (e.kind === 'conflict' || e.kind === 'preconditionFailed');

export async function readProblem(res: Response): Promise<ProblemDetails | null> {
  const ct = res.headers.get('content-type') ?? '';
  if (!ct.includes('json')) return null;
  try {
    const body: unknown = await res.json();
    return body && typeof body === 'object' ? (body as ProblemDetails) : null;
  } catch {
    return null;
  }
}
