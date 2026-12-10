import Decimal from 'decimal.js';

// Helper decimal duy nhất cho số tiền/số lượng/tỷ lệ phía client (rule ESLint H1-03 buộc dùng module này).
// Kết quả chỉ để hiển thị/ước tính UX; server là authority cho mọi con số ghi sổ.
const D = Decimal.clone({ precision: 40, rounding: Decimal.ROUND_HALF_UP });

export type DecimalString = string;

const DECIMAL_RE = /^-?\d+(\.\d+)?$/;
export const isDecimalString = (value: string): boolean => DECIMAL_RE.test(value);

const toD = (value: string): Decimal => {
  if (!isDecimalString(value)) throw new RangeError(`Không phải decimal string: "${value}"`);
  return new D(value);
};

export const addDecimal = (a: string, b: string): DecimalString => toD(a).plus(toD(b)).toFixed();
export const subDecimal = (a: string, b: string): DecimalString => toD(a).minus(toD(b)).toFixed();
export const mulDecimal = (a: string, b: string): DecimalString => toD(a).times(toD(b)).toFixed();
export const negateDecimal = (a: string): DecimalString => toD(a).neg().toFixed();
export const sumDecimals = (values: readonly string[]): DecimalString =>
  values.reduce((acc, v) => acc.plus(toD(v)), new D(0)).toFixed();
export const cmpDecimal = (a: string, b: string): -1 | 0 | 1 => toD(a).comparedTo(toD(b)) as -1 | 0 | 1;
export const isZeroDecimal = (a: string): boolean => toD(a).isZero();
export const roundDecimal = (a: string, scale: number): DecimalString => toD(a).toDecimalPlaces(scale).toFixed();
export const scaleOf = (a: string): number => toD(a).decimalPlaces();
