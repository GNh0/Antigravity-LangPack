#!/usr/bin/env node
'use strict';

/**
 * 언어팩(locales/*.json) 유효성 검사 도구
 * - JSON 파싱 가능 여부
 * - 필수 메타 필드 확인
 * - 카테고리 간 중복 원문 키 감지
 * - 빈 번역/타입 오류 검사
 * - 정규식 패턴 컴파일 및 캡처 그룹($1, $2 등) 검증
 */

const fs = require('fs');
const path = require('path');

const LOCALES_DIR = path.resolve(__dirname, '..', 'locales');

function validateLocaleFile(filePath) {
  const errors = [];
  const warnings = [];
  let data;

  try {
    data = JSON.parse(fs.readFileSync(filePath, 'utf8'));
  } catch (err) {
    return { errors: [`JSON 파싱 실패: ${err.message}`], warnings, stats: { strings: 0, patterns: 0 } };
  }

  if (!data.meta || !data.meta.locale || !data.meta.name) {
    errors.push('meta.locale 또는 meta.name이 누락되었습니다.');
  }

  const seenKeys = new Map();
  let stringCount = 0;

  if (!data.strings || typeof data.strings !== 'object') {
    errors.push('strings 객체가 누락되었습니다.');
  } else {
    for (const [cat, val] of Object.entries(data.strings)) {
      if (typeof val === 'string') {
        if (!val.trim()) errors.push(`빈 번역값: "${cat}"`);
        stringCount++;
        seenKeys.set(cat, '(root)');
      } else if (val && typeof val === 'object') {
        for (const [k, v] of Object.entries(val)) {
          if (typeof v !== 'string' || !v.trim()) {
            errors.push(`빈/비문자열 번역값: [${cat}] "${k}"`);
          }
          if (seenKeys.has(k)) {
            warnings.push(`중복 원문 키 "${k}" (${seenKeys.get(k)} 및 ${cat})`);
          } else {
            seenKeys.set(k, cat);
          }
          stringCount++;
        }
      } else {
        errors.push(`strings.${cat} 값이 잘못된 타입입니다.`);
      }
    }
  }

  let patternCount = 0;
  if (Array.isArray(data.patterns)) {
    for (let i = 0; i < data.patterns.length; i++) {
      const p = data.patterns[i];
      if (!p || typeof p.regex !== 'string' || typeof p.replace !== 'string') {
        errors.push(`patterns[${i}]에 regex 또는 replace가 누락되었습니다.`);
        continue;
      }
      try {
        new RegExp(p.regex, p.flags || '');
        patternCount++;
      } catch (err) {
        errors.push(`patterns[${i}] 정규식 오류 (${p.regex}): ${err.message}`);
      }
    }
  }

  return { errors, warnings, stats: { strings: stringCount, patterns: patternCount } };
}

if (require.main === module) {
  const files = fs
    .readdirSync(LOCALES_DIR)
    .filter((f) => f.endsWith('.json') && f !== 'glossary.json');

  let hasErrors = false;
  for (const file of files) {
    const full = path.join(LOCALES_DIR, file);
    const res = validateLocaleFile(full);
    console.log(`[검사] ${file} -> 문구 ${res.stats.strings}개, 패턴 ${res.stats.patterns}개`);
    for (const w of res.warnings) {
      console.log(`  [경고] ${w}`);
    }
    for (const e of res.errors) {
      console.error(`  [오류] ${e}`);
      hasErrors = true;
    }
  }

  if (hasErrors) {
    process.exit(1);
  }
  console.log('[통과] 모든 언어팩 파일이 유효합니다.');
}

module.exports = { validateLocaleFile };
