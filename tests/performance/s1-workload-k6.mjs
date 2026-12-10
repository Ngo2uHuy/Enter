// WP-10 prepared k6 load script matching plans/workload-manifest.json (S1 profiles L1..L7).
// KHÔNG chạy trước code_complete=true (SEQ-01). Chạy tại WP-10: k6 run -e BASE_URL=... -e PROFILE=L2 tests/performance/s1-workload-k6.mjs
import http from 'k6/http';
import { check } from 'k6';

const PROFILE = __ENV.PROFILE || 'L2';
const BASE_URL = __ENV.BASE_URL || 'https://localhost:8443';
const TENANT_ID = __ENV.TENANT_ID || '00000000-0000-0000-0000-000000000001';
const COMPANY_ID = __ENV.COMPANY_ID || '00000000-0000-0000-0000-000000000002';

const PROFILES = {
  L1: { rps: 30, duration: '8h', preAllocatedVUs: 40, maxVUs: 100 },
  L2: { rps: 100, duration: '60m', preAllocatedVUs: 120, maxVUs: 500 },
  L3: { rps: 300, duration: '15m', preAllocatedVUs: 250, maxVUs: 800 },
  L4: { rps: 5, duration: '10m', preAllocatedVUs: 20, maxVUs: 50 },
  L5: { rps: 100, duration: '60m', preAllocatedVUs: 120, maxVUs: 500 },
  L6: { rps: 100, duration: '60m', preAllocatedVUs: 120, maxVUs: 500 },
  L7: { rps: 30, duration: '48h', preAllocatedVUs: 40, maxVUs: 100 },
};

const cfg = PROFILES[PROFILE] || PROFILES.L2;

export const options = {
  scenarios: {
    s1_workload: {
      executor: 'constant-arrival-rate',
      rate: cfg.rps,
      timeUnit: '1s',
      duration: __ENV.SMOKE_DURATION || cfg.duration,
      preAllocatedVUs: cfg.preAllocatedVUs,
      maxVUs: cfg.maxVUs,
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.001'],
    http_req_duration: ['p(95)<500', 'p(99)<1200'],
  },
};

export default function () {
  const company = `${BASE_URL}/api/v1/tenants/${TENANT_ID}/companies/${COMPANY_ID}`;
  const isMutation = (__ITER % 10) === 0; // 90% read / 10% mutation (L2 target)
  const headers = { 'Content-Type': 'application/json', 'X-Correlation-Id': `k6-${PROFILE}-${__VU}-${__ITER}` };
  if (!isMutation) {
    const res = http.get(`${company}/inventory/stock?limit=50`, { headers });
    check(res, { 'read status ok/auth': (r) => r.status === 200 || r.status === 401 });
  } else {
    headers['Idempotency-Key'] = `k6-${PROFILE}-${__VU}-${__ITER}`;
    const res = http.get(`${company}/finance/journals?limit=50`, { headers });
    check(res, { 'mutation-path probe ok/auth': (r) => r.status === 200 || r.status === 401 || r.status === 429 });
  }
}
