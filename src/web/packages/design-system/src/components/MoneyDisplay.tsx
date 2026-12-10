import { cn } from '../lib/cn';
import { formatDecimal, formatMoney } from '../lib/format';

/** Số tiền luôn kèm currency, căn phải, tabular. value thiếu hiển thị "—" (khác 0). */
export function MoneyDisplay({
  value, currency, locale, className,
}: { value: string | null | undefined; currency: string; locale?: string; className?: string }) {
  return <span className={cn('ds-num whitespace-nowrap', className)}>{formatMoney(value, currency, { locale })}</span>;
}

export function QuantityDisplay({
  value, uom, maxFractionDigits, locale, className,
}: { value: string | null | undefined; uom?: string; maxFractionDigits?: number; locale?: string; className?: string }) {
  return (
    <span className={cn('ds-num whitespace-nowrap', className)}>
      {formatDecimal(value, { locale, maxFractionDigits })}
      {uom ? <span className="ml-1 text-fg-muted">{uom}</span> : null}
    </span>
  );
}
