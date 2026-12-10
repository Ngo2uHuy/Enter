// Throwaway P0 supporting evidence only. No product/runtime or human usability claim.
import { createRequire } from 'node:module';
import { mkdtemp, mkdir, readFile, writeFile, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { createHash } from 'node:crypto';
import assert from 'node:assert/strict';

const require = createRequire(import.meta.url);
const playwrightPath = process.env.P0_PLAYWRIGHT_CORE || 'D:/Project/drag/node_modules/playwright-core';
const { chromium } = require(playwrightPath);
const output = resolve('spikes/p0-formative/evidence');
await mkdir(output, { recursive: true });
const profile = await mkdtemp(join(tmpdir(), 'enter-p0-formative-'));
const report = {
  schemaVersion: 1, startedAt: new Date().toISOString(),
  method: 'Automated agent cognitive walkthrough of isolated throwaway prototype',
  reviewer: 'Codex agent', humanParticipants: 0,
  formativeHuman: 'not_run', summative: 'not_run', gateConclusion: 'G0 pending',
  scope: 'P0 UX-01..05; tenant DEMO, company AN/BINH; synthetic data; no real posting/authentication',
  sourceHashes: {}, checks: [], screenshots: [], consoleErrors: [], blockedNetwork: [],
  environment: { node: process.version, playwright: require(join(playwrightPath, 'package.json')).version,
    browser: '', profile: 'isolated fresh temporary profile; deleted after run', baseURL: 'http://127.0.0.1:4310',
    device: 'headless desktop browser, no device or network throttling; not workload baseline' },
  limitations: ['No human observations, timing or completion metrics.', 'No screen-reader, IME, backend concurrency, MFA, real permission or posting verification.',
    'Source-informed expert walkthrough; cannot establish discoverability for new users.', 'Prototype fixtures do not represent 100-line documents or production scale.'],
};
for (const f of ['app.js', 'index.html', 'style.css', 'server.mjs']) {
  report.sourceHashes[`spikes/p0-experience/${f}`] = createHash('sha256').update(await readFile(`spikes/p0-experience/${f}`)).digest('hex');
}
let context;
try {
  context = await chromium.launchPersistentContext(profile, { headless: true, viewport: { width: 1440, height: 1000 }, locale: 'vi-VN' });
  report.environment.browser = context.browser().version();
  await context.route('**/*', route => {
    const url = new URL(route.request().url());
    if (url.origin === 'http://127.0.0.1:4310') return route.continue();
    report.blockedNetwork.push(url.origin); return route.abort();
  });
  const page = context.pages()[0];
  page.on('pageerror', error => report.consoleErrors.push(String(error)));
  const check = (id, observation, condition) => {
    report.checks.push({ id, observation, outcome: condition ? 'observed' : 'failed', recordedAt: new Date().toISOString() });
    assert.ok(condition, `${id}: ${observation}`);
  };
  const content = () => page.locator('#main').innerText();
  const notice = () => page.locator('#notice').innerText();
  const go = name => page.locator(`[data-page="${name}"]`).click();
  const shot = async name => {
    await page.screenshot({ path: join(output, `${name}.png`), fullPage: true });
    report.screenshots.push(`${name}.png`);
  };
  await page.goto(report.environment.baseURL);
  await page.keyboard.press('Tab');
  check('keyboard-skip', 'First keyboard tab reaches skip navigation link', await page.locator('a.skip').evaluate(el => el === document.activeElement));
  await page.keyboard.press('Enter');
  check('keyboard-main', 'Skip navigation moves focus to main', await page.locator('#main').evaluate(el => el === document.activeElement));
  await page.locator('#so-qty').fill('201');
  await page.getByRole('button', { name: 'Gửi duyệt', exact: true }).click();
  check('UX-01-credit', '201 × 50.000 exceeds credit fixture; submit stays draft with explicit notice', (await notice()).includes('Vượt hạn mức') && !(await content()).includes('Đã gửi duyệt'));
  await shot('01-sales-credit-hold');
  await page.locator('#so-qty').fill('100');
  page.once('dialog', dialog => dialog.dismiss());
  await page.locator('#company').selectOption('BINH');
  check('company-cancel', 'Cancel dirty company switch keeps AN and entered quantity', await page.locator('#company').inputValue() === 'AN' && await page.locator('#so-qty').inputValue() === '100');
  page.once('dialog', dialog => dialog.accept());
  await page.locator('#company').selectOption('BINH');
  check('company-confirm', 'Confirmed switch shows empty BINH context without AN document fixture', (await content()).includes('Không có chứng từ') && !(await content()).includes('SO-2026-001'));
  await shot('02-company-binh-empty');
  await page.locator('#company').selectOption('AN');
  await page.getByRole('button', { name: 'Lưu nháp', exact: true }).focus();
  await page.keyboard.press('Enter');
  check('UX-01-save', 'Keyboard Enter saves 100-Ram draft; 5.000.000 VND visible', (await notice()).includes('Nháp đã lưu') && (await content()).includes('5.000.000'));
  await page.getByRole('button', { name: 'Gửi duyệt', exact: true }).focus();
  await page.keyboard.press('Enter');
  check('UX-01-submit', 'Keyboard Enter submits; fields lock and notice distinguishes no posting', (await notice()).includes('Chưa giao hàng hoặc ghi sổ') && await page.locator('#so-qty').isDisabled());
  await shot('03-ux01-sales-completed');
  await go('receipt');
  check('keyboard-navigation-focus', 'Task navigation sets focus to main', await page.locator('#main').evaluate(el => el === document.activeElement));
  await page.locator('[name="quantity"]').fill('61');
  await page.locator('#receipt-form button').click();
  check('UX-02-overreceipt', 'Browser validation blocks 61 while remaining60; receipt stays draft', !await page.locator('[name="quantity"]').evaluate(el => el.validity.valid) && !(await content()).includes('Đã ghi nhận'));
  await shot('04-receipt-over-tolerance');
  await page.locator('[name="quantity"]').fill('20');
  await page.locator('#receipt-form button').click();
  check('UX-02-receive', 'Receive20 -> remaining40; GRNI800.000 notice, no AP invoice, retry button disabled', (await notice()).includes('800.000') && (await content()).includes('Không tạo hóa đơn AP') && await page.locator('#receipt-form button').isDisabled());
  await shot('05-ux02-receipt-completed');
  await go('matching');
  check('UX-03-initial-hold', 'Invoice70 versus receipts60 exposes variance10 and payment disabled', (await content()).includes('Hold · chặn post') && (await content()).includes('10 Ram') && await page.getByRole('button', { name: 'Thanh toán (ngoài prototype)' }).isDisabled());
  await shot('06-invoice-hold');
  await page.locator('[name="quantity"]').fill('60');
  await page.locator('#match-form button').click();
  check('UX-03-evidence-required', 'Missing reason blocks matching mutation', !await page.locator('[name="reason"]').evaluate(el => el.validity.valid) && (await content()).includes('Hold · chặn post'));
  await page.locator('[name="reason"]').fill('NCC fixture xác nhận invoice đúng 60 Ram đã nhận; đối chiếu GRN-2026-007/008.');
  await page.locator('#match-form button').click();
  check('UX-03-match', 'Corrected60 clears fixture hold with new version and invalidated prior approval notice', (await notice()).includes('Invoice v2') && (await notice()).includes('hủy approval cũ') && (await content()).includes('Đã match · chờ AP-01'));
  await shot('07-ux03-matching-completed');
  await go('approval');
  await page.locator('#conflict').click();
  await page.locator('[name="reason"]').fill('Đã review fixture, thử stale snapshot.');
  await page.locator('#approval-form button').click();
  check('UX-04-stale', 'Simulated maker version change rejects stale approval with409 and recovery instruction', (await notice()).includes('409:') && (await content()).includes('Chờ duyệt'));
  await shot('08-approval-conflict');
  await page.locator('#reload').click();
  await page.locator('[name="reason"]').fill('Review snapshot2, company AN, NCC001, 2.400.000 VND.');
  await page.locator('#approval-form button').focus();
  await page.keyboard.press('Enter');
  check('UX-04-approve', 'Fresh snapshot2 approval records reason; no posting/payment, no duplicate button', (await content()).includes('Đã duyệt · chưa post') && (await content()).includes('Review snapshot2') && await page.locator('#approval-form button').isDisabled());
  await shot('09-ux04-approval-completed');
  await go('trial');
  await page.locator('#journal').focus();
  await page.keyboard.press('Enter');
  await page.locator('#source').focus();
  await page.keyboard.press('Enter');
  check('UX-05-drill', 'Keyboard drill TB → J-2026-007 → GRN-2026-007/PO-2026-014; AN and cutoff retained, balanced1.600.000 snapshot', (await content()).includes('J-2026-007') && (await content()).includes('GRN-2026-007 · posted · AN-K01') && (await content()).includes('cutoff 07/12/2026') && (await content()).includes('Cân'));
  await shot('10-ux05-trial-drill-completed');
  for (const width of [1024, 390]) {
    await page.setViewportSize({ width, height: 1000 });
    await shot(`11-trial-responsive-${width}`);
    report.checks.push({ id: `viewport-${width}`, observation: 'Recorded viewport layout; screenshot needs visual review', documentWidth: await page.evaluate(() => document.documentElement.scrollWidth), viewportWidth: width, outcome: 'observed', recordedAt: new Date().toISOString() });
  }
  check('page-errors', 'No uncaught page JavaScript errors during walkthrough', report.consoleErrors.length === 0);
  report.runOutcome = 'supporting_walkthrough_completed';
} catch (error) {
  report.runOutcome = 'failed'; report.error = String(error); process.exitCode = 1;
} finally {
  report.endedAt = new Date().toISOString();
  if (context) await context.close();
  // Only the fresh profile allocated above is removed, after verifying its boundary.
  assert.ok(profile.startsWith(join(tmpdir(), 'enter-p0-formative-')));
  await rm(profile, { recursive: true, force: true });
  await writeFile(join(output, 'results.json'), JSON.stringify(report, null, 2) + '\n');
  console.log(JSON.stringify({ outcome: report.runOutcome, checks: report.checks.length, failed: report.checks.filter(x => x.outcome === 'failed'), screenshots: report.screenshots.length, error: report.error }));
}
