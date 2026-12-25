import { useCallback, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { z } from 'zod';
import { Button, Dialog } from '@erp/design-system';
import i18n from '../i18n';

export interface PagedResponse<T> {
  items: T[];
  nextCursor: string | null;
}

export function unwrapPage<T>(data: PagedResponse<T> | T[] | undefined): PagedResponse<T> {
  if (!data) return { items: [], nextCursor: null };
  if (Array.isArray(data)) return { items: data, nextCursor: null };
  return { items: data.items ?? [], nextCursor: data.nextCursor ?? null };
}

export function useServerPagination(initialLimit = 50) {
  const [cursor, setCursor] = useState<string | null>(null);
  const [limit, setLimitState] = useState<number>(initialLimit);
  const [searchInput, setSearchInput] = useState('');
  const [appliedSearch, setAppliedSearch] = useState('');

  const submitSearch = useCallback(() => {
    setCursor(null);
    setAppliedSearch(searchInput.trim());
  }, [searchInput]);

  const clearSearch = useCallback(() => {
    setSearchInput('');
    setAppliedSearch('');
    setCursor(null);
  }, []);

  const setLimit = useCallback((next: number) => {
    setLimitState(next);
    setCursor(null);
  }, []);

  const nextPage = useCallback((nextCursor: string | null) => {
    if (nextCursor) setCursor(nextCursor);
  }, []);

  const firstPage = useCallback(() => {
    setCursor(null);
  }, []);

  const toUrl = useCallback(
    (path: string, extra?: Record<string, string | undefined | null>) => {
      const qs = new URLSearchParams();
      qs.set('limit', String(limit));
      if (cursor) qs.set('cursor', cursor);
      if (appliedSearch) qs.set('q', appliedSearch);
      if (extra) {
        for (const [k, v] of Object.entries(extra)) {
          if (v !== undefined && v !== null && v !== '') qs.set(k, v);
        }
      }
      const sep = path.includes('?') ? '&' : '?';
      return `${path}${sep}${qs.toString()}`;
    },
    [cursor, limit, appliedSearch],
  );

  return {
    cursor,
    limit,
    searchInput,
    appliedSearch,
    setSearchInput,
    submitSearch,
    clearSearch,
    setLimit,
    nextPage,
    firstPage,
    toUrl,
    queryKeyParts: [limit, cursor ?? '', appliedSearch] as const,
  };
}

export type ServerPaginationState = ReturnType<typeof useServerPagination>;

export function PaginationSearch({
  paging,
  placeholder,
}: {
  paging: ServerPaginationState;
  placeholder?: string;
}) {
  const { t } = useTranslation();
  return (
    <form
      className="flex items-center gap-1.5"
      onSubmit={(e) => {
        e.preventDefault();
        paging.submitSearch();
      }}
    >
      <input
        className="h-8 w-48 sm:w-56 rounded-control border border-line bg-surface px-3 text-xs text-fg focus:border-accent focus:outline-none"
        value={paging.searchInput}
        onChange={(e) => paging.setSearchInput(e.target.value)}
        placeholder={placeholder ?? t('opsUi.paging.searchPlaceholder')}
      />
      <Button type="submit" variant="secondary" className="h-8 px-2.5 text-xs">
        {t('opsUi.paging.search')}
      </Button>
      {paging.appliedSearch ? (
        <Button type="button" variant="ghost" className="h-8 px-2 text-xs" onClick={paging.clearSearch}>
          {t('opsUi.paging.clear')}
        </Button>
      ) : null}
    </form>
  );
}

export function PaginationBar({
  paging,
  count,
  nextCursor,
  loading,
}: {
  paging: ServerPaginationState;
  count: number;
  nextCursor: string | null;
  loading?: boolean;
}) {
  const { t } = useTranslation();
  return (
    <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-line pt-3 text-xs text-fg-muted">
      <div className="flex items-center gap-3">
        <span>{t('opsUi.paging.showingCount', { count })}</span>
        <label className="inline-flex items-center gap-1.5">
          <span>{t('opsUi.paging.pageSize')}</span>
          <select
            className="h-7 rounded-control border border-line bg-surface px-2 text-xs text-fg"
            value={paging.limit}
            onChange={(e) => paging.setLimit(parseInt(e.target.value, 10) || 50)}
          >
            <option value={20}>20</option>
            <option value={50}>50</option>
            <option value={100}>100</option>
          </select>
        </label>
      </div>
      <div className="flex items-center gap-2">
        {paging.cursor ? (
          <Button type="button" variant="secondary" className="h-8 px-2.5 text-xs" disabled={loading} onClick={paging.firstPage}>
            {t('ux.firstPage')}
          </Button>
        ) : null}
        {nextCursor ? (
          <Button type="button" variant="secondary" className="h-8 px-2.5 text-xs" disabled={loading} onClick={() => paging.nextPage(nextCursor)}>
            {t('ux.nextPage')}
          </Button>
        ) : null}
      </div>
    </div>
  );
}

export interface PendingConfirmation {
  title: string;
  description: string;
  confirmLabel?: string;
  danger?: boolean;
  onConfirm: () => void;
}

export function ConfirmActionDialog({
  pending,
  busy,
  onClose,
}: {
  pending: PendingConfirmation | null;
  busy?: boolean;
  onClose: () => void;
}) {
  const { t } = useTranslation();
  return (
    <Dialog
      open={pending !== null}
      onOpenChange={(open) => {
        if (!open && !busy) onClose();
      }}
      title={pending?.title ?? t('opsUi.confirm.defaultTitle')}
      description={pending?.description}
      footer={
        <>
          <Button type="button" variant="secondary" disabled={busy} onClick={onClose}>
            {t('common.cancel')}
          </Button>
          <Button
            type="button"
            variant={pending?.danger ? 'danger' : 'primary'}
            pending={busy}
            onClick={() => {
              if (!pending) return;
              pending.onConfirm();
              onClose();
            }}
          >
            {pending?.confirmLabel ?? t('opsUi.confirm.confirm')}
          </Button>
        </>
      }
    />
  );
}

export function zodValidate<T>(schema: z.ZodType<T>, input: unknown): { ok: true; data: T } | { ok: false; errors: string[] } {
  const parsed = schema.safeParse(input);
  if (parsed.success) return { ok: true, data: parsed.data };
  return {
    ok: false,
    errors: parsed.error.issues.map((i) => (i.path.length ? `${i.path.join('.')}: ${i.message}` : i.message)),
  };
}

export function ValidationErrorBanner({ errors }: { errors: string[] }) {
  const { t } = useTranslation();
  if (errors.length === 0) return null;
  return (
    <div role="alert" className="mt-3 rounded-surface border border-danger-line bg-danger-soft/50 px-3 py-2 text-xs text-danger">
      <p className="font-semibold">{t('opsUi.validation.heading')}</p>
      <ul className="mt-1 list-disc pl-4 space-y-0.5">
        {errors.map((err, idx) => (
          <li key={idx}>{err}</li>
        ))}
      </ul>
    </div>
  );
}

export function translateStatus(status: string | null | undefined, _lang?: string): string {
  if (!status) return '—';
  return i18n.t(`opsUi.status.${status.toLowerCase()}`, { defaultValue: status });
}

export function StatusBadge({ status }: { status: string | null | undefined }) {
  const { t } = useTranslation();
  const key = (status ?? '').toLowerCase();
  const tone =
    ['approved', 'confirmed', 'accounting_confirmed', 'posted', 'active', 'fulfilled', 'done', 'completed', 'resolved', 'verified_closed', 'converted_po', 'closed', 'passed', 'full'].includes(key)
      ? 'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-950/50 dark:text-emerald-300 dark:border-emerald-800'
      : ['submitted', 'pending', 'pending_approval', 'assigned', 'quoted', 'checked', 'open', 'scheduled', 'in_progress', 'counting', 'partial'].includes(key)
        ? 'bg-amber-50 text-amber-700 border-amber-200 dark:bg-amber-950/50 dark:text-amber-300 dark:border-amber-800'
        : ['rejected', 'cancelled', 'quarantine', 'failed', 'critical'].includes(key)
          ? 'bg-rose-50 text-rose-700 border-rose-200 dark:bg-rose-950/50 dark:text-rose-300 dark:border-rose-800'
          : 'bg-muted text-fg-muted border-line';

  const label = status ? t(`opsUi.status.${key}`, { defaultValue: status }) : '—';

  return (
    <span className={`inline-flex items-center rounded-full border px-2.5 py-0.5 text-xs font-medium whitespace-nowrap ${tone}`}>
      {label}
    </span>
  );
}

export function FormField({ label, children, className = '' }: { label: string; children: ReactNode; className?: string }) {
  return (
    <label className={`flex flex-col gap-1 text-xs font-medium text-fg-muted ${className}`}>
      <span>{label}</span>
      {children}
    </label>
  );
}

export function SectionCard({
  title,
  count,
  subtitle,
  action,
  children,
}: {
  title: string;
  count?: number;
  subtitle?: string;
  action?: ReactNode;
  children: ReactNode;
}) {
  return (
    <section className="rounded-surface border border-line bg-surface shadow-2xs">
      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-line px-4 py-3">
        <div>
          <div className="flex items-center gap-2">
            <h2 className="text-sm font-semibold text-fg">{title}</h2>
            {count !== undefined ? (
              <span className="rounded-full bg-muted px-2 py-0.5 text-xs font-medium text-fg-muted tabular-nums">{count}</span>
            ) : null}
          </div>
          {subtitle ? <p className="mt-0.5 text-xs text-fg-muted">{subtitle}</p> : null}
        </div>
        {action ? <div className="flex items-center gap-2">{action}</div> : null}
      </div>
      <div className="p-4">{children}</div>
    </section>
  );
}

export const inputCls = 'h-9 w-full rounded-control border border-line bg-surface px-3 text-sm text-fg focus:border-accent focus:outline-none';
export const tableWrapCls = 'overflow-x-auto rounded-surface border border-line bg-surface';
export const thCls = 'px-3 py-2.5 text-left text-xs font-semibold uppercase tracking-wide text-fg-muted bg-muted/50';
export const thRightCls = 'px-3 py-2.5 text-right text-xs font-semibold uppercase tracking-wide text-fg-muted bg-muted/50';
