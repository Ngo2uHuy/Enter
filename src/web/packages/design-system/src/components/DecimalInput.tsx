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

/**
 * Nhận/trả decimal string; không bao giờ đi qua JS number.
 * Giữ nguyên locale của phiên nhập đang mở (không parse lại text cũ bằng dấu phân cách mới khi đổi locale giữa chừng)
 * và không chặn IME composition (Telex/VNI/Japanese/Traditional Chinese/Korean — EXPERIENCE §6.2).
 */
export const DecimalInput = forwardRef<HTMLInputElement, DecimalInputProps>(function DecimalInput(
  { value, onValueChange, scale = 2, allowNegative = false, locale = DEFAULT_LOCALE, className, onBlur, onFocus, onCompositionStart, onCompositionEnd, ...rest }, ref,
) {
  const [text, setText] = useState(() => (value ? formatDecimal(value, { locale, maxFractionDigits: scale }) : ''));
  const [editing, setEditing] = useState(false);
  const [editLocale, setEditLocale] = useState(locale);
  const [composing, setComposing] = useState(false);

  // Đồng bộ khi giá trị ngoài hoặc locale đổi lúc KHÔNG đang nhập.
  useEffect(() => {
    if (editing) return;
    setText(value ? formatDecimal(value, { locale, maxFractionDigits: scale }) : '');
  }, [value, editing, locale, scale]);

  const applyInput = (raw: string, activeLocale: string) => {
    if (!decimalInputChars(activeLocale).test(raw) || (!allowNegative && raw.includes('-'))) return;
    const parsed = parseDecimalInput(raw, activeLocale);
    if (parsed !== null) {
      const frac = parsed.split('.')[1];
      if (frac !== undefined && frac.length > scale) return;
    }
    setText(raw);
    onValueChange(parsed ?? '');
  };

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
        setEditLocale(locale);
        setText(value ? toDecimalInputText(value, locale) : '');
        onFocus?.(e);
      }}
      onCompositionStart={(e) => {
        setComposing(true);
        onCompositionStart?.(e);
      }}
      onCompositionEnd={(e) => {
        setComposing(false);
        applyInput(e.currentTarget.value, editLocale);
        onCompositionEnd?.(e);
      }}
      onChange={(e) => {
        const raw = e.target.value;
        if (composing || (e.nativeEvent as InputEvent).isComposing) {
          setText(raw);
          return;
        }
        applyInput(raw, editLocale);
      }}
      onBlur={(e) => {
        setComposing(false);
        setEditing(false);
        onBlur?.(e);
      }}
    />
  );
});
