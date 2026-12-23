'use strict';

const fs = require('fs');
const path = require('path');

const MAIN_START = '/* === AGY_LANGPACK_MAIN_START === */';
const MAIN_END = '/* === AGY_LANGPACK_MAIN_END === */';
const PRELOAD_START = '/* === AGY_LANGPACK_PRELOAD_START === */';
const PRELOAD_END = '/* === AGY_LANGPACK_PRELOAD_END === */';

function buildMainHook() {
  return [
    '',
    MAIN_START,
    ';(function __agyLangpackMainBootstrap() {',
    '  try {',
    '    const _fs = require("fs");',
    '    const _os = require("os");',
    '    const _path = require("path");',
    '    const _ptr = _path.join(_os.homedir(), ".antigravity-langpack", "runtime.json");',
    '    if (!_fs.existsSync(_ptr)) return;',
    '    const _meta = JSON.parse(_fs.readFileSync(_ptr, "utf8"));',
    '    if (_meta && _meta.mainBridge && _fs.existsSync(_meta.mainBridge)) {',
    '      require(_meta.mainBridge).init(require("electron"));',
    '    }',
    '  } catch (err) {',
    '    try { console.error("[agy-langpack] main bootstrap failed:", err); } catch {}',
    '  }',
    '})();',
    MAIN_END,
    '',
  ].join('\n');
}

function buildPreloadHook() {
  const domEnginePath = path.resolve(__dirname, '..', 'runtime', 'dom-engine.js');
  const engineSource = fs.readFileSync(domEnginePath, 'utf8');
  return [
    '',
    PRELOAD_START,
    ';(function __agyLangpackPreloadBootstrap() {',
    '  try {',
    '    const { ipcRenderer } = require("electron");',
    engineSource,
    '    if (typeof __agyLangpackStartDomEngine === "function") {',
    '      __agyLangpackStartDomEngine(ipcRenderer);',
    '    }',
    '  } catch (err) {',
    '    try { console.error("[agy-langpack] preload bootstrap failed:", err); } catch {}',
    '  }',
    '})();',
    PRELOAD_END,
    '',
  ].join('\n');
}

function stripBlock(source, startMarker, endMarker) {
  const startIdx = source.indexOf(startMarker);
  if (startIdx === -1) return source;
  const endIdx = source.indexOf(endMarker, startIdx);
  if (endIdx === -1) return source;
  const before = source.slice(0, startIdx).replace(/\r?\n$/, '');
  const after = source.slice(endIdx + endMarker.length).replace(/^\r?\n/, '');
  return before + (after ? '\n' + after : '');
}

function hasMainHook(source) {
  return source.includes(MAIN_START) && source.includes(MAIN_END);
}

function hasPreloadHook(source) {
  return source.includes(PRELOAD_START) && source.includes(PRELOAD_END);
}

function applyMainHook(source) {
  const clean = stripBlock(source, MAIN_START, MAIN_END);
  return clean + buildMainHook();
}

function removeMainHook(source) {
  return stripBlock(source, MAIN_START, MAIN_END);
}

function applyPreloadHook(source) {
  const clean = stripBlock(source, PRELOAD_START, PRELOAD_END);
  return clean + buildPreloadHook();
}

function removePreloadHook(source) {
  return stripBlock(source, PRELOAD_START, PRELOAD_END);
}

module.exports = {
  MAIN_START,
  MAIN_END,
  PRELOAD_START,
  PRELOAD_END,
  hasMainHook,
  hasPreloadHook,
  applyMainHook,
  removeMainHook,
  applyPreloadHook,
  removePreloadHook,
};
