#!/usr/bin/env node
// H1-07: kiểm PR body đủ mục theo .github/pull_request_template.md (AGENTS 4).
// Dùng: node check-pr-body.mjs --file body.md | PR_BODY=... | stdin
import fs from 'node:fs';
import path from 'node:path';
import { ROOT, readJson } from './lib.mjs';

const args = process.argv.slice(2);
const fi = args.indexOf('--file');
let body = fi >= 0 ? fs.readFileSync(args[fi + 1], 'utf8') : process.env.PR_BODY ?? (process.stdin.isTTY ? '' : fs.readFileSync(0, 'utf8'));
body = body.replace(/^\uFEFF/, '').replace(/<!--[\s\S]*?-->/g, '');
const SECTIONS = ['ID yêu cầu/chức năng', 'Phạm vi tenant/company', 'Quyền', 'Tác động kế toán', 'Bằng chứng kiểm chứng', 'Trạng thái test'];
const errors = [];
const parts = new Map();
const re = /^##\s+(.+?)\s*$/gm;
const heads = [...body.matchAll(re)];
heads.forEach((m, i) => parts.set(m[1].trim().toLowerCase(), body.slice(m.index + m[0].length, heads[i + 1]?.index ?? body.length).trim()));
for (const s of SECTIONS) {
  const c = parts.get(s.toLowerCase());
  if (c === undefined) errors.push(`Thiếu mục "## ${s}"`);
  else if (!c || /^\W*$/.test(c)) errors.push(`Mục "${s}" để trống`);
}
const ids = parts.get(SECTIONS[0].toLowerCase()) || '';
const found = ids.match(/\b[A-Z]{2,5}-\d{2}\b/g) || [];
if (!found.length) errors.push('Mục ID phải có ít nhất một ID dạng ABC-01');
else {
  try {
    const known = new Set(readJson(path.join(ROOT, 'plans', 'release-manifest.json')).capabilities.map((c) => c.id));
    const bad = found.filter((x) => !known.has(x));
    if (bad.length) errors.push(`ID không có trong manifest: ${bad.join(', ')}`);
  } catch { /* manifest không đọc được: bỏ qua kiểm tồn tại */ }
}
const st = parts.get(SECTIONS[5].toLowerCase()) || '';
const checked = [...st.matchAll(/^\s*[-*]\s*\[[xX]\]\s*(pending|run)\b/gim)].map((m) => m[1].toLowerCase());
if (checked.length !== 1) errors.push('Mục "Trạng thái test" phải tick đúng một ô: pending hoặc run');
if (errors.length) { console.error('H1-07 PR body không đạt:\n - ' + errors.join('\n - ')); process.exit(1); }
console.log(`H1-07 đạt: ${found.length} ID, test=${checked[0]}`);
