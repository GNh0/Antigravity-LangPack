'use strict';

/**
 * Antigravity Language Pack - Main Process Bridge
 *
 * - 외부 언어팩(locales/*.json) 및 사용자 설정(~/.antigravity-langpack/config.json) 로드
 * - IPC를 통해 샌드박스된 preload DOM 엔진에 언어 목록/번역 데이터 제공
 * - fs.watch로 언어팩/설정 변경 시 앱 재시작 없이 실시간 핫리로드
 * - 미번역 수집기(Collector)가 보낸 문구를 collected/missing.json에 누적 기록
 * - Electron 네이티브 상단 메뉴에 Language 서브메뉴 추가
 */

const fs = require('fs');
const path = require('path');
const {
  USER_DATA_DIR,
  CONFIG_FILE,
  MISSING_FILE,
  ensureUserDataDir,
  readConfig,
  writeConfig,
} = require('../lib/paths');

const LOCALES_DIR = path.resolve(__dirname, '..', 'locales');

let initialized = false;
let electronRef = null;
let cachedPack = null;
let cachedLocale = null;
let watchDebounce = null;
let menuRetryTimer = null;

function listAvailableLocales() {
  const result = [{ code: 'en', name: 'English (Original)' }];
  try {
    const files = fs
      .readdirSync(LOCALES_DIR)
      .filter((f) => f.endsWith('.json') && f !== 'glossary.json')
      .sort();
    for (const file of files) {
      const code = file.replace(/\.json$/, '');
      if (code === 'en') continue;
      let displayName = code;
      try {
        const parsed = JSON.parse(fs.readFileSync(path.join(LOCALES_DIR, file), 'utf8'));
        if (parsed && parsed.meta && parsed.meta.name) {
          displayName = parsed.meta.name;
        }
      } catch {
        // fallback to code
      }
      result.push({ code, name: displayName });
    }
  } catch {
    // ignore
  }
  return result;
}

function loadLocalePack(locale) {
  if (!locale || locale === 'en') return null;
  const filePath = path.join(LOCALES_DIR, `${locale}.json`);
  try {
    if (!fs.existsSync(filePath)) return null;
    const raw = JSON.parse(fs.readFileSync(filePath, 'utf8'));
    const flatStrings = {};
    if (raw.strings && typeof raw.strings === 'object') {
      for (const [k, v] of Object.entries(raw.strings)) {
        if (typeof v === 'string') {
          flatStrings[k] = v;
        } else if (v && typeof v === 'object') {
          for (const [subK, subV] of Object.entries(v)) {
            if (typeof subV === 'string') {
              flatStrings[subK] = subV;
            }
          }
        }
      }
    }
    return {
      meta: raw.meta || { locale, name: locale },
      ui: raw.ui || {},
      strings: flatStrings,
      patterns: Array.isArray(raw.patterns) ? raw.patterns : [],
      nativeMenu: raw.nativeMenu && typeof raw.nativeMenu === 'object' ? raw.nativeMenu : {},
      excludeSelectors: Array.isArray(raw.excludeSelectors) ? raw.excludeSelectors : [],
    };
  } catch (err) {
    console.error('[agy-langpack] Failed to load locale:', filePath, err);
    return null;
  }
}

function getCurrentState(forceReload = false) {
  const config = readConfig();
  const activeLocale = config.enabled ? config.locale : 'en';
  if (forceReload || cachedLocale !== activeLocale || (activeLocale !== 'en' && !cachedPack)) {
    cachedPack = loadLocalePack(activeLocale);
    cachedLocale = activeLocale;
  }
  return {
    config,
    pack: cachedPack,
    availableLocales: listAvailableLocales(),
  };
}

function broadcastState(forceReload = false) {
  if (!electronRef) return;
  const state = getCurrentState(forceReload);
  try {
    const allContents = electronRef.webContents.getAllWebContents();
    for (const wc of allContents) {
      if (!wc.isDestroyed()) {
        wc.send('agy-langpack:state-changed', state);
      }
    }
  } catch (err) {
    console.error('[agy-langpack] broadcast error:', err);
  }
  applyNativeMenuEnhancements(state);
}

function readMissingStore() {
  try {
    if (fs.existsSync(MISSING_FILE)) {
      return JSON.parse(fs.readFileSync(MISSING_FILE, 'utf8'));
    }
  } catch {
    // ignore corrupt file
  }
  return {
    updatedAt: null,
    count: 0,
    items: {},
  };
}

function appendMissingItems(items) {
  if (!Array.isArray(items) || items.length === 0) return { added: 0, total: 0 };
  ensureUserDataDir();
  const store = readMissingStore();
  const state = getCurrentState(false);
  const existingStrings = (state.pack && state.pack.strings) || {};

  let added = 0;
  const now = new Date().toISOString();

  for (const entry of items) {
    const text = typeof entry === 'string' ? entry.trim() : String(entry?.text || '').trim();
    if (!text || text.length < 2 || text.length > 160) continue;
    if (Object.prototype.hasOwnProperty.call(existingStrings, text)) continue;

    if (!store.items[text]) {
      store.items[text] = {
        tag: entry?.tag || '',
        attr: entry?.attr || 'text',
        seen: 1,
        firstSeen: now,
        lastSeen: now,
      };
      added++;
    } else {
      store.items[text].seen = (store.items[text].seen || 1) + 1;
      store.items[text].lastSeen = now;
    }
  }

  store.count = Object.keys(store.items).length;
  store.updatedAt = now;

  if (added > 0) {
    fs.writeFileSync(MISSING_FILE, JSON.stringify(store, null, 2) + '\n', 'utf8');
  }
  return { added, total: store.count };
}

function buildLanguageSubmenu(state) {
  const activeCode = state.config.enabled ? state.config.locale : 'en';
  const localeItems = (state.availableLocales || []).map((loc) => ({
    label: loc.name,
    type: 'radio',
    checked: activeCode === loc.code,
    click: () => {
      if (loc.code === 'en') {
        writeConfig({ enabled: false, locale: 'en' });
      } else {
        writeConfig({ enabled: true, locale: loc.code });
      }
      broadcastState(true);
    },
  }));

  return [
    ...localeItems,
    { type: 'separator' },
    {
      label: 'Collect Untranslated UI Strings (Collector)',
      type: 'checkbox',
      checked: Boolean(state.config.collectMissing),
      click: (menuItem) => {
        writeConfig({ collectMissing: menuItem.checked });
        broadcastState(false);
      },
    },
    {
      label: 'Reload Language Pack',
      click: () => broadcastState(true),
    },
    {
      label: 'Open Locales Folder',
      click: () => electronRef.shell?.openPath(LOCALES_DIR),
    },
  ];
}

function applyNativeMenuEnhancements(state) {
  if (!electronRef || !electronRef.Menu || !electronRef.MenuItem) return;
  try {
    const appMenu = electronRef.Menu.getApplicationMenu();
    if (!appMenu || !Array.isArray(appMenu.items) || appMenu.items.length === 0) return;

    const alreadyAdded = appMenu.items.some((item) => item.id === 'agy-langpack-menu');
    if (!alreadyAdded) {
      const langMenuItem = new electronRef.MenuItem({
        id: 'agy-langpack-menu',
        label: 'Language',
        submenu: buildLanguageSubmenu(state),
      });
      appMenu.append(langMenuItem);
      electronRef.Menu.setApplicationMenu(appMenu);
    }
  } catch (err) {
    console.error('[agy-langpack] native menu hook failed:', err);
  }
}

function startWatchers() {
  const triggerReload = () => {
    if (watchDebounce) clearTimeout(watchDebounce);
    watchDebounce = setTimeout(() => {
      broadcastState(true);
    }, 250);
  };

  try {
    if (fs.existsSync(LOCALES_DIR)) {
      fs.watch(LOCALES_DIR, { persistent: false }, triggerReload);
    }
  } catch {
    // ignore
  }

  try {
    ensureUserDataDir();
    fs.watch(USER_DATA_DIR, { persistent: false }, (_ev, filename) => {
      if (filename === 'config.json') {
        triggerReload();
      }
    });
  } catch {
    // ignore
  }
}

function init(electron) {
  if (initialized) return;
  initialized = true;
  electronRef = electron;

  ensureUserDataDir();
  if (!fs.existsSync(CONFIG_FILE)) {
    writeConfig(readConfig());
  }

  const { ipcMain, app } = electron;

  ipcMain.handle('agy-langpack:get-state', () => {
    return getCurrentState(false);
  });

  ipcMain.handle('agy-langpack:set-config', (_event, patch) => {
    if (patch && typeof patch === 'object') {
      writeConfig(patch);
      broadcastState(true);
    }
    return getCurrentState(false);
  });

  ipcMain.handle('agy-langpack:report-missing', (_event, items) => {
    return appendMissingItems(items);
  });

  startWatchers();

  app.whenReady().then(() => {
    let attempts = 0;
    menuRetryTimer = setInterval(() => {
      attempts++;
      const state = getCurrentState(false);
      applyNativeMenuEnhancements(state);
      const appMenu = electron.Menu.getApplicationMenu();
      const added = appMenu && appMenu.items.some((i) => i.id === 'agy-langpack-menu');
      if (added || attempts >= 15) {
        clearInterval(menuRetryTimer);
        menuRetryTimer = null;
      }
    }, 1000);
  });
}

module.exports = {
  init,
  listAvailableLocales,
  loadLocalePack,
  getCurrentState,
  appendMissingItems,
};
