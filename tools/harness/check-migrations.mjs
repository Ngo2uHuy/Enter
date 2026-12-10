#!/usr/bin/env node
// H1-06: phân tích tĩnh SQL migration (không kết nối DB). Dùng: node check-migrations.mjs [--root dir] [--squawk]
import fs from 'node:fs';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { ROOT, ID_RE, walk, rel } from './lib.mjs';

const args = process.argv.slice(2);
const rootArg = args.indexOf('--root');
const base = rootArg >= 0 ? path.resolve(args[rootArg + 1]) : path.join(ROOT, 'src', 'backend');
const PARTITIONED = new Set(['journal_line', 'stock_movement', 'audit_event', 'outbox']);
const CONTROL_PLANE = new Set(['tenant', 'tenant_placement']); // control plane: không có tenant_id; bảng khác dùng marker '-- scope: control-plane'
const SYSTEM_SCHEMAS = new Set(['pg_catalog', 'information_schema', 'pg_temp']);
const errors = [];
const err = (f, rule, msg) => errors.push({ file: f, rule, msg });

const files = walk(base, (p) => /[\\/]Migrations[\\/][^\\/]+\.sql$/i.test(p)).sort();

// Trả về {noComment, clean}: cùng độ dài text; clean còn che thêm chuỗi và thân $$...$$
function mask(text) {
  const nc = [...text], cl = [...text];
  let i = 0;
  const blank = (arr, a, b) => { for (let k = a; k < b; k++) if (arr[k] !== '\n') arr[k] = ' '; };
  while (i < text.length) {
    const c = text[i];
    if (c === '-' && text[i + 1] === '-') { let j = text.indexOf('\n', i); if (j < 0) j = text.length; blank(nc, i, j); blank(cl, i, j); i = j; continue; }
    if (c === '/' && text[i + 1] === '*') { let j = text.indexOf('*/', i + 2); j = j < 0 ? text.length : j + 2; blank(nc, i, j); blank(cl, i, j); i = j; continue; }
    if (c === "'") { let j = i + 1; while (j < text.length && !(text[j] === "'" && text[j + 1] !== "'")) j += text[j] === "'" ? 2 : 1; blank(cl, i + 1, j); i = j + 1; continue; }
    if (c === '$') { const m = /^\$([A-Za-z_]\w*)?\$/.exec(text.slice(i, i + 40)); if (m) { const j = text.indexOf(m[0], i + m[0].length); const e = j < 0 ? text.length : j; blank(cl, i + m[0].length, e); i = e + m[0].length; continue; } }
    i++;
  }
  return { noComment: nc.join(''), clean: cl.join('') };
}

const normName = (s) => s.replace(/"/g, '').toLowerCase().replace(/^public\./, '');
const NAME = '((?:"[^"]+"|[A-Za-z_]\\w*)(?:\\.(?:"[^"]+"|[A-Za-z_]\\w*))?)';
const tables = new Map(); // name -> {file, hasTenant, ...}
const rls = new Map(), force = new Map(), policy = new Map();
const tag = (m, k, f) => m.set(k, f);

function parseBody(body) {
  // tách theo dấu phẩy cấp 0
  const parts = []; let d = 0, cur = '';
  for (const ch of body) { if (ch === '(') d++; if (ch === ')') d--; if (ch === ',' && d === 0) { parts.push(cur); cur = ''; } else cur += ch; }
  parts.push(cur);
  return parts.map((p) => p.trim()).filter(Boolean);
}

for (const f of files) {
  const raw = fs.readFileSync(f, 'utf8').replace(/^﻿/, '');
  const r = rel(f);
  const head = raw.split(/\r?\n/).slice(0, 30).join('\n');
  const cap = /^\s*--\s*capability:\s*(.+)$/im.exec(head);
  if (!cap) err(r, 'H1-06-CAPABILITY', 'Thiếu header "-- capability: ID[, ID]" trong 30 dòng đầu');
  else { const ids = cap[1].split(/[,\s]+/).filter(Boolean); if (!ids.length || ids.some((x) => !/^[A-Z]{2,5}-\d{2}$/.test(x))) err(r, 'H1-06-CAPABILITY', `Header capability sai định dạng: ${cap[1]}`); }

  const { noComment, clean } = mask(raw);
  for (const m of noComment.matchAll(new RegExp(`ALTER\\s+TABLE\\s+(?:IF\\s+EXISTS\\s+)?(?:ONLY\\s+)?${NAME}\\s+(ENABLE|FORCE)\\s+ROW\\s+LEVEL\\s+SECURITY`, 'gi'))) tag(m[2].toUpperCase() === 'ENABLE' ? rls : force, normName(m[1]), r);
  for (const m of noComment.matchAll(new RegExp(`CREATE\\s+POLICY\\s+(?:"[^"]+"|\\w+)\\s+ON\\s+(?:ONLY\\s+)?${NAME}`, 'gi'))) tag(policy, normName(m[1]), r);

  // chia statement theo ';' trên clean, giữ vị trí để lấy comment gốc (adr)
  let start = 0;
  const stmts = [];
  for (let i = 0; i <= clean.length; i++) if (i === clean.length || clean[i] === ';') { stmts.push([start, i]); start = i + 1; }
  for (const [a, b] of stmts) {
    const s = clean.slice(a, b), rawS = raw.slice(a, b);
    const t = s.trim();
    if (!t) continue;
    const adr = /--\s*adr:\s*ADR-\w+/i.test(rawS) || /--\s*adr:\s*ADR-\w+/i.test(raw.slice(Math.max(0, a - 200), a).split('\n').slice(-2).join('\n'));
    if (/^(DROP\s+TABLE|TRUNCATE)\b/i.test(t) || /\bDROP\s+COLUMN\b/i.test(t) || /\bALTER\s+(COLUMN\s+\S+\s+)?(SET\s+DATA\s+)?TYPE\b/i.test(t) && /^ALTER\s+TABLE/i.test(t)) {
      if (!adr) err(r, 'H1-06-DESTRUCTIVE', `DDL phá dữ liệu cần "-- adr: ADR-xxx": ${t.slice(0, 80).replace(/\s+/g, ' ')}`);
    }
    if (/^(CREATE|ALTER)\b/i.test(t) && /\b(float|float4|float8|real|double\s+precision|money)\b/i.test(t.replace(/\bcreate\s+(or\s+replace\s+)?(function|procedure|trigger|policy|index)\b[\s\S]*/i, ''))) err(r, 'H1-06-NO-FLOAT', `Cấm float/real/double precision/money (dùng numeric): ${t.slice(0, 80).replace(/\s+/g, ' ')}`);

    const ct = new RegExp(`^CREATE\\s+(?:UNLOGGED\\s+)?TABLE\\s+(?:IF\\s+NOT\\s+EXISTS\\s+)?${NAME}\\s*(PARTITION\\s+OF|\\()`, 'i').exec(t);
    if (!ct) continue;
    const name = normName(ct[1]);
    const [schema, tbl] = name.includes('.') ? name.split('.') : ['public', name];
    if (SYSTEM_SCHEMAS.has(schema)) continue;
    if (/^PARTITION\s+OF/i.test(ct[2])) { // partition con: kế thừa cột từ cha
      tables.set(name, { file: r, child: true });
      continue;
    }
    const open = t.indexOf('(', ct[0].length - 1);
    let d = 0, end = -1;
    for (let k = open; k < t.length; k++) { if (t[k] === '(') d++; if (t[k] === ')' && --d === 0) { end = k; break; } }
    const body = t.slice(open + 1, end < 0 ? undefined : end);
    const tailPart = end < 0 ? '' : t.slice(end + 1);
    const cols = parseBody(body);
    const colDef = (n) => cols.find((c) => new RegExp(`^"?${n}"?\\s`, 'i').test(c));
    const tenant = colDef('tenant_id'), company = colDef('company_id');
    const rawBefore = raw.slice(Math.max(0, a - 300), a + (ct.index || 0)).split('\n').slice(-3).join('\n');
    const controlPlane = CONTROL_PLANE.has(tbl) || /--\s*scope:\s*control-plane/i.test(rawBefore + rawS.split('\n').slice(0, 2).join('\n'));
    const info = { file: r, hasTenant: !!tenant, controlPlane };
    tables.set(name, info);
    if (!controlPlane && !tenant) err(r, 'H1-06-TENANT', `${name}: thiếu cột tenant_id (control-plane phải có "-- scope: control-plane")`);
    if (company && !/\bNOT\s+NULL\b|\bPRIMARY\s+KEY\b/i.test(company)) err(r, 'H1-06-COMPANY', `${name}: company_id phải NOT NULL (company-scoped)`);
    if (PARTITIONED.has(tbl) && !/PARTITION\s+BY\s+RANGE/i.test(tailPart)) err(r, 'H1-06-PARTITION', `${name}: phải PARTITION BY RANGE (BP §7)`);
  }
}

for (const [name, info] of tables) {
  if (info.child || info.controlPlane || !info.hasTenant) continue;
  if (!rls.has(name)) err(info.file, 'H1-06-RLS', `${name}: thiếu ENABLE ROW LEVEL SECURITY`);
  if (!force.has(name)) err(info.file, 'H1-06-RLS', `${name}: thiếu FORCE ROW LEVEL SECURITY`);
  if (!policy.has(name)) err(info.file, 'H1-06-RLS', `${name}: thiếu CREATE POLICY`);
}

let squawk = 'skipped';
if (files.length && (args.includes('--squawk') || process.env.HARNESS_SQUAWK === '1')) {
  const probe = spawnSync('npx', ['--no-install', 'squawk', '--version'], { shell: true, encoding: 'utf8', cwd: ROOT });
  if (probe.status === 0) {
    const r = spawnSync('npx', ['--no-install', 'squawk', '--config', '.squawk.toml', ...files.map((x) => `"${x}"`)], { shell: true, encoding: 'utf8', cwd: ROOT });
    squawk = r.status === 0 ? 'ok' : 'failed';
    if (r.status !== 0) { process.stdout.write(r.stdout || ''); err('(squawk)', 'H1-06-SQUAWK', 'squawk báo lỗi'); }
  } else squawk = 'not-installed (bỏ qua; CI cài squawk-cli)';
}

console.log(`H1-06: ${files.length} migration, ${tables.size} bảng, ${errors.length} lỗi, squawk=${squawk}`);
for (const e of errors) console.log(`  [${e.rule}] ${e.file}: ${e.msg}`);
process.exit(errors.length ? 1 : 0);
