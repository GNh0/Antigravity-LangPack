#!/usr/bin/env node
'use strict';

const assert = require('assert');
const fs = require('fs');
const os = require('os');
const path = require('path');

const asar = require('../lib/asar');
const hooks = require('../lib/hooks');
const { validateLocaleFile } = require('../tools/validate');
const { loadLocalePack, listAvailableLocales } = require('../runtime/main-bridge');

const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'agy-langpack-test-'));

function runTest(name, fn) {
  try {
    fn();
    console.log(`  [PASS] ${name}`);
  } catch (err) {
    console.error(`  [FAIL] ${name}:`, err.message);
    process.exitCode = 1;
  }
}

console.log('=== Antigravity Language Pack 자동 테스트 ===');

// 1. ASAR 생성 -> 읽기 -> 부분 교체 -> 검증
runTest('ASAR create / read / rewrite round-trip', () => {
  const srcAsar = path.join(tmpDir, 'orig.asar');
  const dstAsar = path.join(tmpDir, 'patched.asar');

  asar.createAsarFromMap(srcAsar, {
    'package.json': JSON.stringify({ name: 'antigravity', version: '2.43.0' }),
    'dist/main.js': '"use strict";\nconsole.log("main");\n',
    'dist/preload.js': '"use strict";\nconsole.log("preload");\n',
    'assets/hello.txt': 'unchanged-binary-safe-content-한글',
  });

  assert.strictEqual(asar.readFileText(srcAsar, 'assets/hello.txt'), 'unchanged-binary-safe-content-한글');

  const origMain = asar.readFileText(srcAsar, 'dist/main.js');
  const origPreload = asar.readFileText(srcAsar, 'dist/preload.js');

  asar.rewriteAsar(srcAsar, dstAsar, {
    'dist/main.js': hooks.applyMainHook(origMain),
    'dist/preload.js': hooks.applyPreloadHook(origPreload),
  });

  const patchedMain = asar.readFileText(dstAsar, 'dist/main.js');
  const patchedPreload = asar.readFileText(dstAsar, 'dist/preload.js');
  const untouched = asar.readFileText(dstAsar, 'assets/hello.txt');

  assert.strictEqual(hooks.hasMainHook(patchedMain), true);
  assert.strictEqual(hooks.hasPreloadHook(patchedPreload), true);
  assert.strictEqual(untouched, 'unchanged-binary-safe-content-한글');

  // 2회 적용해도 멱등성 유지
  const doubleMain = hooks.applyMainHook(patchedMain);
  assert.strictEqual(doubleMain, patchedMain);

  // 제거 시 원본 복원
  assert.strictEqual(hooks.removeMainHook(patchedMain).trim(), origMain.trim());
  assert.strictEqual(hooks.removePreloadHook(patchedPreload).trim(), origPreload.trim());
});

// 2. 실제 설치된 app.asar 읽기 전용 호환성 확인 (존재하는 경우)
runTest('Read-only compatibility check on local Antigravity app.asar (if installed)', () => {
  const { resolveAsarPath } = require('../lib/paths');
  const realAsar = resolveAsarPath();
  if (!realAsar) {
    console.log('    (skip: Antigravity not installed in default path)');
    return;
  }
  const pkg = JSON.parse(asar.readFileText(realAsar, 'package.json'));
  const mainJs = asar.readFileText(realAsar, 'dist/main.js');
  const preloadJs = asar.readFileText(realAsar, 'dist/preload.js');
  assert.ok(pkg.version, 'package.json version must exist');
  assert.ok(mainJs && mainJs.length > 1000, 'dist/main.js must be readable');
  assert.ok(preloadJs && preloadJs.length > 1000, 'dist/preload.js must be readable');

  // 임시 복사본에 리라이트 테스트 (실제 설치 파일은 절대 수정하지 않음)
  const testOut = path.join(tmpDir, 'real-copy-patched.asar');
  asar.rewriteAsar(realAsar, testOut, {
    'dist/main.js': hooks.applyMainHook(mainJs),
    'dist/preload.js': hooks.applyPreloadHook(preloadJs),
  });
  const checkMain = asar.readFileText(testOut, 'dist/main.js');
  const checkPreload = asar.readFileText(testOut, 'dist/preload.js');
  const checkMenu = asar.readFileText(testOut, 'dist/menu.js');
  assert.strictEqual(hooks.hasMainHook(checkMain), true);
  assert.strictEqual(hooks.hasPreloadHook(checkPreload), true);
  assert.strictEqual(checkMenu, asar.readFileText(realAsar, 'dist/menu.js'));
});

// 3. 16개 다국어 언어팩 (en + 15개 번역팩) 유효성 및 로딩 테스트
runTest('All 16 languages (en + 15 locale packs) validation and loader test', () => {
  const expectedLocales = [
    'ko', 'ja', 'zh-CN', 'zh-TW',
    'es', 'fr', 'de', 'it',
    'pt-BR', 'ru', 'vi', 'th',
    'id', 'tr', 'pl',
  ];
  const locales = listAvailableLocales();
  const codes = locales.map((l) => l.code);
  assert.ok(codes.includes('en'), 'en must be included');
  for (const code of expectedLocales) {
    assert.ok(codes.includes(code), `Missing locale in listAvailableLocales: ${code}`);
    const locPath = path.resolve(__dirname, '..', 'locales', `${code}.json`);
    assert.ok(fs.existsSync(locPath), `locales/${code}.json must exist`);
    const res = validateLocaleFile(locPath);
    assert.strictEqual(res.errors.length, 0, `${code} validation errors: ${res.errors.join('; ')}`);
    assert.strictEqual(res.warnings.length, 0, `${code} warnings: ${res.warnings.join('; ')}`);
    assert.strictEqual(res.stats.strings, 273, `${code}: expected 273 strings, got ${res.stats.strings}`);
    assert.strictEqual(res.stats.patterns, 22, `${code}: expected 22 patterns, got ${res.stats.patterns}`);

    const pack = loadLocalePack(code);
    assert.ok(pack && pack.strings['Settings'], `${code}: Settings translation must exist`);
    assert.ok(pack.strings['New Conversation'], `${code}: New Conversation translation must exist`);
  }
});

// 4. 정규식 패턴 및 사전 동작 확인
runTest('Dynamic regex pattern translation test', () => {
  const pack = loadLocalePack('ko');
  const sample = '5 files changed';
  let result = null;
  for (const p of pack.patterns) {
    const re = new RegExp(p.regex, p.flags || '');
    if (re.test(sample)) {
      result = sample.replace(re, p.replace);
      break;
    }
  }
  assert.ok(result && result.includes('5') && /[가-힣]/.test(result), `Unexpected pattern output: ${result}`);
});

// 정리
try {
  fs.rmSync(tmpDir, { recursive: true, force: true });
} catch {
  // ignore
}

if (!process.exitCode) {
  console.log('=== 모든 테스트 통과 ===');
}
