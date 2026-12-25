import { Search, X } from 'lucide-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import type { RouteDef } from '../routes/registry';

export function CommandPalette({ base, routes }: { base: string; routes: readonly RouteDef[] }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  const [query, setQuery] = useState('');
  const [activeIdx, setActiveIdx] = useState(0);
  const inputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setOpen((v) => !v);
      } else if (e.key === 'Escape') {
        setOpen(false);
      }
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  useEffect(() => {
    if (open) {
      setTimeout(() => inputRef.current?.focus(), 20);
    }
  }, [open]);

  const results = useMemo(() => {
    const q = query.trim().toLowerCase();
    const list = routes.map((r) => ({
      route: r,
      title: t(`routes.${r.capability}:${r.path}`),
      moduleName: t(`modules.${r.module}`),
    }));
    if (!q) return list.slice(0, 12);
    return list
      .filter((x) =>
        x.title.toLowerCase().includes(q)
        || x.moduleName.toLowerCase().includes(q)
        || x.route.capability.toLowerCase().includes(q)
        || x.route.path.toLowerCase().includes(q))
      .slice(0, 15);
  }, [query, routes, t]);

  const safeIdx = results.length > 0 ? Math.min(activeIdx, results.length - 1) : 0;

  function go(r: RouteDef) {
    setOpen(false);
    setQuery('');
    void navigate(`${base}/${r.path}`);
  }

  return (
    <>
      <button
        type="button"
        onClick={() => setOpen(true)}
        className="hidden h-9 items-center gap-2 rounded-control border border-line bg-muted/60 px-3 text-xs text-fg-muted transition-colors hover:border-fg-muted hover:text-fg lg:inline-flex"
        aria-label="Tìm nhanh chức năng (Ctrl+K)"
      >
        <Search className="size-3.5" strokeWidth={1.75} aria-hidden />
        <span>Tìm nhanh chức năng...</span>
        <kbd className="rounded border border-line bg-surface px-1.5 py-0.5 font-mono text-[10px]">Ctrl+K</kbd>
      </button>

      {open ? (
        <div role="dialog" aria-modal="true" aria-label="Tìm nhanh chức năng" className="fixed inset-0 z-50 flex items-start justify-center px-4 pt-20">
          <button
            type="button"
            aria-label="Đóng hộp tìm kiếm"
            onClick={() => setOpen(false)}
            className="fixed inset-0 bg-slate-950/40 backdrop-blur-xs"
          />
          <div className="relative z-10 w-full max-w-xl overflow-hidden rounded-surface border border-line bg-surface shadow-2xl">
            <div className="flex items-center gap-2 border-b border-line px-3.5 py-2.5">
              <Search className="size-4 shrink-0 text-fg-muted" aria-hidden />
              <input
                ref={inputRef}
                value={query}
                onChange={(e) => { setQuery(e.target.value); setActiveIdx(0); }}
                onKeyDown={(e) => {
                  if (e.key === 'ArrowDown') { e.preventDefault(); setActiveIdx((i) => Math.min(i + 1, results.length - 1)); }
                  if (e.key === 'ArrowUp') { e.preventDefault(); setActiveIdx((i) => Math.max(i - 1, 0)); }
                  if (e.key === 'Enter' && results[safeIdx]) { e.preventDefault(); go(results[safeIdx].route); }
                }}
                placeholder="Gõ tên màn hình, phân hệ hoặc mã chức năng (vd: nghỉ phép, BOM, P&L, AQL)..."
                className="w-full bg-transparent text-sm text-fg outline-none placeholder:text-fg-muted"
              />
              <button type="button" onClick={() => setOpen(false)} className="rounded p-1 text-fg-muted hover:bg-muted">
                <X className="size-4" />
              </button>
            </div>
            <ul className="max-h-80 overflow-y-auto py-1.5">
              {results.length === 0 ? (
                <li className="px-4 py-6 text-center text-sm text-fg-muted">Không tìm thấy chức năng phù hợp.</li>
              ) : results.map((item, idx) => (
                <li key={item.route.path}>
                  <button
                    type="button"
                    onClick={() => go(item.route)}
                    onMouseEnter={() => setActiveIdx(idx)}
                    className={`flex w-full items-center justify-between gap-3 px-4 py-2 text-left text-sm transition-colors ${idx === safeIdx ? 'bg-accent-soft text-accent' : 'text-fg hover:bg-muted/60'}`}
                  >
                    <span className="font-medium">{item.title}</span>
                    <span className="flex shrink-0 items-center gap-2 text-xs text-fg-muted">
                      <span>{item.moduleName}</span>
                      <span className="rounded bg-muted px-1.5 py-0.5 font-mono text-[11px]">{item.route.capability}</span>
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          </div>
        </div>
      ) : null}
    </>
  );
}
