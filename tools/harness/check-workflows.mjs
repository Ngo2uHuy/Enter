#!/usr/bin/env node
// H1-09 guard: workflow CI chỉ static (SEQ-01 iii); không được chứa bước test runtime.
import fs from 'node:fs';
import path from 'node:path';
import { ROOT, rel } from './lib.mjs';

const dir = path.join(ROOT, '.github', 'workflows');
const FORBIDDEN = /dotnet\s+(v?test)\b|\bvitest\b|\bjest\b|\bplaywright\b|\bcypress\b|\bk6\b|\b(npm|pnpm|yarn)\s+(run\s+)?(test|e2e)\b|\bpytest\b/i;
let bad = 0;
for (const f of fs.existsSync(dir) ? fs.readdirSync(dir).filter((x) => /\.ya?ml$/.test(x)) : []) {
  fs.readFileSync(path.join(dir, f), 'utf8').split(/\r?\n/).forEach((l, i) => {
    if (/^\s*#/.test(l)) return;
    if (FORBIDDEN.test(l)) { bad++; console.log(`[H1-09] ${rel(path.join(dir, f))}:${i + 1}: bước test runtime bị cấm: ${l.trim()}`); }
  });
}
console.log(bad ? `H1-09: ${bad} vi phạm` : 'H1-09 workflow guard: không có bước test runtime');
process.exit(bad ? 1 : 0);
