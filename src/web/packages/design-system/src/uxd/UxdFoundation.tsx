import type { ReactNode } from 'react';
import { StatusBadge } from '../components/StatusBadge';
import type { DocumentState } from '../lib/messages';

/**
 * Bản đồ traceability UXD cho gói nền tảng giao diện S1 (không cấp quyền dữ liệu riêng — D11).
 */
export const uxdFoundationRegistry = [
  { capability: 'UXD-01', module: 'design-system', artifact: 'tokens + accessible primitives + vi-VN MoneyDisplay/DecimalInput' },
  { capability: 'UXD-02', module: 'shell', artifact: 'AppShell + CompanySelector cache-clearing context switch' },
  { capability: 'UXD-04', module: 'data-table', artifact: 'DataTable server-driven grid, keyboard & density' },
  { capability: 'UXD-05', module: 'document-frame', artifact: 'DocumentFrame state-aware header, totals, actions & timeline' },
  { capability: 'UXD-08', module: 'responsive', artifact: 'ResponsiveTaskBar + drawer navigation (390/1024/1440px)' },
  { capability: 'UXD-09', module: 'a11y', artifact: 'Skip-link, focus-visible ring, ARIA landmarks, 44px touch targets' },
  { capability: 'UXD-10', module: 'states', artifact: 'Loading/Empty/Error/PermissionDenied/Pending/UnknownOutcome recovery' },
  { capability: 'UXD-11', module: 'telemetry', artifact: 'Lazy route code splitting + bounded PII-free UI telemetry hook' },
] as const;

export interface DocumentFrameProps {
  title: string;
  documentNumber?: string | null;
  status: string;
  subtitle?: string;
  actions?: ReactNode;
  children: ReactNode;
}

const knownStates = new Set<DocumentState>(['draft', 'submitted', 'pending_approval', 'approved', 'rejected', 'on_hold', 'posted', 'reversed', 'cancelled', 'failed', 'unknown']);

/** Khung chứng từ state-aware dùng chung (UXD-05): phân biệt rõ draft/submitted/approved/posted, không lẫn nút lưu/ghi sổ. */
export function DocumentFrame({ title, documentNumber, status, subtitle, actions, children }: DocumentFrameProps) {
  const badgeState: DocumentState = knownStates.has(status as DocumentState) ? (status as DocumentState) : status === 'active' || status === 'comfortable' || status === 'compact' ? 'approved' : status === 'held' ? 'on_hold' : 'unknown';
  return (
    <section className="mx-auto mt-3 max-w-6xl space-y-5" aria-label={title}>
      <header className="flex flex-wrap items-start justify-between gap-3 border-b border-line pb-4">
        <div>
          <div className="flex flex-wrap items-center gap-2">
            <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
            {documentNumber ? <span className="font-mono text-sm text-fg-muted">{documentNumber}</span> : null}
            <StatusBadge state={badgeState} label={status} />
          </div>
          {subtitle ? <p className="mt-1 text-sm text-fg-muted">{subtitle}</p> : null}
        </div>
        {actions ? <div className="flex flex-wrap items-center gap-2">{actions}</div> : null}
      </header>
      {children}
    </section>
  );
}

/** Thanh thao tác đáp ứng mobile 390px và desktop 1024/1440px (UXD-08), giữ primary action tối thiểu 44px touch target. */
export function ResponsiveTaskBar({ children }: { children: ReactNode }) {
  return (
    <div className="sticky bottom-0 z-10 flex flex-wrap items-center justify-end gap-2 border-t border-line bg-surface/95 px-4 py-3 backdrop-blur sm:static sm:border-0 sm:bg-transparent sm:p-0">
      {children}
    </div>
  );
}

export interface UiTelemetryMetric {
  route: string;
  durationMs: number;
  kind: 'navigation' | 'interaction';
}

const MAX_TELEMETRY_BUFFER = 50;
const telemetryBuffer: UiTelemetryMetric[] = [];

/** Bộ thu telemetry UI hữu hạn, không chứa PII/số tiền/token (UXD-11). */
export function recordUiTelemetry(metric: UiTelemetryMetric): void {
  if (telemetryBuffer.length >= MAX_TELEMETRY_BUFFER) telemetryBuffer.shift();
  telemetryBuffer.push({ route: metric.route.split('?')[0] ?? '/', durationMs: Math.max(0, Math.round(metric.durationMs)), kind: metric.kind });
}

export function getUiTelemetrySnapshot(): readonly UiTelemetryMetric[] {
  return telemetryBuffer;
}
