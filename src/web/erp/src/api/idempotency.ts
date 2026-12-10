import { useCallback, useRef } from 'react';

export const newIdempotencyKey = (): string => crypto.randomUUID();

/**
 * Một key ổn định cho một "ý định" của người dùng: retry sau timeout phải dùng lại cùng key.
 * Gọi rotate() sau khi có kết quả terminal (thành công hoặc từ chối nghiệp vụ) hoặc khi payload đổi.
 */
export function useIdempotencyKey() {
  const ref = useRef<string | null>(null);
  const get = useCallback(() => (ref.current ??= newIdempotencyKey()), []);
  const rotate = useCallback(() => { ref.current = null; }, []);
  return { get, rotate };
}
