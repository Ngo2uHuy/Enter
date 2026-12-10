// Sinh src/generated/schema.d.ts từ OpenAPI JSON của backend. Output không sửa tay.
// Đường dẫn cấu hình bằng ERP_OPENAPI_SPEC (mặc định src/backend/openapi/v1.json).
import { existsSync, mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';

const here = dirname(fileURLToPath(import.meta.url));
const spec = resolve(here, process.env.ERP_OPENAPI_SPEC ?? '../../../../backend/openapi/v1.json');
const out = resolve(here, '../src/generated/schema.d.ts');

if (!existsSync(spec)) {
  console.warn(`[api-client] Chưa có OpenAPI spec tại ${spec}; bỏ qua generate. Đặt ERP_OPENAPI_SPEC để đổi đường dẫn.`);
  process.exit(0);
}
mkdirSync(dirname(out), { recursive: true });
const bin = resolve(here, '../../../node_modules/.bin/openapi-typescript' + (process.platform === 'win32' ? '.cmd' : ''));
const r = spawnSync(bin, [spec, '-o', out], { stdio: 'inherit', shell: process.platform === 'win32' });
process.exit(r.status ?? 1);
