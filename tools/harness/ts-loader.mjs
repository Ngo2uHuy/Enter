// Loads TypeScript compiler from src/web/node_modules for static AST checks (no app code execution).
import { createRequire } from 'node:module';
import path from 'node:path';

const require = createRequire(import.meta.url);
const ROOT = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '../..');
const ts = require(path.join(ROOT, 'src/web/node_modules/typescript'));
export default ts;
