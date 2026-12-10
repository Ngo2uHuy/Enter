// Chỉ đường dẫn same-origin; không secret/URL môi trường cứng. Override qua VITE_* khi BFF đổi.
const env = import.meta.env;

export const config = {
  loginUrl: env.VITE_BFF_LOGIN_URL ?? '/bff/login',
  sessionUrl: env.VITE_BFF_SESSION_URL ?? '/bff/session',
  // Double-submit CSRF: BFF đặt cookie đọc được (KHÔNG phải cookie phiên HttpOnly); client echo vào header.
  csrfCookie: env.VITE_CSRF_COOKIE ?? 'XSRF-TOKEN',
  apiTimeoutMs: Number.parseInt(env.VITE_API_TIMEOUT_MS ?? '30000', 10),
} as const;
