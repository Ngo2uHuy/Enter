import { Check, CircleDashed, Clock, Pause, RotateCcw, X, AlertTriangle, HelpCircle, type LucideIcon } from 'lucide-react';
import { cn } from '../lib/cn';
import { useDsMessages, type DocumentState } from '../lib/messages';

const tone: Record<DocumentState, { cls: string; icon: LucideIcon }> = {
  draft: { cls: 'border-line bg-muted text-fg-muted', icon: CircleDashed },
  submitted: { cls: 'border-info-line bg-info-soft text-info', icon: Clock },
  pending_approval: { cls: 'border-warning-line bg-warning-soft text-warning', icon: Clock },
  approved: { cls: 'border-info-line bg-info-soft text-info', icon: Check },
  rejected: { cls: 'border-danger-line bg-danger-soft text-danger', icon: X },
  on_hold: { cls: 'border-warning-line bg-warning-soft text-warning', icon: Pause },
  posted: { cls: 'border-success-line bg-success-soft text-success', icon: Check },
  reversed: { cls: 'border-line bg-muted text-fg-muted', icon: RotateCcw },
  cancelled: { cls: 'border-line bg-muted text-fg-muted', icon: X },
  failed: { cls: 'border-danger-line bg-danger-soft text-danger', icon: AlertTriangle },
  unknown: { cls: 'border-line bg-muted text-fg-muted', icon: HelpCircle },
};

/** Luôn có chữ + icon, không dựa riêng vào màu. */
export function StatusBadge({ state, label, className }: { state: DocumentState; label?: string; className?: string }) {
  const m = useDsMessages();
  const { cls, icon: Icon } = tone[state];
  return (
    <span className={cn('inline-flex items-center gap-1 rounded-control border px-2 py-0.5 text-xs font-medium', cls, className)}>
      <Icon className="size-3" aria-hidden />
      {label ?? m.status[state]}
    </span>
  );
}
