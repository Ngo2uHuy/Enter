#!/usr/bin/env node
// H1-01 (chặn runtime test trước code complete, SEQ-01) + H1-02 (chặn push/deploy/DB thật/gửi ra ngoài).
// Hook PreToolUse của Claude Code: đọc JSON stdin, exit 2 + stderr để chặn. Fail-closed khi không đọc được input.
import fs from 'node:fs';
import path from 'node:path';
import { ROOT, readJson } from './lib.mjs';

const MAX_DEPTH = 4;
const SHELLS = new Set(['bash', 'sh', 'zsh', 'dash', 'ksh', 'pwsh', 'powershell', 'cmd']);
const WRAPPERS = new Set(['sudo', 'time', 'nohup', 'env', 'command', 'exec', 'call', 'builtin', 'xargs', 'nice', 'timeout', 'wsl', 'start', 'start-process', 'invoke-expression', 'iex', 'invoke-command', 'icm', 'cmd.exe']);
const TEST_TOOLS = new Set(['vitest', 'jest', 'playwright', 'cypress', 'k6', 'pytest', 'mocha', 'karma', 'wdio', 'newman', 'locust', 'artillery', 'bombardier', 'wrk', 'vegeta', 'xunit', 'nunit', 'benchmarkdotnet']);
const TASK_RUNNERS = new Set(['nx', 'turbo', 'ng', 'make', 'just', 'task', 'gradle', 'mvn']);
const NPM_FAMILY = new Set(['npm', 'pnpm', 'yarn', 'bun']);
const NPX_FAMILY = new Set(['npx', 'bunx', 'pnpx']);
const NPM_NOVAL = new Set(['--prefix', '-C', '--workspace', '-w', '--filter', '-F', '--cwd', '--dir', '--userconfig']);
const INSTALL_SUBS = new Set(['i', 'install', 'ci', 'add', 'remove', 'rm', 'uninstall', 'audit', 'ls', 'list', 'view', 'info', 'outdated', 'pack', 'init', 'config', 'cache', 'prune', 'dedupe', 'why']);
const STATIC_SCRIPT_PREFIX = new Set(['lint', 'typecheck', 'tsc', 'format', 'build', 'prettier', 'eslint', 'types', 'check', 'fmt', 'clean', 'dev', 'start', 'preview', 'codegen']);
const TESTLIKE = /(^|[:\-_.])(test|tests|e2e|spec|bench|benchmark|perf|load|k6|vitest|jest|playwright|cypress|coverage|a11y|visual)([:\-_.]|$)/i;
const TESTFILE = /^(run[-_]?)?(all[-_]?)?(tests?|e2e|bench(mark)?s?|load[-_]?test|perf[-_]?test)([-_.][\w.-]*)?\.(sh|ps1|cmd|bat|mjs|cjs|js|py|ts)$/i;
const LOCAL = /^(localhost|127\.0\.0\.1|\[?::1\]?)$/i;

const baseName = (t) => path.basename(t.replace(/\\/g, '/')).toLowerCase().replace(/\.(exe|cmd|bat|ps1)$/, '');

function tokenize(cmd) {
  const segs = [];
  let toks = [], cur = '', has = false, q = null, op = '';
  const pt = () => { if (has) toks.push(cur); cur = ''; has = false; };
  const ps = (nop) => { pt(); if (toks.length) segs.push({ op, tokens: toks }); toks = []; op = nop; };
  for (let i = 0; i < cmd.length; i++) {
    const c = cmd[i];
    if (q) {
      if (c === q) q = null;
      else if (c === '\\' && q === '"' && cmd[i + 1] === '"') cur += cmd[++i];
      else cur += c;
      continue;
    }
    if (c === '"' || c === "'") { q = c; has = true; continue; }
    if (c === ' ' || c === '\t' || c === '\r') { pt(); continue; }
    if (c === '\n' || c === ';' || c === '(' || c === ')' || c === '`') { ps(c); continue; }
    if ((c === '{' || c === '}') && (!cmd[i + 1] || /\s/.test(cmd[i + 1])) && (i === 0 || /\s/.test(cmd[i - 1]))) { ps(c); continue; }
    if (c === '&') {
      if (cmd[i + 1] === '&') { i++; ps('&&'); continue; }
      if (cmd[i - 1] === '>' || cmd[i + 1] === '>') { cur += c; has = true; continue; }
      ps('&'); continue;
    }
    if (c === '|') { if (cmd[i + 1] === '|') i++; ps(cmd[i] === '|' && cmd[i - 1] === '|' ? '||' : '|'); continue; }
    cur += c; has = true;
  }
  ps('');
  return segs;
}

function stripLead(tokens) {
  const env = [];
  let t = [...tokens];
  for (;;) {
    if (!t.length) break;
    const h = t[0];
    if (/^(\$env:)?[A-Za-z_][\w]*=/.test(h)) { env.push(h); t.shift(); continue; }
    const b = baseName(h);
    if (h === '&' || h === '.' || WRAPPERS.has(b)) {
      t.shift();
      while (t.length && (/^[-\/][A-Za-z]/.test(t[0]) && !/^\/(c|k)$/i.test(t[0]) || /^\d+[smhd]?$/.test(t[0]))) t.shift();
      continue;
    }
    break;
  }
  return { env, tokens: t };
}

const firstNonOpt = (toks) => {
  for (let i = 0; i < toks.length; i++) {
    if (NPM_NOVAL.has(toks[i])) { i++; continue; }
    if (!toks[i].startsWith('-')) return i;
  }
  return -1;
};

function readScript(file, cwd) {
  for (const base of [cwd, ROOT]) {
    const p = path.resolve(base, file);
    try { const s = fs.statSync(p); if (s.isFile() && s.size < 262144) return { p, text: fs.readFileSync(p, 'utf8') }; } catch { /* không tồn tại */ }
  }
  return null;
}

function npmScriptBody(name, cwd, tokens) {
  const dirs = [cwd, ROOT, path.join(ROOT, 'src', 'web')];
  const pi = tokens.findIndex((t) => t === '--prefix' || t === '-C' || t === '--cwd' || t === '--dir');
  if (pi >= 0 && tokens[pi + 1]) dirs.unshift(path.resolve(cwd, tokens[pi + 1]));
  const out = [];
  for (const d of dirs) {
    try { const s = JSON.parse(fs.readFileSync(path.join(d, 'package.json'), 'utf8')).scripts || {}; for (const k of [name, 'pre' + name, 'post' + name]) if (s[k]) out.push(s[k]); } catch { /* không có */ }
  }
  return out;
}

// Trả về mảng finding {cat:'test'|'h102', id, reason}
function analyze(text, ctx, depth = 0, out = [], inherit = {}) {
  if (depth > MAX_DEPTH) return out;
  const segs = tokenize(text);
  let prevName = '';
  for (const seg of segs) {
    const { env, tokens } = stripLead(seg.tokens);
    if (!tokens.length) { prevName = ''; continue; }
    const name = baseName(tokens[0]);
    const args = tokens.slice(1);
    const lower = args.map((a) => a.toLowerCase());
    const joined = [name, ...args].join(' ');
    const add = (cat, id, reason) => out.push({ cat, id, reason });

    // H1-02 regex rules
    for (const r of ctx.rules) if (r.type === 'regex' && new RegExp(r.pattern, r.flags || '').test(joined)) add('h102', r.id, r.reason);
    const rule = (type) => ctx.rules.find((r) => r.type === type);

    if (rule('pipe-exec') && seg.op === '|' && ['curl', 'wget', 'iwr', 'irm', 'invoke-webrequest', 'invoke-restmethod'].includes(prevName) && ([...SHELLS, 'iex', 'invoke-expression', 'node', 'python', 'python3'].includes(name))) add('h102', 'H1-02-PIPE-EXEC', rule('pipe-exec').reason);

    // Tải về thực thi: shell -c / -Command
    if (SHELLS.has(name)) {
      const i = args.findIndex((a) => /^-([a-z]*c|command|c)$/i.test(a) || /^\/[ck]$/i.test(a));
      if (args.some((a) => /^-(e|ec|encodedcommand)$/i.test(a))) add('test', 'H1-01', 'EncodedCommand không kiểm tra được nội dung');
      if (i >= 0) analyze(args.slice(i + 1).join(' '), ctx, depth + 1, out);
      else { const f = args.find((a) => !a.startsWith('-')); if (f) scriptFile(f, ctx, depth, out, add); }
    } else if (name === 'node' || /^python3?$|^py$/.test(name) || name === 'deno' || name === 'bun' && args[0] && /\.(m?js|ts)$/.test(args[0])) {
      const f = args.find((a) => !a.startsWith('-')); if (f) scriptFile(f, ctx, depth, out, add);
    } else if (/\.(sh|ps1|cmd|bat)$/i.test(tokens[0])) {
      scriptFile(tokens[0], ctx, depth, out, add);
    }
    if (['start-process', 'invoke-expression', 'iex', 'invoke-command', 'icm'].includes(baseName(seg.tokens[0] || ''))) analyze(tokens.join(' '), ctx, depth + 1, out);

    // H1-01: test runners
    if (name === 'dotnet') {
      const si = firstNonOpt(lower);
      const sub = si >= 0 ? lower[si] : '';
      if (sub === 'test' || sub === 'vstest') add('test', 'H1-01', 'dotnet test/vstest');
      else if (sub === 'watch') analyze('dotnet ' + args.slice(si + 1).join(' '), ctx, depth + 1, out);
      else if (sub === 'run' && (lower.some((a) => /(^|[\/\\])tests?([\/\\]|$)|\.tests?(\.|[\/\\]|$)|tests?\.csproj/.test(a)) || /^tests(\/|$)/.test(ctx.relCwd))) add('test', 'H1-01', 'dotnet run trên project test');
      else if (sub === 'exec' && lower.some((a) => /tests?\.dll$/.test(a))) add('test', 'H1-01', 'dotnet exec test dll');
      else if ((sub === 'msbuild' || sub === 'build') && lower.some((a) => /^[-\/]t(arget)?[:=].*(vstest|test)/.test(a))) add('test', 'H1-01', 'msbuild target test');
    } else if (TEST_TOOLS.has(name) || /\.tests?\.(dll|exe)$/.test(name)) {
      add('test', 'H1-01', name);
    } else if (TASK_RUNNERS.has(name) && lower.some((a) => TESTLIKE.test(a))) {
      add('test', 'H1-01', `${name} ${args.join(' ')}`);
    } else if (NPX_FAMILY.has(name) || (NPM_FAMILY.has(name) && ['dlx', 'exec', 'x'].includes(lower[firstNonOpt(lower)] || ''))) {
      let rest = args;
      if (!NPX_FAMILY.has(name)) rest = args.slice(firstNonOpt(lower) + 1);
      for (let i = 0; i < rest.length; i++) { if (['-p', '--package', '-c'].includes(rest[i])) { i++; continue; } if (rest[i].startsWith('-')) continue; rest = rest.slice(i); break; }
      if (rest.length) analyze(rest.join(' '), ctx, depth + 1, out);
    } else if (NPM_FAMILY.has(name)) {
      const si = firstNonOpt(lower);
      if (si >= 0) {
        let sub = lower[si], script = sub, restIdx = si + 1;
        if (['run', 'run-script', 'r', 'exec'].includes(sub) && sub !== 'exec') { script = lower[firstNonOpt(lower.slice(si + 1)) + si + 1] || ''; }
        if (!INSTALL_SUBS.has(sub) && script) {
          const pre = script.split(':')[0];
          const bodies = npmScriptBody(args[lower.indexOf(script)] || script, ctx.cwd, args);
          if (TESTLIKE.test(script) && !STATIC_SCRIPT_PREFIX.has(pre)) add('test', 'H1-01', `${name} ${script}`);
          else for (const b of bodies) analyze(b, ctx, depth + 1, out);
        }
        void restIdx;
      }
    }
    const f0 = args.find((a) => !a.startsWith('-'));
    if (!SHELLS.has(name) && TESTFILE.test(baseNameRaw(f0 || tokens[0]))) add('test', 'H1-01', `wrapper ${f0 || tokens[0]}`);

    // H1-02: DB host
    const DB = new Set(['psql', 'pg_restore', 'pgcli', 'createdb', 'dropdb', 'pg_dumpall', 'flyway', 'dbmate', 'liquibase', 'sqitch', 'node-pg-migrate', 'atlas', 'goose', 'migrate']);
    const isEf = name === 'dotnet' && lower.includes('ef') && (lower.includes('update') || lower.includes('script') || lower.includes('bundle'));
    const efLike = isEf || ['flyway', 'dbmate', 'liquibase', 'sqitch', 'node-pg-migrate', 'atlas', 'goose', 'migrate'].includes(name);
    if (DB.has(name) || isEf) {
      const hosts = [];
      for (const e of env) { const m = /(?:PGHOST|PGHOSTADDR)=(.+)/i.exec(e); if (m) hosts.push(m[1]); }
      for (let i = 0; i < args.length; i++) {
        const a = args[i];
        if (/^(-h|--host)$/.test(a) && args[i + 1]) hosts.push(args[i + 1]);
        else if (/^--host=/.test(a)) hosts.push(a.slice(7));
        else if (/^-h\S/.test(a) && name === 'psql') hosts.push(a.slice(2));
        for (const m of a.matchAll(/(?:^|[\s;])(?:host|server|data source)=([^;\s]+)/gi)) hosts.push(m[1]);
        for (const m of a.matchAll(/(?:postgres(?:ql)?|jdbc:postgresql|mysql|sqlserver|mssql):\/\/(?:[^@\/\s]*@)?(\[[^\]]+\]|[^:\/?\s,]+)/gi)) hosts.push(m[1]);
      }
      const bad = hosts.filter((h) => !(LOCAL.test(h) || h.startsWith('/')));
      if (bad.length) add('h102', 'H1-02-DB-REMOTE', `${rule('db-host').reason} (host: ${bad[0]})`);
      else if (efLike && !hosts.length) add('h102', 'H1-02-DB-REMOTE', `${rule('db-host').reason} (không có host localhost tường minh)`);
      ctx.dbTool = true;
    }

    // H1-02: HTTP write
    if (['curl', 'wget', 'iwr', 'irm', 'invoke-webrequest', 'invoke-restmethod', 'http', 'https', 'xh'].includes(name)) {
      const ps = name.startsWith('i');
      const w = /^(post|put|patch|delete)$/i;
      let write = false;
      for (let i = 0; i < args.length; i++) {
        const a = args[i], la = a.toLowerCase();
        if (['-x', '--request', '-method', '--method'].includes(la) && w.test(args[i + 1] || '')) write = true;
        if (/^(-x|--method=)(post|put|patch|delete)$/i.test(a)) write = true;
        if (/^(-d|-f|-t|--data(-\w+)?|--form(-string)?|--upload-file|--json|--post-data|--post-file|--body-data)(=|$)/.test(a) && !ps) write = true;
        if (ps && ['-body', '-infile'].includes(la)) write = true;
        if (['http', 'https', 'xh'].includes(name) && w.test(a)) write = true;
      }
      if (write) {
        let urls = args.map((a) => /^(?:https?|ftp):\/\/(?:[^@\/]*@)?(\[[^\]]+\]|[^\/:?#\s]+)/i.exec(a)?.[1]).filter(Boolean);
        if (!urls.length) urls = args.filter((a) => !a.startsWith('-') && !a.startsWith('@') && !w.test(a) && /^([\w.-]+\.[\w.-]+|localhost)(:\d+)?(\/\S*)?$/i.test(a)).map((a) => a.split(/[:\/]/)[0]);
        const bad = urls.filter((h) => !LOCAL.test(h));
        if (bad.length || !urls.length) add('h102', 'H1-02-HTTP-WRITE', `${rule('http-write').reason}${bad[0] ? ` (host: ${bad[0]})` : ' (không xác minh được host)'}`);
      }
    }
    prevName = name;
  }
  if (depth === 0 && ctx.dbTool) {
    const m = /PG(?:HOST|HOSTADDR)\W+([^\s;&'"]+)/i.exec(text);
    if (m && !LOCAL.test(m[1]) && !m[1].startsWith('/')) out.push({ cat: 'h102', id: 'H1-02-DB-REMOTE', reason: `${ctx.rules.find((r) => r.type === 'db-host').reason} (PGHOST=${m[1]})` });
  }
  return out;
}

function baseNameRaw(t) { return path.basename(String(t).replace(/\\/g, '/')); }

function scriptFile(f, ctx, depth, out, add) {
  if (TESTFILE.test(baseNameRaw(f))) { add('test', 'H1-01', `wrapper ${f}`); return; }
  const s = readScript(f, ctx.cwd);
  if (!s) return;
  const r = path.relative(ROOT, s.p).split(path.sep).join('/');
  if (r.startsWith('tools/harness/') || r.includes('node_modules/')) return;
  if (/\.(sh|ps1|cmd|bat)$/i.test(s.p)) {
    const body = s.text.split(/\r?\n/).filter((l) => !/^\s*(#|::|rem\b)/i.test(l)).join('\n');
    analyze(body, ctx, depth + 1, out);
  } else if (/\.(m?js|cjs|ts|py)$/i.test(s.p)) {
    if (/\bdotnet['"]?\s*,\s*\[?\s*['"](v?test)['"]|dotnet\s+(v?test)\b|\b(vitest|playwright|cypress|jest)\b\s*['"\s]|['"](k6)['"]/i.test(s.text)) add('test', 'H1-01', `script ${r} gọi test runner`);
  }
}

// SEQ-01(i): chỉ spike trong spikes/, không tham chiếu src/ hoặc tests/ (kể cả qua cwd hoặc '..')
function spikeAllowed(cmd, relCwd) {
  const inSpikeCwd = relCwd === 'spikes' || relCwd.startsWith('spikes/');
  const mentions = /(^|[\s"'=:\/\\])(\.[\/\\])?spikes[\/\\]/i.test(cmd);
  const refsProduct = /(^|[\s"'=:\/\\])(\.{0,2}[\/\\])*(src|tests)([\/\\\s"']|$)/i.test(cmd) || /\.\.[\/\\]/.test(cmd) || /^(src|tests)(\/|$)/.test(relCwd);
  return (inSpikeCwd || mentions) && !refsProduct;
}

function main(raw) {
  let input;
  try { input = JSON.parse(raw); } catch { return block('[H1] Không đọc được JSON hook input; chặn mặc định (fail-closed).'); }
  const cmd = input?.tool_input?.command;
  if (typeof cmd !== 'string' || !cmd.trim()) return 0;
  const cwd = path.resolve(input.cwd || process.cwd());
  const relCwd = path.relative(ROOT, cwd).split(path.sep).join('/');
  let rules;
  try { rules = readJson(path.join(ROOT, 'tools', 'harness', 'blocked-commands.json')).rules; } catch { return block('[H1-02] Không đọc được tools/harness/blocked-commands.json; chặn mặc định.'); }
  let state = {};
  try { state = readJson(path.join(ROOT, 'release-state.json')); } catch { /* fail-closed: coi như chưa code complete */ }
  const ctx = { cwd, relCwd, rules, dbTool: false };
  const found = analyze(cmd, ctx);
  const h102 = found.filter((f) => f.cat === 'h102');
  if (h102.length) return block(`[${h102[0].id}] Lệnh bị chặn: ${h102[0].reason} Nới luật cần ADR (tools/harness/README.md).`);
  const tests = found.filter((f) => f.cat === 'test');
  if (tests.length && state.code_complete !== true) {
    if (spikeAllowed(cmd, relCwd)) return 0;
    return block(`[H1-01] Lệnh bị chặn theo SEQ-01: release ${state.release || '?'} chưa code_complete (release-state.json) nên không được chạy test/benchmark runtime (${tests[0].reason}). Cho phép: build/restore/lint/typecheck/format; spike trong spikes/ không tham chiếu src/ hoặc tests/ (SEQ-01 i).`);
  }
  return 0;
}

function block(msg) { process.stderr.write(msg + '\n'); return 2; }

let buf = '';
process.stdin.setEncoding('utf8');
process.stdin.on('data', (d) => (buf += d));
process.stdin.on('end', () => process.exit(main(buf)));
