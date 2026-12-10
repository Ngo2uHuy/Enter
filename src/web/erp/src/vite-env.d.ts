/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_BFF_LOGIN_URL?: string;
  readonly VITE_BFF_SESSION_URL?: string;
  readonly VITE_CSRF_COOKIE?: string;
  readonly VITE_API_TIMEOUT_MS?: string;
}
interface ImportMeta {
  readonly env: ImportMetaEnv;
}
