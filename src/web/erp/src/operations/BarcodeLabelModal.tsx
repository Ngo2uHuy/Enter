import { Button } from '@erp/design-system';

export interface BarcodeLabelData {
  code: string;
  title: string;
  subtitle?: string;
  details: ReadonlyArray<{ label: string; value: string }>;
}

/** Tạo mẫu vạch mã Code128 trực quan xác định từ chuỗi mã. */
function buildBars(code: string): number[] {
  const bars: number[] = [2, 1, 1, 2, 1, 1];
  for (let i = 0; i < code.length; i++) {
    const c = code.charCodeAt(i);
    bars.push((c % 3) + 1, ((c >> 2) % 2) + 1, ((c >> 4) % 3) + 1, 1);
  }
  bars.push(2, 1, 2, 1, 2);
  return bars;
}

/** Tạo ma trận QR 15x15 trực quan xác định từ chuỗi mã (có 3 ô định vị góc). */
function buildQrCells(code: string): boolean[][] {
  const n = 15;
  const grid: boolean[][] = Array.from({ length: n }, () => Array.from({ length: n }, () => false));
  const drawFinder = (ox: number, oy: number) => {
    for (let y = 0; y < 5; y++) {
      for (let x = 0; x < 5; x++) {
        const border = x === 0 || y === 0 || x === 4 || y === 4;
        const center = x === 2 && y === 2;
        grid[oy + y]![ox + x] = border || center;
      }
    }
  };
  drawFinder(0, 0);
  drawFinder(n - 5, 0);
  drawFinder(0, n - 5);

  let hash = 2166136261;
  for (let i = 0; i < code.length; i++) {
    hash ^= code.charCodeAt(i);
    hash = Math.imul(hash, 16777619);
  }
  for (let y = 0; y < n; y++) {
    for (let x = 0; x < n; x++) {
      const inFinder = (x < 6 && y < 6) || (x >= n - 6 && y < 6) || (x < 6 && y >= n - 6);
      if (inFinder) continue;
      hash ^= (x * 31 + y * 17) & 0xff;
      hash = Math.imul(hash, 16777619);
      grid[y]![x] = (hash & 1) === 1;
    }
  }
  return grid;
}

export function BarcodeLabelModal({
  label,
  onClose,
}: {
  label: BarcodeLabelData | null;
  onClose: () => void;
}) {
  if (!label) return null;

  const bars = buildBars(label.code);
  const barRects = bars.reduce<Array<{ x: number; w: number; dark: boolean }>>((acc, w, idx) => {
    const prev = acc.length > 0 ? acc[acc.length - 1]! : null;
    const x = prev ? prev.x + prev.w : 0;
    return [...acc, { x, w: w * 2, dark: idx % 2 === 0 }];
  }, []);
  const totalBarW = barRects.length > 0 ? barRects[barRects.length - 1]!.x + barRects[barRects.length - 1]!.w : 100;
  const qr = buildQrCells(label.code);

  return (
    <div className="erp-print-overlay fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4">
      <div className="erp-print-dialog w-full max-w-md space-y-3">
        <div className="erp-no-print flex items-center justify-between rounded-surface border border-line bg-surface px-4 py-3 shadow-md">
          <span className="text-sm font-semibold text-fg">In tem nhãn QR / Mã vạch</span>
          <div className="flex items-center gap-2">
            <Button variant="primary" onClick={() => window.print()}>In tem</Button>
            <Button variant="secondary" onClick={onClose}>Đóng</Button>
          </div>
        </div>

        <article className="erp-print-sheet mx-auto rounded-surface border-2 border-slate-900 bg-white p-5 text-slate-900 shadow-lg">
          <div className="flex items-start justify-between gap-3 border-b border-slate-300 pb-3">
            <div className="min-w-0">
              <div className="text-xs font-semibold uppercase tracking-wide text-slate-500">TEM NHÃN KHO / SẢN XUẤT</div>
              <div className="mt-0.5 truncate text-base font-bold text-slate-900">{label.title}</div>
              {label.subtitle ? <div className="text-xs text-slate-600">{label.subtitle}</div> : null}
            </div>
            <svg viewBox="0 0 75 75" className="h-18 w-18 shrink-0" role="img" aria-label={`QR ${label.code}`}>
              <rect width="75" height="75" fill="#ffffff" />
              {qr.map((row, y) =>
                row.map((on, x) =>
                  on ? <rect key={`${x}-${y}`} x={x * 5} y={y * 5} width={5} height={5} fill="#0f172a" /> : null,
                ),
              )}
            </svg>
          </div>

          <dl className="my-3 space-y-1 text-xs">
            {label.details.map((d) => (
              <div key={d.label} className="flex justify-between gap-2">
                <dt className="text-slate-600">{d.label}:</dt>
                <dd className="font-semibold text-slate-900">{d.value}</dd>
              </div>
            ))}
          </dl>

          <div className="border-t border-slate-300 pt-3 text-center">
            <svg viewBox={`0 0 ${totalBarW} 40`} className="mx-auto h-10 w-full max-w-[260px]" preserveAspectRatio="none" role="img" aria-label={`Barcode ${label.code}`}>
              {barRects.map((r, i) => (r.dark ? <rect key={i} x={r.x} y={0} width={r.w} height={40} fill="#0f172a" /> : null))}
            </svg>
            <div className="mt-1 font-mono text-xs font-bold tracking-widest text-slate-900">{label.code}</div>
          </div>
        </article>
      </div>
    </div>
  );
}
