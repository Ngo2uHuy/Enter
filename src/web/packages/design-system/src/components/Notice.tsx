import { AlertTriangle, CheckCircle2, Info, XCircle, type LucideIcon } from 'lucide-react';
import type { ReactNode } from 'react';
import { cn } from '../lib/cn';

export type NoticeTone = 'info' | 'success' | 'warning' | 'danger';
const map: Record<NoticeTone, { cls: string; icon: LucideIcon }> = {
  info: { cls: 'border-info-line bg-info-soft', icon: Info },
  success: { cls: 'border-success-line bg-success-soft', icon: CheckCircle2 },
  warning: { cls: 'border-warning-line bg-warning-soft', icon: AlertTriangle },
  danger: { cls: 'border-danger-line bg-danger-soft', icon: XCircle },
};
const iconTone: Record<NoticeTone, string> = { info: 'text-info', success: 'text-success', warning: 'text-warning', danger: 'text-danger' };

/** Nền nhạt, chữ giữ màu thường; chỉ icon mang màu trạng thái. danger dùng role=alert, còn lại role=status. */
export function Notice({
  tone = 'info', title, children, actions, className,
}: { tone?: NoticeTone; title?: ReactNode; children?: ReactNode; actions?: ReactNode; className?: string }) {
  const { cls, icon: Icon } = map[tone];
  return (
    <div role={tone === 'danger' ? 'alert' : 'status'} className={cn('flex gap-3 rounded-surface border p-3 text-sm', cls, className)}>
      <Icon className={cn('mt-0.5 size-4 shrink-0', iconTone[tone])} aria-hidden />
      <div className="min-w-0 flex-1">
        {title ? <p className="font-medium">{title}</p> : null}
        {children ? <div className={cn(title && 'mt-0.5 text-fg-muted')}>{children}</div> : null}
        {actions ? <div className="mt-2 flex gap-2">{actions}</div> : null}
      </div>
    </div>
  );
}
