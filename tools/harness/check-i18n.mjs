#!/usr/bin/env node
// REQ-BIZ-09 / EXPERIENCE §6.2 static i18n coverage, placeholder parity & locale allowlist guard.
import fs from 'node:fs';
import path from 'node:path';
import ts from './ts-loader.mjs';

const ROOT = path.resolve(path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1')), '../..');
const problems = [];

const EXPECTED_LOCALES = ['vi', 'ja', 'zh-TW', 'ko', 'en'];
const localesJsonPath = path.join(ROOT, 'src/web/packages/configuration-contracts/src/locales.json');
const localesJson = JSON.parse(fs.readFileSync(localesJsonPath, 'utf8'));
const actualLocales = Object.keys(localesJson);

if (JSON.stringify(actualLocales) !== JSON.stringify(EXPECTED_LOCALES)) {
  problems.push(`locales.json allowlist mismatch: expected ${JSON.stringify(EXPECTED_LOCALES)}, got ${JSON.stringify(actualLocales)}`);
}
if ('zh-CN' in localesJson || JSON.stringify(localesJson).includes('zh-CN')) {
  problems.push('locales.json must not include zh-CN (zh-TW Traditional Chinese Taiwan only)');
}

// Check backend embeds the same shared locales.json
const coreCsproj = fs.readFileSync(path.join(ROOT, 'src/backend/Erp.Core/Erp.Core.csproj'), 'utf8');
if (!coreCsproj.includes('locales.json') || !coreCsproj.includes('Erp.UiLocales.json')) {
  problems.push('Erp.Core.csproj does not embed shared locales.json as Erp.UiLocales.json');
}

// Parse TS object literals via TypeScript compiler AST (no runtime execution of app code)
function extractStringMap(filePath, exportName) {
  const sourceText = fs.readFileSync(filePath, 'utf8');
  const sf = ts.createSourceFile(filePath, sourceText, ts.ScriptTarget.Latest, true);
  const map = new Map();

  function visitObj(node, prefix) {
    for (const prop of node.properties) {
      if (!ts.isPropertyAssignment(prop)) continue;
      const rawName = ts.isIdentifier(prop.name) || ts.isStringLiteral(prop.name) ? prop.name.text : prop.name.getText(sf);
      const key = prefix ? `${prefix}.${rawName}` : rawName;
      let init = prop.initializer;
      while (ts.isAsExpression(init) || ts.isSatisfiesExpression(init) || ts.isParenthesizedExpression(init)) {
        init = init.expression;
      }
      if (ts.isObjectLiteralExpression(init)) {
        visitObj(init, key);
      } else if (ts.isStringLiteral(init) || ts.isNoSubstitutionTemplateLiteral(init)) {
        map.set(key, init.text);
      } else {
        problems.push(`Non-literal value at ${path.relative(ROOT, filePath)}:${key}`);
      }
    }
  }

  for (const stmt of sf.statements) {
    if (!ts.isVariableStatement(stmt)) continue;
    for (const decl of stmt.declarationList.declarations) {
      if (ts.isIdentifier(decl.name) && decl.name.text === exportName && decl.initializer) {
        let init = decl.initializer;
        while (ts.isAsExpression(init) || ts.isSatisfiesExpression(init) || ts.isParenthesizedExpression(init)) {
          init = init.expression;
        }
        if (ts.isObjectLiteralExpression(init)) visitObj(init, '');
      }
    }
  }
  return map;
}

function placeholders(str) {
  return [...str.matchAll(/\{\{\s*([a-zA-Z0-9_]+)\s*\}\}/g)].map((m) => m[1]).sort().join(',');
}

const localeFiles = [
  ['vi', 'src/web/erp/src/i18n/locales/vi.ts', 'vi'],
  ['ja', 'src/web/erp/src/i18n/locales/ja.ts', 'ja'],
  ['zh-TW', 'src/web/erp/src/i18n/locales/zh-TW.ts', 'zhTW'],
  ['ko', 'src/web/erp/src/i18n/locales/ko.ts', 'ko'],
  ['en', 'src/web/erp/src/i18n/locales/en.ts', 'en'],
];

const maps = new Map();
for (const [code, rel, exportName] of localeFiles) {
  const full = path.join(ROOT, rel);
  if (!fs.existsSync(full)) {
    problems.push(`Missing locale resource file: ${rel}`);
    continue;
  }
  maps.set(code, extractStringMap(full, exportName));
}

const viMap = maps.get('vi');
if (!viMap || viMap.size === 0) {
  problems.push('Failed to extract vi locale keys');
} else {
  for (const [code, map] of maps.entries()) {
    for (const [key, viVal] of viMap.entries()) {
      if (!map.has(key)) {
        problems.push(`[${code}] missing key: ${key}`);
        continue;
      }
      const val = map.get(key);
      if (!val || !val.trim()) problems.push(`[${code}] empty value at key: ${key}`);
      if (placeholders(val) !== placeholders(viVal)) {
        problems.push(`[${code}] placeholder mismatch at ${key}: expected {${placeholders(viVal)}}, got {${placeholders(val)}}`);
      }
    }
    for (const key of map.keys()) {
      if (!viMap.has(key)) problems.push(`[${code}] extra key not in vi: ${key}`);
    }
  }
  // Guard against corrupted UTF-8 '?' inside Vietnamese words (e.g. "M? ??n")
  for (const [key, val] of viMap.entries()) {
    if (/[a-zA-ZÀ-ỹ]\?[a-zA-ZÀ-ỹ]|\?\?/.test(val)) {
      problems.push(`[vi] suspected mojibake at ${key}: ${val}`);
    }
  }
}

// Verify every route in registry.ts has ja, zh-TW, ko titles in routeTitles.ts
const regText = fs.readFileSync(path.join(ROOT, 'src/web/erp/src/routes/registry.ts'), 'utf8');
const routePaths = [...regText.matchAll(/r\('[A-Z]+-\d+',\s*'([^']+)'[^\n]*\)/g)].map((m) => m[1]);
const extraTitlesMap = extractStringMap(path.join(ROOT, 'src/web/erp/src/routes/routeTitles.ts'), 'routeExtraTitles');

for (const routePath of routePaths) {
  for (const code of ['ja', 'zh-TW', 'ko']) {
    const val = extraTitlesMap.get(`${routePath}.${code}`);
    if (!val || !val.trim()) problems.push(`Missing route title [${code}] for ${routePath}`);
  }
}

// Guard against hardcoded Vietnamese UI strings in TSX components (outside i18n/ and comments).
const VN_DIACRITIC_RE = /[àáạảãâầấậẩẫăằắặẳẵèéẹẻẽêềếệểễìíịỉĩòóọỏõôồốộổỗơờớợởỡùúụủũưừứựửữỳýỵỷỹđÀÁẠẢÃÂẦẤẬẨẪĂẰẮẶẲẴÈÉẸẺẼÊỀẾỆỂỄÌÍỊỈĨÒÓỌỎÕÔỒỐỘỔỖƠỜỚỢỞỠÙÚỤỦŨƯỪỨỰỬỮỲÝỴỶỸĐ]/;

function walkTsxFiles(dir, out = []) {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      if (entry.name === 'i18n' || entry.name === 'node_modules' || entry.name === 'dist') continue;
      walkTsxFiles(full, out);
    } else if (entry.isFile() && entry.name.endsWith('.tsx')) {
      out.push(full);
    }
  }
  return out;
}

const tsxFiles = walkTsxFiles(path.join(ROOT, 'src/web/erp/src'));
let hardcodedVnCount = 0;
for (const file of tsxFiles) {
  const src = fs.readFileSync(file, 'utf8');
  if (!VN_DIACRITIC_RE.test(src)) continue;
  const sf = ts.createSourceFile(file, src, ts.ScriptTarget.Latest, true, ts.ScriptKind.TSX);
  const rel = path.relative(ROOT, file).replace(/\\/g, '/');
  function visit(node) {
    if (ts.isJsxText(node)) {
      const txt = node.getText(sf).trim();
      if (txt && VN_DIACRITIC_RE.test(txt)) {
        const line = sf.getLineAndCharacterOfPosition(node.getStart(sf)).line + 1;
        hardcodedVnCount++;
        problems.push(`Hardcoded Vietnamese JSX text at ${rel}:${line}: "${txt.slice(0, 60)}"`);
      }
    } else if (ts.isStringLiteral(node) || ts.isNoSubstitutionTemplateLiteral(node) || ts.isTemplateHead(node) || ts.isTemplateMiddle(node) || ts.isTemplateTail(node)) {
      const txt = node.text;
      if (txt && VN_DIACRITIC_RE.test(txt)) {
        const line = sf.getLineAndCharacterOfPosition(node.getStart(sf)).line + 1;
        hardcodedVnCount++;
        problems.push(`Hardcoded Vietnamese string literal at ${rel}:${line}: "${txt.slice(0, 60)}"`);
      }
    }
    ts.forEachChild(node, visit);
  }
  visit(sf);
}

console.log(`i18n static check: locales=${EXPECTED_LOCALES.length}, keys=${viMap?.size ?? 0}, routes=${routePaths.length}, hardcoded_vn=${hardcodedVnCount}, problems=${problems.length}`);
for (const p of problems.slice(0, 80)) console.log(`  [FAIL] ${p}`);
if (problems.length > 80) console.log(`  ... and ${problems.length - 80} more`);
process.exit(problems.length ? 1 : 0);
