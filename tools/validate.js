#!/usr/bin/env node
'use strict';
/**
 * Checks every locales/<language>.json:
 *   node tools/validate.js [official-catalog.json]
 * With the app's English catalog (http://127.0.0.1:<port>/i18n/en.json) it also
 * reports entries the app has meanwhile translated itself.
 */
const fs = require('fs');
const { loadPacks } = require('../lib/hooks');

const SLOT = /\{\w+\}|\$\w+\$/g;
// Product and model names stay exactly as they are, in every language.
const NAMES = /\b(?:Gemini(?: (?:Neon|Helium|Carbon|Hydrogen|Pro|Flash))?|Claude|GPT|Kimi|Antigravity|Nano Banana)\b/g;
const slots = (text) => (text.match(SLOT) || []).sort().join(' ');

/** @returns {string[]} problems, empty when all is well */
function validate(packs) {
  const problems = [];
  const languages = Object.keys(packs);
  const count = new Map();
  for (const language of languages) {
    const seen = Object.keys(packs[language]);
    for (const key of seen) count.set(key, (count.get(key) || 0) + 1);
    for (const [key, value] of Object.entries(packs[language])) {
      const at = `${language}: "${key.slice(0, 60)}"`;
      if (typeof value !== 'string' || !value.trim()) problems.push(`${at} is empty`);
      else if (value !== value.trim() || key !== key.trim()) problems.push(`${at} has spaces at the ends`);
      else if (slots(key) !== slots(value)) problems.push(`${at} changed its placeholders: "${value}"`);
      const renamed = (key.match(NAMES) || []).find((name) => !value.includes(name));
      if (renamed) problems.push(`${at} changed the name ${renamed}: "${value}"`);
    }
  }
  // A template or a common string that only a few languages lack was forgotten there.
  for (const [key, n] of count) {
    if (n < languages.length && (n >= languages.length * 0.9 || (n > 1 && SLOT.test(key)))) {
      const missing = languages.filter((l) => !(key in packs[l]));
      const same = missing.every((l) => SAME_AS_ENGLISH[key]?.includes(l));
      if (!same) problems.push(`"${key.slice(0, 60)}" is missing in ${missing.join(', ')}`);
    }
    SLOT.lastIndex = 0;
  }
  return problems;
}

/** Words that are spelled as in English there. */
const SAME_AS_ENGLISH = JSON.parse(fs.readFileSync(require.resolve('./same-as-english.json'), 'utf8'));

if (require.main === module) {
  const packs = loadPacks();
  const problems = validate(packs);
  problems.forEach((p) => console.error(p));
  if (process.argv[2]) {
    const official = new Set(Object.values(JSON.parse(fs.readFileSync(process.argv[2], 'utf8'))).map((e) => e.message));
    const known = Object.keys(packs.ko || {}).filter((key) => official.has(key));
    console.log(`${known.length} entries also exist in the official catalog${known.length ? `: ${known.join(' | ').slice(0, 600)}` : ''}`);
  }
  console.log(`${Object.keys(packs).length} languages, ${problems.length} problems`);
  process.exitCode = problems.length ? 1 : 0;
}

module.exports = { validate };
