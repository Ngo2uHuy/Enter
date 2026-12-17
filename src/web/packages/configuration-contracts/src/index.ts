import { z } from 'zod';
export * from './locales';

// Tăng khi đổi hình dạng schema; consumer so sánh trước khi áp dụng package cấu hình (CFG-12/CFG-14).
export const CONFIG_CONTRACT_VERSION = 1;

// Thứ tự kế thừa xác định, CFG-02: platform -> country -> tenant -> group -> company -> branch.
export const configScopes = ['platform', 'country', 'tenant', 'group', 'company', 'branch'] as const;
export type ConfigScope = (typeof configScopes)[number];

export const configValueTypes = ['string', 'boolean', 'integer', 'decimal', 'enum', 'json'] as const;
export type ConfigValueType = (typeof configValueTypes)[number];

// Mọi tiền/số lượng cấu hình là decimal string, không dùng JS number.
export const configKeyDefinitionSchema = z.object({
  key: z.string().regex(/^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$/),
  type: z.enum(configValueTypes),
  allowedScopes: z.array(z.enum(configScopes)).min(1),
  sensitive: z.boolean().default(false),
  requiresApproval: z.boolean().default(false),
  description: z.string().optional(),
});
export type ConfigKeyDefinition = z.infer<typeof configKeyDefinitionSchema>;

export const themeModes = ['light', 'dark'] as const;
export type ThemeMode = (typeof themeModes)[number];
export const densities = ['comfortable', 'compact'] as const;
export type Density = (typeof densities)[number];

// Brand override chỉ đổi token semantic được allowlist; không nhận CSS tự do.
export const themeOverrideSchema = z.object({
  brandName: z.string().max(80).optional(),
  logoUrl: z.string().url().optional(),
  primary: z.string().regex(/^#[0-9A-Fa-f]{6}$/).optional(),
});
export type ThemeOverride = z.infer<typeof themeOverrideSchema>;
