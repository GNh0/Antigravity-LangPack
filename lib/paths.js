'use strict';

const fs = require('fs');
const os = require('os');
const path = require('path');

const PROJECT_ROOT = path.resolve(__dirname, '..');
const USER_DATA_DIR = path.join(os.homedir(), '.antigravity-langpack');
const POINTER_FILE = path.join(USER_DATA_DIR, 'runtime.json');
const CONFIG_FILE = path.join(USER_DATA_DIR, 'config.json');
const MISSING_FILE = path.join(USER_DATA_DIR, 'collected', 'missing.json');

/**
 * Antigravity Desktop App 설치 경로 후보 목록 (OS별)
 */
function getAppDirCandidates() {
  const platform = process.platform;
  if (platform === 'win32') {
    const localAppData = process.env.LOCALAPPDATA || path.join(os.homedir(), 'AppData', 'Local');
    const programFiles = process.env.ProgramFiles || 'C:\\Program Files';
    return [
      path.join(localAppData, 'Programs', 'Antigravity'),
      path.join(localAppData, 'Programs', 'Google Antigravity'),
      path.join(programFiles, 'Antigravity'),
      path.join(programFiles, 'Google', 'Antigravity'),
    ];
  }
  if (platform === 'darwin') {
    return [
      '/Applications/Antigravity.app/Contents',
      path.join(os.homedir(), 'Applications', 'Antigravity.app', 'Contents'),
    ];
  }
  return [
    '/opt/Antigravity',
    '/usr/lib/antigravity',
    path.join(os.homedir(), '.local', 'share', 'Antigravity'),
  ];
}

/**
 * 설치된 Antigravity의 resources/app.asar 경로를 탐지한다.
 * @param {string} [customAppDir] 사용자 지정 설치 경로 또는 app.asar 경로
 */
function resolveAsarPath(customAppDir) {
  if (customAppDir) {
    const resolved = path.resolve(customAppDir);
    if (resolved.endsWith('.asar') && fs.existsSync(resolved)) {
      return resolved;
    }
    const direct = path.join(resolved, 'resources', 'app.asar');
    if (fs.existsSync(direct)) return direct;
    const macStyle = path.join(resolved, 'Contents', 'Resources', 'app.asar');
    if (fs.existsSync(macStyle)) return macStyle;
    const alt = path.join(resolved, 'Resources', 'app.asar');
    if (fs.existsSync(alt)) return alt;
    return null;
  }

  for (const dir of getAppDirCandidates()) {
    for (const rel of [path.join('resources', 'app.asar'), path.join('Resources', 'app.asar')]) {
      const candidate = path.join(dir, rel);
      if (fs.existsSync(candidate)) {
        return candidate;
      }
    }
  }
  return null;
}

function getBackupPath(asarPath) {
  return `${asarPath}.langpack.bak`;
}

function ensureUserDataDir() {
  fs.mkdirSync(path.join(USER_DATA_DIR, 'collected'), { recursive: true });
}

function readConfig() {
  const defaults = {
    enabled: true,
    locale: 'ko',
    collectMissing: false,
    showToast: true,
    translateNativeMenu: true,
  };
  try {
    if (fs.existsSync(CONFIG_FILE)) {
      const parsed = JSON.parse(fs.readFileSync(CONFIG_FILE, 'utf8'));
      return { ...defaults, ...parsed };
    }
  } catch {
    // fallback to defaults
  }
  return defaults;
}

function writeConfig(nextConfig) {
  ensureUserDataDir();
  const merged = { ...readConfig(), ...nextConfig };
  fs.writeFileSync(CONFIG_FILE, JSON.stringify(merged, null, 2) + '\n', 'utf8');
  return merged;
}

function writeRuntimePointer() {
  ensureUserDataDir();
  const data = {
    projectRoot: PROJECT_ROOT,
    mainBridge: path.join(PROJECT_ROOT, 'runtime', 'main-bridge.js'),
    localesDir: path.join(PROJECT_ROOT, 'locales'),
    updatedAt: new Date().toISOString(),
  };
  fs.writeFileSync(POINTER_FILE, JSON.stringify(data, null, 2) + '\n', 'utf8');
  return data;
}

module.exports = {
  PROJECT_ROOT,
  USER_DATA_DIR,
  POINTER_FILE,
  CONFIG_FILE,
  MISSING_FILE,
  getAppDirCandidates,
  resolveAsarPath,
  getBackupPath,
  ensureUserDataDir,
  readConfig,
  writeConfig,
  writeRuntimePointer,
};
