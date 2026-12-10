import { cloneElement, useId, type ReactElement, type ReactNode } from 'react';
import { cn } from '../lib/cn';
import { useDsMessages } from '../lib/messages';

export interface FieldControlProps { id?: string; 'aria-describedby'?: string; 'aria-invalid'?: boolean; required?: boolean }

/** Label luôn tồn tại, nằm trên control; lỗi inline ngắn, gắn aria-describedby. */
export function Field({
  label, hint, error, required, className, children,
}: {
  label: ReactNode; hint?: ReactNode; error?: ReactNode; required?: boolean; className?: string;
  children: ReactElement<FieldControlProps>;
}) {
  const m = useDsMessages();
  const id = useId();
  const hintId = hint ? `${id}-hint` : undefined;
  const errId = error ? `${id}-err` : undefined;
  const describedBy = [hintId, errId].filter(Boolean).join(' ') || undefined;
  return (
    <div className={cn('flex flex-col gap-1', className)}>
      <label htmlFor={id} className="text-sm font-medium text-fg">
        {label}
        {required ? <span className="ml-1 font-normal text-fg-muted">({m.required})</span> : null}
      </label>
      {cloneElement(children, { id, 'aria-describedby': describedBy, 'aria-invalid': error ? true : undefined, required })}
      {hint ? <p id={hintId} className="text-xs text-fg-muted">{hint}</p> : null}
      {error ? <p id={errId} className="text-xs text-danger">{error}</p> : null}
    </div>
  );
}
