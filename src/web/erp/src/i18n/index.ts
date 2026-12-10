import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import { routeRegistry } from '../routes/registry';
import { en } from './locales/en';
import { vi } from './locales/vi';

// Tiêu đề route nằm cạnh capability trong registry; gộp vào resource để mọi chuỗi đi qua i18n.
const routeTitles = (lang: 'vi' | 'en') =>
  Object.fromEntries(routeRegistry.map((r) => [`${r.capability}:${r.path}`, r.title[lang]]));

export const supportedLanguages = ['vi', 'en'] as const;
export type Language = (typeof supportedLanguages)[number];

void i18n.use(initReactI18next).init({
  lng: 'vi',
  // vi mặc định; en dự phòng cho key thiếu.
  fallbackLng: { en: ['vi'], default: ['vi', 'en'] },
  resources: {
    vi: { translation: { ...vi, routes: routeTitles('vi') } },
    en: { translation: { ...en, routes: routeTitles('en') } },
  },
  keySeparator: '.',
  nsSeparator: false,
  interpolation: { escapeValue: false }, // React đã escape
  saveMissing: true,
  // Log key thiếu, không hiển thị key thô cho người dùng.
  missingKeyHandler: (_lngs, _ns, key) => console.warn(`[i18n] thiếu key: ${key}`),
  parseMissingKeyHandler: () => '',
});

export default i18n;
