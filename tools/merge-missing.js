#!/usr/bin/env node
'use strict';

/**
 * 미번역 수집기(collected/missing.json) 워크플로우 도구
 *
 * 사용법:
 * 1) 번역 초안 내보내기 (AI/헬리움에게 넘길 JSON 생성):
 *    node tools/merge-missing.js export [출력경로]
 *
 * 2) 번역 완료된 JSON을 locales/ko.json의 collected 카테고리에 병합:
 *    node tools/merge-missing.js apply <번역완료.json> [--locale ko] [--category collected]
 */

const fs = require('fs');
const path = require('path');
const { MISSING_FILE } = require('../lib/paths');

const LOCALES_DIR = path.resolve(__dirname, '..', 'locales');

function loadFlatKeys(localeData) {
  const keys = new Set();
  for (const [k, v] of Object.entries(localeData.strings || {})) {
    if (typeof v === 'string') keys.add(k);
    else if (v && typeof v === 'object') {
      for (const subK of Object.keys(v)) keys.add(subK);
    }
  }
  return keys;
}

function cmdExport(outPath, locale = 'ko') {
  if (!fs.existsSync(MISSING_FILE)) {
    console.log('[안내] 수집된 missing.json이 없습니다:', MISSING_FILE);
    return;
  }
  const missing = JSON.parse(fs.readFileSync(MISSING_FILE, 'utf8'));
  const localePath = path.join(LOCALES_DIR, `${locale}.json`);
  const localeData = fs.existsSync(localePath)
    ? JSON.parse(fs.readFileSync(localePath, 'utf8'))
    : { strings: {} };
  const existing = loadFlatKeys(localeData);

  const todo = {};
  const entries = Object.entries(missing.items || {}).sort((a, b) => (b[1].seen || 0) - (a[1].seen || 0));
  for (const [text] of entries) {
    if (!existing.has(text)) {
      todo[text] = '';
    }
  }

  const target = outPath
    ? path.resolve(outPath)
    : path.resolve(__dirname, '..', 'collected-todo.json');
  fs.writeFileSync(target, JSON.stringify(todo, null, 2) + '\n', 'utf8');
  console.log(`[완료] 미번역 ${Object.keys(todo).length}개 추출 -> ${target}`);
  console.log('이 파일의 빈 값("")을 AI(예: Helium)로 번역한 뒤 apply 명령으로 병합하세요.');
}

function cmdApply(translatedPath, locale = 'ko', category = 'collected') {
  if (!translatedPath || !fs.existsSync(translatedPath)) {
    console.error('[오류] 번역 JSON 파일을 찾을 수 없습니다:', translatedPath);
    process.exit(1);
  }
  const localePath = path.join(LOCALES_DIR, `${locale}.json`);
  if (!fs.existsSync(localePath)) {
    console.error('[오류] 대상 언어팩 파일이 없습니다:', localePath);
    process.exit(1);
  }

  const incoming = JSON.parse(fs.readFileSync(translatedPath, 'utf8'));
  const localeData = JSON.parse(fs.readFileSync(localePath, 'utf8'));
  const existing = loadFlatKeys(localeData);

  if (!localeData.strings) localeData.strings = {};
  if (!localeData.strings[category] || typeof localeData.strings[category] !== 'object') {
    localeData.strings[category] = {};
  }

  let added = 0;
  let skipped = 0;
  for (const [en, ko] of Object.entries(incoming)) {
    if (typeof ko !== 'string' || !ko.trim()) {
      skipped++;
      continue;
    }
    if (existing.has(en)) {
      skipped++;
      continue;
    }
    localeData.strings[category][en] = ko.trim();
    existing.add(en);
    added++;
  }

  fs.writeFileSync(localePath, JSON.stringify(localeData, null, 2) + '\n', 'utf8');
  console.log(`[병합 완료] ${added}개 추가, ${skipped}개 건너뜀 -> ${localePath}`);
}

if (require.main === module) {
  const args = process.argv.slice(2);
  const sub = args[0];
  if (sub === 'export') {
    cmdExport(args[1], 'ko');
  } else if (sub === 'apply') {
    cmdApply(args[1], 'ko', 'collected');
  } else {
    console.log('사용법:');
    console.log('  node tools/merge-missing.js export [출력.json]');
    console.log('  node tools/merge-missing.js apply <번역완료.json>');
  }
}

module.exports = { cmdExport, cmdApply };
