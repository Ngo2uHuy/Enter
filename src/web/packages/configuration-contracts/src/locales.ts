import { z } from 'zod';
import definitions from './locales.json';

export const localeDefinitions = definitions;
export type Language = keyof typeof definitions;
export const supportedLanguages = Object.keys(definitions) as Language[];
export const languageOptions = supportedLanguages.map((value) => ({ value, label: definitions[value].label }));

export function normalizeLanguage(value: string): Language | undefined {
  return supportedLanguages.find((code) => [code, ...definitions[code].aliases]
    .some((alias) => alias.toLowerCase() === value.toLowerCase()));
}

export const languageSchema = z.preprocess(
  (value) => typeof value === 'string' ? normalizeLanguage(value) ?? value : value,
  z.enum(supportedLanguages),
);

export function formatLocale(language: string): string {
  return definitions[normalizeLanguage(language) ?? 'vi'].format;
}
