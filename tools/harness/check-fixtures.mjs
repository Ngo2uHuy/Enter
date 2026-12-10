#!/usr/bin/env node
// Static fixture/schema contract check only. Does not execute SQL or prove FK/business correctness.
import fs from 'node:fs';
import path from 'node:path';
import { ROOT } from './lib.mjs';

const migrationDir = path.join(ROOT, 'src/backend/Erp.Infrastructure/Persistence/Migrations');
const fixtureDir = path.join(ROOT, 'tests/fixtures');
const tables = new Map();
const errors = [];
function stripComments(sql) { return sql.replace(/--[^\r\n]*/g, '').replace(/\/\*[\s\S]*?\*\//g, ''); }
function splitColumns(body) {
  const parts = []; let depth = 0; let quoted = false; let start = 0;
  for (let i = 0; i < body.length; i++) {
    if (body[i] === "'") {
      if (quoted && body[i + 1] === "'") { i++; continue; }
      quoted = !quoted;
    }
    if (quoted) continue;
    if (body[i] === '(') depth++;
    if (body[i] === ')') depth--;
    if (body[i] === ',' && depth === 0) { parts.push(body.slice(start, i)); start = i + 1; }
  }
  parts.push(body.slice(start));
  return parts;
}
function addColumn(columns, text) {
  const m = /^\s*(\w+)\s+([\s\S]+)$/.exec(text);
  if (!m || /^(CONSTRAINT|PRIMARY|FOREIGN|UNIQUE|CHECK|EXCLUDE)$/i.test(m[1])) return;
  columns.set(m[1].toLowerCase(), { required: /\bNOT\s+NULL\b/i.test(m[2]) && !/\b(DEFAULT|GENERATED)\b/i.test(m[2]) });
}
for (const file of fs.readdirSync(migrationDir).filter((f) => /^V\d+__.*\.sql$/.test(f)).sort()) {
  const sql = stripComments(fs.readFileSync(path.join(migrationDir, file), 'utf8'));
  for (const m of sql.matchAll(/CREATE\s+TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?(\w+\.\w+)\s*\(/gi)) {
    const start = m.index + m[0].length; let depth = 1; let quoted = false; let end = start;
    for (; end < sql.length && depth; end++) {
      if (sql[end] === "'") {
        if (quoted && sql[end + 1] === "'") { end++; continue; }
        quoted = !quoted;
      }
      if (quoted) continue;
      if (sql[end] === '(') depth++;
      if (sql[end] === ')') depth--;
    }
    const columns = new Map();
    for (const part of splitColumns(sql.slice(start, end - 1))) addColumn(columns, part);
    tables.set(m[1].toLowerCase(), columns);
  }
  for (const m of sql.matchAll(/ALTER\s+TABLE\s+(\w+\.\w+)\s+([\s\S]*?);/gi)) {
    const columns = tables.get(m[1].toLowerCase());
    if (!columns) continue;
    for (const part of splitColumns(m[2])) {
      const added = /^\s*ADD\s+COLUMN\s+([\s\S]+)$/i.exec(part);
      if (added) addColumn(columns, added[1]);
    }
  }
}
const files = fs.readdirSync(fixtureDir).filter((f) => /^s1-.*\.sql$/.test(f)).sort();
const coverage = new Set(); let inserts = 0;
for (const file of files) {
  const sql = stripComments(fs.readFileSync(path.join(fixtureDir, file), 'utf8'));
  if (/\b(?:TRUNCATE|DISABLE\s+TRIGGER|DISABLE\s+ROW\s+LEVEL|session_replication_role|BYPASSRLS)\b/i.test(sql)) errors.push(`${file}: forbidden constraint/security bypass`);
  for (const m of sql.matchAll(/INSERT\s+INTO\s+(\w+\.\w+)\s*\(([^)]+)\)/gi)) {
    inserts++;
    const name = m[1].toLowerCase();
    const columns = tables.get(name);
    if (!columns) { errors.push(`${file}: unknown table ${name}`); continue; }
    coverage.add(name);
    const provided = m[2].split(',').map((c) => c.trim().toLowerCase());
    if (new Set(provided).size !== provided.length) errors.push(`${file}: duplicate column in ${name}`);
    for (const col of provided) if (!columns.has(col)) errors.push(`${file}: unknown column ${name}.${col}`);
    for (const [col, spec] of columns) if (spec.required && !provided.includes(col)) errors.push(`${file}: missing required ${name}.${col}`);
  }
}
const unseeded = [...tables.keys()].filter((t) => !coverage.has(t)).sort();
console.log(`S1 fixture STATIC contract: ${files.length} files, ${inserts} INSERT statements, ${coverage.size}/${tables.size} tables targeted, ${unseeded.length} not targeted, ${errors.length} errors. SQL grammar/FK/triggers/RLS NOT executed.`);
for (const error of errors) console.error(error);
const out = path.join(ROOT, 'tools/harness/out'); fs.mkdirSync(out, { recursive: true });
fs.writeFileSync(path.join(out, 'fixtures-static.json'), JSON.stringify({ static_only: true, files, tables_targeted: [...coverage].sort(), tables_not_targeted: unseeded, errors }, null, 2) + '\n');
process.exitCode = errors.length ? 1 : 0;
