#!/usr/bin/env node
// WP-09 static completeness audit cho release S1 (không chạy runtime test — tuân thủ SEQ-01).
import fs from 'node:fs';
import path from 'node:path';
import { ROOT, readJson, walk } from './lib.mjs';

const problems = [];

// 1. Traceability 123/123
const trace = readJson(path.join(ROOT, 'tools', 'harness', 'out', 'traceability.json'));
if (trace.release !== 'S1' || trace.with_code !== 123 || trace.missing_code.length !== 0)
  problems.push(`Traceability S1 chưa đủ: ${trace.with_code}/${trace.target_count}, thiếu ${trace.missing_code.length}`);

// 2. Không còn TODO/FIXME/NotImplementedException trong src/
const stubRe = /\b(NotImplementedException|TODO:|FIXME:)\b/;
const srcFiles = walk(path.join(ROOT, 'src'), (p) => /\.(cs|ts|tsx|sql)$/i.test(p));
for (const f of srcFiles) {
  const txt = fs.readFileSync(f, 'utf8');
  if (stubRe.test(txt)) problems.push(`Phát hiện stub/TODO trong ${path.relative(ROOT, f)}`);
}

// 3. Mọi route S1 (120/120 sau Amendment G0-ux2) đều phải được nối màn hình thật trong router.tsx
const regText = fs.readFileSync(path.join(ROOT, 'src/web/erp/src/routes/registry.ts'), 'utf8');
const routerText = fs.readFileSync(path.join(ROOT, 'src/web/erp/src/routes/router.tsx'), 'utf8');
let wiredCount = 0;
let blockedCount = 0;
for (const m of regText.matchAll(/r\('([A-Z]+-\d+)',\s*'([^']+)'[^\n]*\)/g)) {
  const routePath = m[2];
  const isBlocked = /blockedBy:\s*'G0-ux'/.test(m[0]);
  if (isBlocked) {
    blockedCount++;
    problems.push(`Route vẫn bị blocked sau G0-ux2: ${routePath}`);
  } else {
    wiredCount++;
    if (!routerText.includes(`'${routePath}'`)) problems.push(`Route chưa nối màn hình thật trong router.tsx: ${routePath}`);
  }
}

// 4. Đủ artifact WP-08 & WP-10 preparation
const requiredArtifacts = [
  'deploy/iac/cell-s1.tf',
  'deploy/k8s/cnpg-postgres18-ha.yaml',
  'deploy/k8s/erp-workloads.yaml',
  'docs/adr/README.md',
  'docs/runbooks/S1-HA-DR-FAILOVER.md',
  'docs/runbooks/S1-SINGLE-TENANT-PITR-RESTORE.md',
  'docs/runbooks/S1-TENANT-MOVE-AND-ARCHIVE.md',
  'docs/runbooks/S1-OBSERVABILITY-AND-COST-MODEL.md',
  'tests/Erp.Configuration.Checks/GoldenFinancialFixtureChecks.cs',
  'tests/integration/verify-sql-invariants.sql',
  'tests/performance/s1-workload-k6.mjs',
  'tests/e2e/s1-uat-matrix.json',
];
for (const a of requiredArtifacts) {
  if (!fs.existsSync(path.join(ROOT, a))) problems.push(`Thiếu artifact WP-08/09: ${a}`);
}

console.log(`WP-09 S1 static audit: routes wired=${wiredCount}, G0-ux blocked=${blockedCount}, src files scanned=${srcFiles.length}, problems=${problems.length}`);
for (const p of problems) console.log(`  [FAIL] ${p}`);
process.exit(problems.length ? 1 : 0);
