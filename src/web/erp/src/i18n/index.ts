import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import { formatLocale, normalizeLanguage, supportedLanguages, type Language } from '@erp/configuration-contracts';
import { routeRegistry } from '../routes/registry';
import { en } from './locales/en';
import { vi } from './locales/vi';

// Tiêu đề route nằm cạnh capability trong registry; gộp vào resource để mọi chuỗi đi qua i18n.
const routeTitles = (lang: Language) =>
  Object.fromEntries(routeRegistry.map((r) => [`${r.capability}:${r.path}`, r.title[lang]]));

export { supportedLanguages, type Language };

const syncDocumentLang = (lng: string) => {
  if (typeof document !== 'undefined') {
    document.documentElement.lang = formatLocale(lng);
  }
};

const loadedLocales = new Set<Language>(['vi', 'en']);

async function ensureLocaleLoaded(lang: Language): Promise<void> {
  if (loadedLocales.has(lang)) return;
  let bundle: Record<string, unknown>;
  if (lang === 'ja') {
    bundle = (await import('./locales/ja')).ja;
  } else if (lang === 'zh-TW') {
    bundle = (await import('./locales/zh-TW')).zhTW;
  } else if (lang === 'ko') {
    bundle = (await import('./locales/ko')).ko;
  } else {
    return;
  }
  i18n.addResourceBundle(lang, 'translation', { ...bundle, routes: routeTitles(lang) }, true, true);
  loadedLocales.add(lang);
}

/** Tải động gói ngôn ngữ (ja/zh-TW/ko được code-split khỏi entry bundle) rồi chuyển ngôn ngữ hiển thị. */
export async function loadAndSetLanguage(rawLng: string): Promise<void> {
  const lang = normalizeLanguage(rawLng) ?? 'vi';
  await ensureLocaleLoaded(lang);
  if (i18n.language !== lang) {
    await i18n.changeLanguage(lang);
  }
}

void i18n.use(initReactI18next).init({
  lng: 'vi',
  supportedLngs: [...supportedLanguages],
  // currentOnly chặn zh-TW tự rơi về zh/zh-CN (EXPERIENCE §6.2).
  load: 'currentOnly',
  // vi fallback en; các ngôn ngữ khác fallback en -> vi.
  fallbackLng: { vi: ['en'], default: ['en', 'vi'] },
  resources: {
    vi: { translation: { ...vi, routes: routeTitles('vi') } },
    en: { translation: { ...en, routes: routeTitles('en') } },
  },
  keySeparator: '.',
  nsSeparator: false,
  interpolation: { escapeValue: false }, // React đã escape
  saveMissing: true,
  // Log key thiếu (không log PII/input), không hiển thị key thô cho người dùng.
  missingKeyHandler: (_lngs, _ns, key) => console.warn(`[i18n] missing key: ${key}`),
  parseMissingKeyHandler: () => '',
});

syncDocumentLang(i18n.language);
i18n.on('languageChanged', (lng) => {
  syncDocumentLang(normalizeLanguage(lng) ?? 'vi');
});

export default i18n;
