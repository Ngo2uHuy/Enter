// OpenAPI generation chạy entry point của API. Build thường phải giữ static theo SEQ-01.
import path from 'node:path';
import { ROOT, readJson } from './lib.mjs';

try {
  const state = readJson(path.join(ROOT, 'release-state.json'));
  if (state.code_complete !== true || state.runtime_tests_allowed !== true) {
    throw new Error('Release chưa code complete và chưa mở verification runtime.');
  }
} catch (error) {
  console.error(`[H1-01] Chặn OpenAPI generation theo SEQ-01: ${error.message}`);
  process.exitCode = 2;
}
