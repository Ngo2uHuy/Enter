import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { Bell } from 'lucide-react';
import { companyBasePath } from '@erp/api-client';
import { apiFetch } from '../api/http';
import { useCompanyScope } from '../session/CompanyScope';
import { StatusBadge } from '../operations/uiHelpers';

interface NotifyItem {
  id: string;
  title: string;
  body: string;
  severity: string;
  refRoute: string | null;
  isRead: boolean;
  createdAt: string;
  version: number;
}

export function NotificationBell() {
  const scope = useCompanyScope();
  const qc = useQueryClient();
  const [open, setOpen] = useState(false);
  const canView = scope.can('cfg.barcode_notify.manage');
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const navBase = `/t/${encodeURIComponent(scope.tenantId)}/c/${encodeURIComponent(scope.companyId)}`;

  const q = useQuery({
    queryKey: scope.key('vg', 'not'),
    queryFn: async ({ signal }) => (await apiFetch<NotifyItem[]>(`${base}/verp-gap/cfg/notifications`, { signal })).data,
    enabled: canView,
    refetchInterval: 60_000,
  });

  const readMut = useMutation({
    mutationFn: (n: NotifyItem) =>
      apiFetch(`${base}/verp-gap/cfg/notifications/${n.id}/read`, {
        method: 'POST',
        idempotencyKey: crypto.randomUUID(),
        ifMatch: `"${n.version}"`,
      }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: scope.key('vg', 'not') }),
  });

  if (!canView) return null;

  const items = q.data ?? [];
  const unread = items.filter((n) => !n.isRead).length;

  return (
    <div className="relative">
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-label="Thông báo hệ thống"
        className="relative inline-flex h-8 w-8 items-center justify-center rounded-control border border-line bg-surface text-fg-muted transition-colors hover:bg-muted hover:text-fg"
      >
        <Bell className="h-4 w-4" aria-hidden="true" />
        {unread > 0 && (
          <span className="absolute -right-1 -top-1 inline-flex h-4 min-w-4 items-center justify-center rounded-full bg-rose-600 px-1 text-[10px] font-bold text-white tabular-nums">
            {unread > 9 ? '9+' : unread}
          </span>
        )}
      </button>

      {open && (
        <>
          <button
            type="button"
            aria-label="Đóng thông báo"
            className="fixed inset-0 z-40 cursor-default bg-transparent"
            onClick={() => setOpen(false)}
          />
          <div className="absolute right-0 top-10 z-50 w-80 sm:w-96 rounded-surface border border-line bg-surface shadow-xl">
            <div className="flex items-center justify-between border-b border-line px-4 py-2.5">
              <span className="text-xs font-semibold text-fg">Thông báo vận hành ({unread} chưa đọc)</span>
              <Link
                to={`${navBase}/configuration/barcode-guides`}
                onClick={() => setOpen(false)}
                className="text-xs font-medium text-accent hover:underline"
              >
                Quản lý tất cả
              </Link>
            </div>
            <div className="max-h-80 overflow-y-auto divide-y divide-line">
              {items.length === 0 ? (
                <p className="p-4 text-center text-xs text-fg-muted">Chưa có thông báo mới.</p>
              ) : (
                items.slice(0, 8).map((n) => (
                  <div key={n.id} className={`p-3 text-xs ${n.isRead ? 'opacity-70' : 'bg-accent/5'}`}>
                    <div className="flex items-start justify-between gap-2">
                      <span className="font-semibold text-fg">{n.title}</span>
                      <StatusBadge status={n.severity === 'urgent' ? 'critical' : n.severity === 'warning' ? 'pending' : 'active'} />
                    </div>
                    <p className="mt-1 text-fg-muted">{n.body}</p>
                    <div className="mt-2 flex items-center justify-between">
                      {n.refRoute ? (
                        <Link
                          to={`${navBase}${n.refRoute.startsWith('/') ? n.refRoute : `/${n.refRoute}`}`}
                          onClick={() => setOpen(false)}
                          className="font-medium text-accent hover:underline"
                        >
                          Mở màn hình →
                        </Link>
                      ) : <span />}
                      {!n.isRead && (
                        <button
                          type="button"
                          onClick={() => readMut.mutate(n)}
                          className="text-fg-muted hover:text-fg underline"
                        >
                          Đánh dấu đã đọc
                        </button>
                      )}
                    </div>
                  </div>
                ))
              )}
            </div>
          </div>
        </>
      )}
    </div>
  );
}
