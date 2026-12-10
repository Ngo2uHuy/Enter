import { forwardRef, useEffect, useState, type InputHTMLAttributes } from 'react';
import { cn } from '../lib/cn';
import { Input } from './Input';
import { DEFAULT_LOCALE, decimalInputChars, formatDecimal, parseDecimalInput, toDecimalInputText } from '../lib/format';

export interface DecimalInputProps
  extends Omit<InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange' | 'type' | 'inputMode'> {
  /** Decimal string máy ("1234.5") hoặc "" khi trống. */
  value: string;
  onValueChange: (value: string) => void;
  /** Số chữ số thập phân tối đa (theo currency/UOM precision). */
  scale?: number;
  allowNegative?: boolean;
  locale?: string;
}

/** Nhận/trả decimal string; không bao giờ đi qua JS number. Hiển thị/nhập theo locale (vi-VN: "1.234,5"). */
export const DecimalInput = forwardRef<HTMLInputElement, DecimalInputProps>(function DecimalInput(
  { value, onValueChange, scale = 2, allowNegative = false, locale = DEFAULT_LOCALE, className, onBlur, onFocus, ...rest }, ref,
) {
  const [text, setText] = useState(() => (value ? formatDecimal(value, { locale, maxFractionDigits: scale }) : ''));
  const [editing, setEditing] = useState(false);

  // Đồng bộ khi giá trị ngoài đổi (reset form, server trả về) mà không phải do chính người dùng đang gõ.
  useEffect(() => {
    if (editing) return;
    setText(value ? formatDecimal(value, { locale, maxFractionDigits: scale }) : '');
  }, [value, editing, locale, scale]);

  return (
    <Input
      ref={ref}
      {...rest}
      type="text"
      inputMode="decimal"
      autoComplete="off"
      className={cn('ds-num', className)}
      value={text}
      onFocus={(e) => {
        setEditing(true);
        setText(value ? toDecimalInputText(value, locale) : '');
        onFocus?.(e);
      }}
      onChange={(e) => {
        const raw = e.target.value;
        if (!decimalInputChars(locale).test(raw) || (!allowNegative && raw.includes('-'))) return;
        const parsed = parseDecimalInput(raw, locale);
        if (parsed !== null) {
          const frac = parsed.split('.')[1];
          if (frac !== undefined && frac.length > scale) return;
        }
        setText(raw);
        onValueChange(parsed ?? '');
      }}
      onBlur={(e) => {
        setEditing(false);
        onBlur?.(e);
      }}
    />
  );
});
