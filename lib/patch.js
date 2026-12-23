'use strict';

const fs = require('fs');
const asar = require('./asar');
const hooks = require('./hooks');
const { getBackupPath } = require('./paths');

const MAIN = 'dist/main.js';
const PRELOAD = 'dist/preload.js';

function readState(asarPath) {
  const main = asar.readFileText(asarPath, MAIN);
  const preload = asar.readFileText(asarPath, PRELOAD);
  if (!main || !preload) throw new Error('app.asar 안에서 dist/main.js 또는 dist/preload.js를 찾을 수 없습니다.');
  const { version } = JSON.parse(asar.readFileText(asarPath, 'package.json') || '{}');
  const hasMain = hooks.hasMainHook(main);
  const hasPreload = hooks.hasPreloadHook(preload);
  return {
    main,
    preload,
    version: version || 'unknown',
    installed: hasMain && hasPreload,
    touched: hasMain || hasPreload,
    backup: fs.existsSync(getBackupPath(asarPath)),
  };
}

/** Writes next to the target, checks the result and swaps, so a failure never leaves half a file. */
function replaceFile(target, write) {
  const tmp = `${target}.langpack.tmp`;
  try {
    write(tmp);
    if (!asar.isIntact(tmp)) throw new Error('새 파일을 확인하지 못했습니다. 디스크 공간을 확인해 주세요.');
    fs.renameSync(tmp, target);
  } finally {
    fs.rmSync(tmp, { force: true });
  }
}

/** @param {string} [locale] language to switch to once; undefined keeps the current one */
function install(asarPath, locale) {
  const state = readState(asarPath);
  // An untouched file is the current original: after an app update the old
  // backup belongs to another version and must be replaced.
  if (!state.touched) replaceFile(getBackupPath(asarPath), (tmp) => fs.copyFileSync(asarPath, tmp));
  replaceFile(asarPath, (tmp) =>
    asar.rewriteAsar(asarPath, tmp, {
      [MAIN]: hooks.applyMainHook(state.main),
      [PRELOAD]: hooks.applyPreloadHook(state.preload, locale),
    })
  );
}

function isUsableBackup(backup, version) {
  if (!fs.existsSync(backup) || !asar.isIntact(backup)) return false;
  try {
    const state = readState(backup);
    return !state.touched && state.version === version;
  } catch {
    return false;
  }
}

function removeBackup(backup) {
  try {
    fs.rmSync(backup, { force: true });
  } catch (err) {
    console.warn(`백업 파일을 지우지 못했습니다: ${err.message}`);
  }
}

/** @returns {'restored' | 'stripped' | 'clean'} */
function uninstall(asarPath) {
  const state = readState(asarPath);
  const backup = getBackupPath(asarPath);
  if (!state.touched) {
    // The app was updated since: restoring the backup would downgrade it.
    removeBackup(backup);
    return 'clean';
  }
  if (isUsableBackup(backup, state.version)) {
    replaceFile(asarPath, (tmp) => fs.copyFileSync(backup, tmp));
    removeBackup(backup);
    return 'restored';
  }
  replaceFile(asarPath, (tmp) =>
    asar.rewriteAsar(asarPath, tmp, {
      [MAIN]: hooks.removeMainHook(state.main),
      [PRELOAD]: hooks.removePreloadHook(state.preload),
    })
  );
  removeBackup(backup);
  return 'stripped';
}

module.exports = { readState, install, uninstall };
