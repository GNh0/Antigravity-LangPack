'use strict';

const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..');
const MAIN_START = '/* === AGY_LANGPACK_MAIN_START === */';
const MAIN_END = '/* === AGY_LANGPACK_MAIN_END === */';
const PRELOAD_START = '/* === AGY_LANGPACK_PRELOAD_START === */';
const PRELOAD_END = '/* === AGY_LANGPACK_PRELOAD_END === */';
// Replaced with the chosen language at install time ("null" when none was chosen).
const INSTALL_SLOT = '"__AGY_LANGPACK_INSTALL__"';

const read = (...parts) => fs.readFileSync(path.join(ROOT, ...parts), 'utf8').replace(/\r\n/g, '\n');

function loadPacks() {
  const packs = {};
  for (const file of fs.readdirSync(path.join(ROOT, 'locales')).sort()) {
    if (file.endsWith('.json')) packs[file.slice(0, -5)] = JSON.parse(read('locales', file));
  }
  return packs;
}

const fill = (source, slots) => source.replace(/__CONFIG__|__PAGE__/g, (slot, at) => {
  // The header comments mention the slot names; only code is filled in.
  const line = source.slice(source.lastIndexOf('\n', at) + 1, at);
  return line.startsWith(' *') || !(slot in slots) ? slot : slots[slot];
});

/** Text appended to dist/main.js, without markers. */
function mainHook() {
  return fill(read('runtime', 'main.js'), { __CONFIG__: JSON.stringify({ packs: loadPacks() }) });
}

/** Text appended to dist/preload.js, without markers. INSTALL_SLOT is still open. */
function preloadHook() {
  const page = read('runtime', 'page.js');
  const body = page.slice(page.indexOf('function agyLangpackPage'), page.lastIndexOf('\nif (typeof module'));
  const { version } = JSON.parse(read('package.json'));
  const config = JSON.stringify({ version, packs: loadPacks(), install: '__AGY_LANGPACK_INSTALL__' });
  return fill(read('runtime', 'preload.js'), { __CONFIG__: config, __PAGE__: body.trim() });
}

function installValue(locale) {
  if (locale === undefined) return 'null';
  return JSON.stringify({ id: String(Date.now()), locale: locale === 'auto' ? null : locale });
}

function stripBlock(source, startMarker, endMarker) {
  const start = source.indexOf(startMarker);
  if (start === -1) return source;
  const end = source.indexOf(endMarker, start);
  if (end === -1) return source;
  const before = source.slice(0, start).replace(/\r?\n$/, '');
  const after = source.slice(end + endMarker.length).replace(/^\r?\n/, '');
  return before + (after ? '\n' + after : '');
}

const wrap = (start, body, end) => `\n${start}\n;${body.trim()}\n${end}\n`;

const hasMainHook = (s) => s.includes(MAIN_START) && s.includes(MAIN_END);
const hasPreloadHook = (s) => s.includes(PRELOAD_START) && s.includes(PRELOAD_END);
const removeMainHook = (s) => stripBlock(s, MAIN_START, MAIN_END);
const removePreloadHook = (s) => stripBlock(s, PRELOAD_START, PRELOAD_END);
const applyMainHook = (s) => removeMainHook(s) + wrap(MAIN_START, mainHook(), MAIN_END);
const applyPreloadHook = (s, locale) =>
  removePreloadHook(s) + wrap(PRELOAD_START, preloadHook().replace(INSTALL_SLOT, () => installValue(locale)), PRELOAD_END);

module.exports = {
  MAIN_START, MAIN_END, PRELOAD_START, PRELOAD_END, INSTALL_SLOT,
  loadPacks, mainHook, preloadHook,
  hasMainHook, hasPreloadHook, applyMainHook, removeMainHook, applyPreloadHook, removePreloadHook,
};
