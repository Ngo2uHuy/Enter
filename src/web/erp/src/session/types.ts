import { z } from 'zod';

// GET /bff/session (hợp đồng đề xuất; backend/BFF xác nhận khi có OpenAPI). Danh sách company chỉ là gợi ý UX:
// server vẫn kiểm membership ở mọi request.
export const sessionSchema = z.object({
  user: z.object({ id: z.string(), displayName: z.string() }),
  memberships: z.array(
    z.object({
      tenantId: z.string(),
      tenantName: z.string(),
      companies: z.array(z.object({ id: z.string(), code: z.string(), name: z.string() })),
    }),
  ),
});
export type Session = z.infer<typeof sessionSchema>;

// GET {companyBase}/me/permissions
export const permissionsSchema = z.object({
  permissions: z.array(z.string()),
  permissionVersion: z.string(),
});
export type PermissionSet = z.infer<typeof permissionsSchema>;
