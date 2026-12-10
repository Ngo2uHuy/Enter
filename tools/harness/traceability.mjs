#!/usr/bin/env node
// H1-08: traceability ID capability giữa code/test/migration và catalog/manifest.
// Dùng: node traceability.mjs [--release S1|S2] [--require-complete]
import fs from 'node:fs';
import path from 'node:path';
import { ROOT, readJson, walk, rel } from './lib.mjs';

const args = process.argv.slice(2);
const ri = args.indexOf('--release');
const release = ri >= 0 ? args[ri + 1] : 'S1';
const requireComplete = args.includes('--require-complete');
const SLICE_COUNT_S1 = 11;
const IDS = /\b[A-Z]{2,5}-\d{2}\b/g;
const problems = [];

const manifest = readJson(path.join(ROOT, 'plans', 'release-manifest.json'));
const caps = new Map(manifest.capabilities.map((c) => [c.id, c]));
const catalogText = fs.readFileSync(path.join(ROOT, 'plans', 'ERP-FUNCTION-CATALOG.md'), 'utf8');
const catalogIds = new Set([...catalogText.matchAll(/^\|\s*([A-Z]{2,5}-\d{2})\s*\|/gm)].map((m) => m[1]));
const known = new Set([...caps.keys(), ...catalogIds]);

// Manifest <-> catalog
for (const id of caps.keys()) if (!catalogIds.has(id)) problems.push(`manifest ID không có dòng trong catalog: ${id}`);
const rel_ = manifest.releases?.[release];
if (!rel_) { console.error(`Release ${release} không có trong manifest`); process.exit(2); }
const full = rel_.full_ids || [], slices = rel_.slice_ids || [];
for (const id of [...full, ...slices]) if (!caps.has(id)) problems.push(`release ${release} tham chiếu ID không có trong capabilities[]: ${id}`);
if (release === 'S1') {
  const declared = manifest.capabilities.filter((c) => c.s1_slice).map((c) => c.id).sort();
  if (slices.length !== SLICE_COUNT_S1) problems.push(`manifest S1.slice_ids có ${slices.length}/${SLICE_COUNT_S1} lát`);
  const miss = declared.filter((x) => !slices.includes(x)), extra = slices.filter((x) => !declared.includes(x));
  if (miss.length || extra.length) problems.push(`S1.slice_ids lệch s1_slice trong capabilities: thiếu [${miss}] thừa [${extra}]`);
  for (const id of full) if (caps.get(id)?.full_delivery_release !== 'S1') problems.push(`S1.full_ids chứa ${id} nhưng full_delivery_release=${caps.get(id)?.full_delivery_release}`);
}

// Quét code
const refs = new Map(); // id -> [{file, kind}]
const unknown = [];
const add = (id, file, kind) => {
  if (!known.has(id)) { unknown.push({ id, file, kind }); return; }
  if (!refs.has(id)) refs.set(id, []);
  refs.get(id).push({ file, kind });
};
const idsIn = (s) => [...s.matchAll(/["'`]([^"'`]*)["'`]/g)].map((m) => m[1]);
const anyIdLike = /^[A-Za-z]{2,6}-\d{1,3}$/;

const roots = ['src', 'tests'].map((d) => path.join(ROOT, d));
const scanned = [];
for (const dir of roots) {
  const isTest = path.basename(dir) === 'tests';
  for (const f of walk(dir, (p) => /\.(cs|ts|tsx|js|jsx|mjs|sql)$/i.test(p))) {
    const text = fs.readFileSync(f, 'utf8');
    const r = rel(f), ext = path.extname(f).toLowerCase();
    scanned.push(r);
    const kind = isTest || /\.(test|spec)\.[jt]sx?$|\.Tests?[\\/]/.test(r) ? 'test' : ext === '.sql' ? 'migration' : 'code';
    const push = (s) => { for (const cand of idsIn(s)) if (anyIdLike.test(cand) || /^[A-Z]{2,5}-\d{2}$/.test(cand)) add(cand, r, kind); };
    if (ext === '.cs') for (const m of text.matchAll(/\[\s*(?:assembly:\s*)?Capability(?:Attribute)?\s*\(([^)]*)\)/g)) push(m[1]);
    else if (ext === '.sql') { for (const m of text.matchAll(/^\s*--\s*capability:\s*(.+)$/gim)) for (const id of m[1].split(/[,\s]+/).filter(Boolean)) add(id, r, 'migration'); }
    else for (const m of text.matchAll(/["']?capability["']?\s*:\s*(\[[^\]]*\]|["'][^"']*["'])/g)) push(m[1]);
  }
}

const targets = [...new Set([...full, ...slices])];
const missing = targets.filter((id) => !refs.has(id) || !refs.get(id).some((x) => x.kind !== 'test'));
const withCode = targets.length - missing.length;
const out = {
  release, generated_from: { manifest: 'plans/release-manifest.json', catalog: 'plans/ERP-FUNCTION-CATALOG.md' },
  files_scanned: scanned.length, target_count: targets.length, with_code: withCode, missing_code: missing,
  missing_slice_ids: missing.filter((x) => slices.includes(x)), unknown_ids: unknown, manifest_problems: problems,
  refs: Object.fromEntries([...refs].map(([k, v]) => [k, v])),
};
fs.mkdirSync(path.join(ROOT, 'tools', 'harness', 'out'), { recursive: true });
fs.writeFileSync(path.join(ROOT, 'tools', 'harness', 'out', 'traceability.json'), JSON.stringify(out, null, 2));

console.log(`H1-08 ${release}: ${targets.length} ID mục tiêu (full ${full.length} + slice ${slices.length}); có code ${withCode}; thiếu code ${missing.length}; file quét ${scanned.length}`);
if (unknown.length) for (const u of unknown.slice(0, 20)) console.log(`  [UNKNOWN] ${u.id} @ ${u.file}`);
for (const p of problems) console.log(`  [MANIFEST] ${p}`);
const fail = unknown.length > 0 || problems.length > 0 || (requireComplete && missing.length > 0);
if (requireComplete && missing.length) console.log(`  [INCOMPLETE] ${missing.length} ID chưa có code`);
console.log(`Chi tiết: tools/harness/out/traceability.json`);
process.exit(fail ? 1 : 0);
