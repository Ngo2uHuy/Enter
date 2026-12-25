import { formatLocale } from '@erp/configuration-contracts';
import { isDecimalString } from './decimal';

export const DEFAULT_LOCALE = 'vi-VN';
const MISSING = '—'; // thiếu dữ liệu khác với 0

type NumericLiteral = `${number}`;

function resolveLocale(locale?: string): string {
  return locale ? formatLocale(locale) : DEFAULT_LOCALE;
}

export function formatDecimal(
  value: string | null | undefined,
  opts: { locale?: string; minFractionDigits?: number; maxFractionDigits?: number } = {},
): string {
  if (value == null || value === '') return MISSING;
  if (!isDecimalString(value)) return MISSING;
  const nf = new Intl.NumberFormat(resolveLocale(opts.locale), {
    minimumFractionDigits: opts.minFractionDigits ?? 0,
    maximumFractionDigits: opts.maxFractionDigits ?? 6,
  });
  // Intl nhận decimal string nên không mất độ chính xác qua JS number.
  return nf.format(value as NumericLiteral);
}

export function formatMoney(
  value: string | null | undefined,
  currency: string,
  opts: { locale?: string } = {},
): string {
  if (value == null || value === '' || !isDecimalString(value)) return MISSING;
  const nf = new Intl.NumberFormat(resolveLocale(opts.locale), { style: 'currency', currency });
  return nf.format(value as NumericLiteral);
}

/** Ngày thuần ISO (yyyy-MM-dd) không đổi múi giờ; datetime ISO hiển thị theo múi giờ trình duyệt. */
export function formatDate(iso: string | null | undefined, opts: { locale?: string; withTime?: boolean } = {}): string {
  if (!iso) return MISSING;
  const locale = resolveLocale(opts.locale);
  const dateOnly = /^(\d{4})-(\d{2})-(\d{2})$/.exec(iso);
  if (dateOnly) {
    const d = new Date(Date.UTC(Number(dateOnly[1]), Number(dateOnly[2]) - 1, Number(dateOnly[3])));
    return new Intl.DateTimeFormat(locale, { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC' }).format(d);
  }
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return MISSING;
  return new Intl.DateTimeFormat(locale, {
    day: '2-digit', month: '2-digit', year: 'numeric',
    ...(opts.withTime ? { hour: '2-digit', minute: '2-digit' } : {}),
  }).format(d);
}

function separators(locale: string) {
  const parts = new Intl.NumberFormat(resolveLocale(locale)).formatToParts(1000.5);
  return {
    group: parts.find((p) => p.type === 'group')?.value ?? ',',
    decimal: parts.find((p) => p.type === 'decimal')?.value ?? '.',
  };
}

/** Text người dùng nhập (theo locale) -> decimal string máy; null nếu chưa hợp lệ. */
export function parseDecimalInput(text: string, locale: string = DEFAULT_LOCALE): string | null {
  const { group, decimal } = separators(locale);
  let t = text.replace(/\s/g, '').split(group).join('');
  if (decimal !== '.') t = t.split(decimal).join('.');
  if (t === '' || t === '-' || t === '.' || t === '-.') return null;
  if (t.endsWith('.')) t = t.slice(0, -1);
  if (t.startsWith('.')) t = `0${t}`;
  if (t.startsWith('-.')) t = `-0${t.slice(1)}`;
  return isDecimalString(t) ? t : null;
}

/** Decimal string máy -> text sửa được theo locale (chỉ đổi dấu thập phân, chưa nhóm nghìn). */
export function toDecimalInputText(value: string, locale: string = DEFAULT_LOCALE): string {
  return value.replace('.', separators(locale).decimal);
}

export const decimalInputChars = (locale: string = DEFAULT_LOCALE): RegExp => {
  const { group, decimal } = separators(locale);
  const esc = (s: string) => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  return new RegExp(`^-?[\\d${esc(group)}${esc(decimal)}\\s]*$`);
};
