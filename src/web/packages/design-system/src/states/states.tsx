import { Loader2, Lock, SearchX } from 'lucide-react';
import type { ReactNode } from 'react';
import { Button } from '../components/Button';
import { Notice } from '../components/Notice';
import { cn } from '../lib/cn';
import { useDsMessages } from '../lib/messages';

/** Hình dạng tối thiểu của RFC 9457 mà UI cần; khớp ProblemDetails của api-client. */
export interface ProblemDetailsLike {
  title?: string;
  detail?: string;
  status?: number;
  code?: string;
  correlationId?: string;
  errors?: ReadonlyArray<{ field: string; message: string }>;
}

const box = 'flex flex-col items-center justify-center gap-2 px-4 py-10 text-center';

export function LoadingState({ label, className }: { label?: string; className?: string }) {
  const m = useDsMessages();
  return (
    <div role="status" aria-live="polite" className={cn(box, 'text-fg-muted', className)}>
      <Loader2 className="size-5 animate-spin motion-reduce:animate-none" aria-hidden />
      <span>{label ?? m.loading}</span>
    </div>
  );
}

export function EmptyState({
  title, description, filtered, action, className,
}: { title?: string; description?: string; filtered?: boolean; action?: ReactNode; className?: string }) {
  const m = useDsMessages();
  return (
    <div className={cn(box, className)}>
      <SearchX className="size-5 text-fg-muted" aria-hidden />
      <p className="font-medium">{title ?? (filtered ? m.noResults : m.emptyTitle)}</p>
      {!filtered || description ? <p className="max-w-md text-fg-muted">{description ?? m.emptyDescription}</p> : null}
      {action}
    </div>
  );
}

/** Không hiển thị stack trace; chỉ title/detail/code/correlation từ ProblemDetails. */
export function ErrorState({
  problem, title, onRetry, className,
}: { problem?: ProblemDetailsLike | null; title?: string; onRetry?: () => void; className?: string }) {
  const m = useDsMessages();
  return (
    <Notice
      tone="danger"
      className={className}
      title={problem?.title ?? title ?? m.errorTitle}
      actions={onRetry ? <Button onClick={onRetry}>{m.retry}</Button> : undefined}
    >
      {problem?.detail ? <p>{problem.detail}</p> : null}
      {problem?.errors?.length ? (
        <ul className="mt-1 list-disc pl-4">
          {problem.errors.map((e, i) => <li key={`${e.field}-${i}`}>{e.message}</li>)}
        </ul>
      ) : null}
      {problem?.correlationId ? (
        <p className="mt-1 text-xs">{m.correlationId}: <span className="font-mono">{problem.correlationId}</span></p>
      ) : null}
    </Notice>
  );
}

/** 409 (xung đột nghiệp vụ) / 412 (If-Match cũ): luôn dẫn tới tải lại, không ghi đè âm thầm. */
export function ConflictState({
  problem, onReload, children, className,
}: { problem?: ProblemDetailsLike | null; onReload?: () => void; children?: ReactNode; className?: string }) {
  const m = useDsMessages();
  return (
    <Notice
      tone="warning"
      className={className}
      title={m.conflictTitle}
      actions={onReload ? <Button onClick={onReload}>{m.conflictAction}</Button> : undefined}
    >
      <p>{problem?.detail ?? m.conflictDescription}</p>
      {children}
      {problem?.correlationId ? (
        <p className="mt-1 text-xs">{m.correlationId}: <span className="font-mono">{problem.correlationId}</span></p>
      ) : null}
    </Notice>
  );
}

/** Timeout/mạng đứt khi mutation: kết quả chưa biết, phải truy vấn operation status trước retry. */
export function PendingState({
  onCheckStatus, checking, children, className,
}: { onCheckStatus?: () => void; checking?: boolean; children?: ReactNode; className?: string }) {
  const m = useDsMessages();
  return (
    <Notice
      tone="info"
      className={className}
      title={m.pendingTitle}
      actions={onCheckStatus ? <Button pending={checking} onClick={onCheckStatus}>{m.pendingAction}</Button> : undefined}
    >
      <p>{m.pendingDescription}</p>
      {children}
    </Notice>
  );
}

/** Không nhận/hiển thị tiêu đề, tổng tiền hay metadata của tài liệu bị cấm (EXPERIENCE UX-R05). */
export function PermissionDeniedState({ className }: { className?: string }) {
  const m = useDsMessages();
  return (
    <div role="alert" className={cn(box, className)}>
      <Lock className="size-5 text-fg-muted" aria-hidden />
      <p className="font-medium">{m.deniedTitle}</p>
      <p className="max-w-md text-fg-muted">{m.deniedDescription}</p>
    </div>
  );
}
