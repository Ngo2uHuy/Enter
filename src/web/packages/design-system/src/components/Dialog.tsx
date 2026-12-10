import * as RadixDialog from '@radix-ui/react-dialog';
import type { ReactNode } from 'react';
import { Button } from './Button';
import { cn } from '../lib/cn';
import { useDsMessages } from '../lib/messages';

/** Radix lo focus trap, Escape, trả focus về trigger. */
export function Dialog({
  open, onOpenChange, title, description, children, footer, trigger, placement = 'center',
}: {
  open: boolean; onOpenChange: (open: boolean) => void; title: ReactNode; description?: ReactNode;
  children?: ReactNode; footer?: ReactNode; trigger?: ReactNode; placement?: 'center' | 'left';
}) {
  const m = useDsMessages();
  return (
    <RadixDialog.Root open={open} onOpenChange={onOpenChange}>
      {trigger ? <RadixDialog.Trigger asChild>{trigger}</RadixDialog.Trigger> : null}
      <RadixDialog.Portal>
        <RadixDialog.Overlay className="fixed inset-0 z-40 bg-black/40" />
        <RadixDialog.Content
          className={cn('fixed z-50 border border-line bg-surface p-4 shadow-overlay', placement === 'left'
            ? 'inset-y-0 left-0 flex w-[min(20rem,calc(100vw-3rem))] flex-col'
            : 'left-1/2 top-1/2 max-h-[calc(100dvh-2rem)] w-[min(32rem,calc(100vw-2rem))] -translate-x-1/2 -translate-y-1/2 overflow-y-auto rounded-surface')}
          {...(description ? {} : { 'aria-describedby': undefined })}
        >
          <RadixDialog.Title className="text-base font-semibold">{title}</RadixDialog.Title>
          {description ? (
            <RadixDialog.Description className="mt-1 text-sm text-fg-muted">{description}</RadixDialog.Description>
          ) : null}
          {children ? <div className={cn('mt-3', placement === 'left' && 'min-h-0 flex-1 overflow-y-auto')}>{children}</div> : null}
          <div className="mt-4 flex justify-end gap-2">
            {footer ?? (
              <RadixDialog.Close asChild><Button>{m.close}</Button></RadixDialog.Close>
            )}
          </div>
        </RadixDialog.Content>
      </RadixDialog.Portal>
    </RadixDialog.Root>
  );
}

/** Xác nhận có hậu quả (vd. đổi company khi form dirty). Cancel giữ nguyên context. */
export function ConfirmDialog({
  open, onCancel, onConfirm, title, description, confirmLabel, cancelLabel, destructive,
}: {
  open: boolean; onCancel: () => void; onConfirm: () => void; title: ReactNode; description?: ReactNode;
  confirmLabel: string; cancelLabel?: string; destructive?: boolean;
}) {
  const m = useDsMessages();
  return (
    <Dialog
      open={open}
      onOpenChange={(next) => { if (!next) onCancel(); }}
      title={title}
      description={description}
      footer={
        <>
          <Button onClick={onCancel}>{cancelLabel ?? m.cancel}</Button>
          <Button variant={destructive ? 'danger' : 'primary'} onClick={onConfirm}>{confirmLabel}</Button>
        </>
      }
    />
  );
}
