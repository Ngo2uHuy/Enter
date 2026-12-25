import { useEffect, useState } from 'react';
import { createPortal } from 'react-dom';
import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router-dom';
import { BookOpen } from 'lucide-react';
import { companyBasePath } from '@erp/api-client';
import { Button } from '@erp/design-system';
import { apiFetch } from '../api/http';
import { useCompanyScope } from '../session/CompanyScope';

interface GuideItem {
  id: string;
  guideCode: string;
  moduleCode: string;
  title: string;
  contentMd: string;
  isPublished: boolean;
}

export function QuickGuideButton() {
  const scope = useCompanyScope();
  const [open, setOpen] = useState(false);
  const [filter, setFilter] = useState('');
  const canView = scope.can('cfg.guide.manage');
  const base = companyBasePath(scope.tenantId, scope.companyId);
  const navBase = `/t/${encodeURIComponent(scope.tenantId)}/c/${encodeURIComponent(scope.companyId)}`;

  const q = useQuery({
    queryKey: scope.key('vg', 'gui'),
    queryFn: async ({ signal }) => (await apiFetch<GuideItem[]>(`${base}/verp-gap/cfg/guides`, { signal })).data,
    enabled: canView && open,
  });

  useEffect(() => {
    if (!open) return;
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setOpen(false);
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [open]);

  if (!canView) return null;

  const items = (q.data ?? []).filter((g) => {
    const f = filter.trim().toLowerCase();
    if (!f) return true;
    return g.title.toLowerCase().includes(f) || g.moduleCode.toLowerCase().includes(f) || g.guideCode.toLowerCase().includes(f);
  });

  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        aria-label="Hướng dẫn sử dụng & SOP"
        title="Hướng dẫn sử dụng & SOP"
        className="inline-flex h-8 w-8 items-center justify-center rounded-control border border-line bg-surface text-fg-muted transition-colors hover:bg-muted hover:text-fg"
      >
        <BookOpen className="h-4 w-4" aria-hidden="true" />
      </button>

      {open &&
        typeof document !== 'undefined' &&
        createPortal(
          <div className="fixed inset-0 z-50 flex items-center justify-center p-4">
            <button
              type="button"
              aria-label="Đóng hướng dẫn"
              onClick={() => setOpen(false)}
              className="fixed inset-0 bg-black/50"
            />
            <div
              role="dialog"
              aria-modal="true"
              aria-label="Kho hướng dẫn sử dụng & Quy trình SOP"
              className="relative z-10 w-full max-w-2xl rounded-surface border border-line bg-surface shadow-xl"
            >
              <div className="flex items-center justify-between border-b border-line px-4 py-3">
                <div>
                  <h2 className="text-sm font-semibold text-fg">Kho hướng dẫn sử dụng & Quy trình SOP</h2>
                  <p className="text-xs text-fg-muted">Tra cứu nhanh quy trình vận hành theo từng phân hệ</p>
                </div>
                <Button variant="secondary" onClick={() => setOpen(false)}>Đóng</Button>
              </div>
              <div className="space-y-3 p-4">
                <input
                  className="h-9 w-full rounded-control border border-line bg-surface px-3 text-sm text-fg focus:border-accent focus:outline-none"
                  placeholder="Tìm theo phân hệ (INV, HRM, MFG...) hoặc tiêu đề SOP…"
                  value={filter}
                  onChange={(e) => setFilter(e.target.value)}
                />
                <div className="max-h-96 space-y-3 overflow-y-auto">
                  {items.length === 0 ? (
                    <p className="py-6 text-center text-sm text-fg-muted">Chưa có tài liệu hướng dẫn phù hợp.</p>
                  ) : (
                    items.map((g) => (
                      <article key={g.id} className="rounded-surface border border-line bg-muted/30 p-3.5">
                        <div className="flex items-center justify-between gap-2">
                          <h3 className="text-sm font-semibold text-fg">{g.title}</h3>
                          <span className="rounded border border-line bg-surface px-2 py-0.5 font-mono text-[11px] font-medium text-fg-muted">
                            {g.moduleCode} • {g.guideCode}
                          </span>
                        </div>
                        <pre className="mt-2 whitespace-pre-wrap font-sans text-xs leading-relaxed text-fg-muted">
                          {g.contentMd}
                        </pre>
                      </article>
                    ))
                  )}
                </div>
                <div className="flex justify-end border-t border-line pt-3">
                  <Link
                    to={`${navBase}/configuration/barcode-guides`}
                    onClick={() => setOpen(false)}
                    className="text-xs font-medium text-accent hover:underline"
                  >
                    Thêm hoặc chỉnh sửa tài liệu SOP →
                  </Link>
                </div>
              </div>
            </div>
          </div>,
          document.body,
        )}
    </>
  );
}
