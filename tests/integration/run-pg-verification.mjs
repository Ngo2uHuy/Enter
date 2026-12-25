#!/usr/bin/env node
// WP-10 PostgreSQL 18 & 17 live migration + invariants + RLS/posting verification runner.
// Chỉ chạy sau khi code_complete=true (SEQ-01). Dựng container tạm, xóa sạch sau khi xong.
import fs from 'node:fs';
import path from 'node:path';
import { spawnSync } from 'node:child_process';
import { createHash, randomBytes } from 'node:crypto';

const ROOT = path.resolve(import.meta.dirname, '..', '..');
const MIG_DIR = path.join(ROOT, 'src', 'backend', 'Erp.Infrastructure', 'Persistence', 'Migrations');
const args = process.argv.slice(2);
if (args.includes('--help')) {
  console.log('node tests/integration/run-pg-verification.mjs [--keep] [postgres:18-alpine postgres:17-alpine]');
  console.log('Creates isolated local DBs, applies migrations, loads synthetic fixtures and verifies SQL. --keep retains successful DBs for inspection via docker exec. Requires S1 code complete.');
  process.exit(0);
}
const keep = args.includes('--keep');
const IMAGES = args.filter((a) => a !== '--keep');
if (!IMAGES.length) IMAGES.push('postgres:18-alpine', 'postgres:17-alpine');
if (IMAGES.some((i) => !/^postgres:(17|18)-alpine$/.test(i))) throw new Error('Only local verification PostgreSQL 17/18 Alpine images are allowed.');
const state = JSON.parse(fs.readFileSync(path.join(ROOT, 'release-state.json'), 'utf8').replace(/^\uFEFF/, ''));
const manifest = fs.readFileSync(path.join(ROOT, 'plans', 'release-manifest.json'));
const VALID_RELEASES = new Set(['S1', 'S2', 'M', 'E', 'T']);
if (!VALID_RELEASES.has(state.release) || state.code_complete !== true || state.runtime_tests_allowed !== true ||
    state.scope_manifest_sha256 !== createHash('sha256').update(manifest).digest('hex')) {
  throw new Error(`SEQ-01: ${state.release ?? 'release'} code complete, runtime permission and current scope manifest checksum are required. No container was created.`);
}
const OUT = path.join(ROOT, 'tools', 'harness', 'out', 'wp10-postgres');
fs.mkdirSync(OUT, { recursive: true });
const report = { started_at: new Date().toISOString(), release: state.release, scope: `${state.release} local synthetic verification; not benchmark, legal or production evidence`, images: [] };

function run(cmd, args, input) {
  const r = spawnSync(cmd, args, { input, encoding: 'utf8', maxBuffer: 20 * 1024 * 1024, timeout: 120_000 });
  if (r.status !== 0) {
    throw new Error(`${cmd} failed (exit ${r.status}):\n${r.error?.message ?? ''}\n${r.stdout ?? ''}\n${r.stderr ?? ''}`);
  }
  return (r.stdout ?? '') + (r.stderr ?? '');
}

function sleepMs(ms) {
  Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, ms);
}

const migFiles = fs.readdirSync(MIG_DIR).filter((f) => /^V\d+__.*\.sql$/i.test(f)).sort();

for (const image of IMAGES) {
  const name = `erp-wp10-${image.replace(/[^a-z0-9]/gi, '-')}-${Date.now()}`;
  const result = { image, container: name, passed: false, retained: false, migrations_applied: 0, checks: [] };
  report.images.push(result);
  console.log(`\n=== WP-10 PG VERIFY: ${image} (${migFiles.length} migrations) ===`);
  try {
    run('docker', ['run', '-d', '--rm', '--network', 'none', '--memory', '2g', '--cpus', '2', '--label', 'erp.purpose=wp10-synthetic', '--name', name,
      '-e', `POSTGRES_PASSWORD=${randomBytes(24).toString('hex')}`, '-e', 'POSTGRES_DB=erp_verify', image]);
    let ready = false;
    for (let i = 0; i < 40; i++) {
      const p = spawnSync('docker', ['exec', name, 'pg_isready', '-h', '127.0.0.1', '-U', 'postgres', '-d', 'erp_verify'], { encoding: 'utf8' });
      if (p.status === 0) { ready = true; break; }
      sleepMs(500);
    }
    if (!ready) throw new Error(`Postgres container ${name} not ready in time.`);

    for (const file of migFiles) {
      const sql = fs.readFileSync(path.join(MIG_DIR, file), 'utf8').replace(/^\uFEFF/, '');
      const bootstrap = sql.split(/\r?\n/).slice(0, 10).some((l) => l.trim() === '-- run-as: bootstrap');
      const wrapped = bootstrap
        ? `BEGIN;\n${sql}\nCOMMIT;\n`
        : `BEGIN;\nSET LOCAL ROLE erp_owner;\n${sql}\nRESET ROLE;\nCOMMIT;\n`;
      run('docker', ['exec', '-i', name, 'psql', '-U', 'postgres', '-d', 'erp_verify', '-v', 'ON_ERROR_STOP=1', '-q'], wrapped);
      result.migrations_applied++;
    }
    console.log(`  [OK] Applied ${migFiles.length}/${migFiles.length} migrations on ${image}`);

    const fixturePaths = ['s1-foundation.sql', 's1-commercial.sql', 's1-operations.sql'];
    const fixtureSql = fixturePaths.map((f) => fs.readFileSync(path.join(ROOT, 'tests', 'fixtures', f), 'utf8')).join('\n');
    const fixtureOutput = run('docker', ['exec', '-i', name, 'psql', '-U', 'postgres', '-d', 'erp_verify', '-v', 'ON_ERROR_STOP=1'],
      `BEGIN;\n${fixtureSql}\nSET CONSTRAINTS ALL IMMEDIATE;\nCOMMIT;\n`);
    fs.writeFileSync(path.join(OUT, `${image.replace(':', '-')}-seed.log`), fixtureOutput);
    result.checks.push('synthetic-fixtures');
    for (const file of ['verify-sql-invariants.sql', 'verify-live-rls-and-posting.sql', 'verify-synthetic-fixtures.sql']) {
      const sql = fs.readFileSync(path.join(ROOT, 'tests', 'integration', file), 'utf8');
      const output = run('docker', ['exec', '-i', name, 'psql', '-U', 'postgres', '-d', 'erp_verify', '-v', 'ON_ERROR_STOP=1'], sql);
      fs.writeFileSync(path.join(OUT, `${image.replace(':', '-')}-${file}.log`), output);
      result.checks.push(file);
      console.log(`  [OK] ${file}`);
    }
    result.passed = true;
    result.retained = keep;
    if (keep) console.log(`  Synthetic DB retained: docker exec -it ${name} psql -U postgres -d erp_verify`);
  } catch (error) {
    result.error = error.message;
    throw error;
  } finally {
    if (!result.retained) {
      const cleanup = spawnSync('docker', ['rm', '-f', name], { encoding: 'utf8', timeout: 30_000 });
      result.cleanup_succeeded = cleanup.status === 0;
      if (!result.cleanup_succeeded) console.error(`Cleanup failed for owned verification container ${name}: ${cleanup.stderr ?? cleanup.error?.message ?? ''}`);
    }
    report.updated_at = new Date().toISOString();
    fs.writeFileSync(path.join(OUT, 'results.json'), JSON.stringify(report, null, 2) + '\n');
  }
}
console.log(`\nWP-10 LIVE VERIFICATION PASSED: ${IMAGES.join(', ')}.`);
