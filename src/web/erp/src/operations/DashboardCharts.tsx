import { useState } from 'react';

export interface ChartDatum {
  label: string;
  value: number;
  color: string;
  hint?: string;
}

export const CHART_COLORS = [
  '#2563eb', // blue
  '#0d9488', // teal
  '#7c3aed', // violet
  '#d97706', // amber
  '#059669', // emerald
  '#e11d48', // rose
  '#0284c7', // sky
  '#4f46e5', // indigo
] as const;

export function VerticalBarChart({
  data,
  emptyText = 'Chưa có dữ liệu biểu đồ.',
}: {
  data: readonly ChartDatum[];
  emptyText?: string;
}) {
  const [hovered, setHovered] = useState<number | null>(null);
  const maxVal = Math.max(1, ...data.map((d) => d.value));
  const total = data.reduce((acc, d) => acc + d.value, 0);

  if (data.length === 0) {
    return <p className="py-8 text-center text-sm text-fg-muted">{emptyText}</p>;
  }

  const width = 560;
  const height = 220;
  const padTop = 24;
  const padBottom = 42;
  const padX = 20;
  const plotW = width - padX * 2;
  const plotH = height - padTop - padBottom;
  const step = plotW / data.length;
  const barW = Math.min(44, Math.max(18, step * 0.54));

  return (
    <div className="w-full">
      <svg
        viewBox={`0 0 ${width} ${height}`}
        className="h-56 w-full select-none"
        role="img"
        aria-label="Biểu đồ cột thống kê số lượng theo phân hệ"
      >
        {[0, 0.25, 0.5, 0.75, 1].map((ratio) => {
          const y = padTop + plotH * (1 - ratio);
          return (
            <line
              key={ratio}
              x1={padX}
              x2={width - padX}
              y1={y}
              y2={y}
              stroke="currentColor"
              strokeOpacity={ratio === 0 ? 0.2 : 0.08}
              strokeDasharray={ratio === 0 ? undefined : '4 4'}
            />
          );
        })}

        {data.map((d, idx) => {
          const cx = padX + step * idx + step / 2;
          const barH = total === 0 ? 4 : Math.max(4, Math.round((d.value / maxVal) * plotH));
          const x = cx - barW / 2;
          const y = padTop + plotH - barH;
          const isHot = hovered === idx;
          return (
            <g
              key={d.label}
              onMouseEnter={() => setHovered(idx)}
              onMouseLeave={() => setHovered(null)}
              className="cursor-pointer"
            >
              <rect
                x={x}
                y={y}
                width={barW}
                height={barH}
                rx={6}
                fill={d.color}
                fillOpacity={hovered === null || isHot ? 0.92 : 0.45}
                style={{ transition: 'fill-opacity 150ms ease, height 250ms ease, y 250ms ease' }}
              />
              <text
                x={cx}
                y={y - 6}
                textAnchor="middle"
                fontSize={11}
                fontWeight={600}
                fill="currentColor"
                fillOpacity={isHot ? 1 : 0.8}
              >
                {d.value}
              </text>
              <text
                x={cx}
                y={height - 16}
                textAnchor="middle"
                fontSize={11}
                fill="currentColor"
                fillOpacity={0.72}
              >
                {d.label.length > 11 ? `${d.label.slice(0, 10)}…` : d.label}
              </text>
            </g>
          );
        })}
      </svg>
      {hovered !== null && data[hovered] ? (
        <div className="mt-1 flex items-center justify-between rounded-control bg-muted/60 px-3 py-1.5 text-xs">
          <span className="font-medium text-fg">{data[hovered].label}</span>
          <span className="font-mono font-semibold text-fg tabular-nums">
            {data[hovered].value} {data[hovered].hint ?? 'bản ghi'}
          </span>
        </div>
      ) : (
        <div className="mt-1 flex items-center justify-between px-1 text-xs text-fg-muted">
          <span>Di chuột vào từng cột để xem chi tiết</span>
          <span className="tabular-nums">Tổng cộng: {total}</span>
        </div>
      )}
    </div>
  );
}

export function DonutChart({
  data,
  centerLabel = 'Tổng',
  emptyText = 'Chưa có dữ liệu phân bổ.',
}: {
  data: readonly ChartDatum[];
  centerLabel?: string;
  emptyText?: string;
}) {
  const [hovered, setHovered] = useState<number | null>(null);
  const nonZero = data.filter((d) => d.value > 0);
  const total = nonZero.reduce((acc, d) => acc + d.value, 0);

  if (total === 0) {
    return <p className="py-8 text-center text-sm text-fg-muted">{emptyText}</p>;
  }

  const radius = 58;
  const strokeW = 18;
  const circumference = 2 * Math.PI * radius;
  const segments = nonZero.reduce<Array<{ d: ChartDatum; dash: number; offset: number }>>((acc, d) => {
    const prevSum = acc.length > 0 ? acc.reduce((s, item) => s + item.d.value / total, 0) : 0;
    const frac = d.value / total;
    return [...acc, { d, dash: frac * circumference, offset: -prevSum * circumference }];
  }, []);

  return (
    <div className="flex flex-col items-center gap-4 sm:flex-row sm:items-center">
      <div className="relative h-40 w-40 shrink-0">
        <svg viewBox="0 0 160 160" className="h-full w-full -rotate-90" role="img" aria-label="Biểu đồ tròn phân bổ cơ cấu">
          <circle cx="80" cy="80" r={radius} fill="none" stroke="currentColor" strokeOpacity={0.08} strokeWidth={strokeW} />
          {segments.map(({ d, dash, offset }, idx) => {
            const isHot = hovered === idx;
            return (
              <circle
                key={d.label}
                cx="80"
                cy="80"
                r={radius}
                fill="none"
                stroke={d.color}
                strokeWidth={isHot ? strokeW + 3 : strokeW}
                strokeDasharray={`${dash} ${circumference - dash}`}
                strokeDashoffset={offset}
                strokeOpacity={hovered === null || isHot ? 0.95 : 0.45}
                onMouseEnter={() => setHovered(idx)}
                onMouseLeave={() => setHovered(null)}
                className="cursor-pointer transition-all duration-150"
              />
            );
          })}
        </svg>
        <div className="pointer-events-none absolute inset-0 flex flex-col items-center justify-center">
          <span className="text-2xl font-bold text-fg tabular-nums">
            {hovered !== null && nonZero[hovered] ? nonZero[hovered].value : total}
          </span>
          <span className="text-[11px] text-fg-muted">
            {hovered !== null && nonZero[hovered] ? nonZero[hovered].label : centerLabel}
          </span>
        </div>
      </div>

      <ul className="w-full space-y-2 text-xs">
        {nonZero.map((d, idx) => {
          const pct = Math.round((d.value / total) * 100);
          return (
            <li
              key={d.label}
              onMouseEnter={() => setHovered(idx)}
              onMouseLeave={() => setHovered(null)}
              className={`flex cursor-pointer items-center justify-between gap-2 rounded-control px-2 py-1 transition-colors ${
                hovered === idx ? 'bg-muted' : 'hover:bg-muted/50'
              }`}
            >
              <span className="flex items-center gap-2 truncate">
                <span className="h-2.5 w-2.5 shrink-0 rounded-full" style={{ backgroundColor: d.color }} />
                <span className="truncate font-medium text-fg">{d.label}</span>
              </span>
              <span className="shrink-0 font-mono text-fg-muted tabular-nums">
                {d.value} ({pct}%)
              </span>
            </li>
          );
        })}
      </ul>
    </div>
  );
}

export function HorizontalProgressBars({
  data,
}: {
  data: readonly ChartDatum[];
}) {
  const maxVal = Math.max(1, ...data.map((d) => d.value));
  return (
    <div className="space-y-2.5">
      {data.map((d) => {
        const pct = Math.max(4, Math.round((d.value / maxVal) * 100));
        return (
          <div key={d.label} className="space-y-1">
            <div className="flex items-center justify-between text-xs">
              <span className="font-medium text-fg">{d.label}</span>
              <span className="font-mono text-fg-muted tabular-nums">
                {d.value} {d.hint ?? ''}
              </span>
            </div>
            <div className="h-2 w-full overflow-hidden rounded-full bg-muted">
              <div
                className="h-full rounded-full transition-all duration-300"
                style={{ width: `${pct}%`, backgroundColor: d.color }}
              />
            </div>
          </div>
        );
      })}
    </div>
  );
}
