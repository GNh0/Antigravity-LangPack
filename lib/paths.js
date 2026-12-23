'use strict';

const fs = require('fs');
const os = require('os');
const path = require('path');

/** Data folder of v0.1.x. Newer versions keep everything inside the app. */
const LEGACY_DIR = path.join(os.homedir(), '.antigravity-langpack');
const LEGACY_ITEMS = ['app', 'collected', 'config.json', 'runtime.json'];

function appDirCandidates() {
  const home = os.homedir();
  if (process.platform === 'win32') {
    const local = process.env.LOCALAPPDATA || path.join(home, 'AppData', 'Local');
    const programs = process.env.ProgramFiles || 'C:\\Program Files';
    return [
      path.join(local, 'Programs', 'Antigravity'),
      path.join(local, 'Programs', 'Google Antigravity'),
      path.join(programs, 'Antigravity'),
      path.join(programs, 'Google', 'Antigravity'),
    ];
  }
  if (process.platform === 'darwin') {
    return ['/Applications/Antigravity.app', path.join(home, 'Applications', 'Antigravity.app')];
  }
  return ['/opt/Antigravity', '/usr/lib/antigravity', path.join(home, '.local', 'share', 'Antigravity')];
}

/** Finds resources/app.asar in the given folder, or in the usual places. */
function resolveAsarPath(custom) {
  for (const dir of custom ? [path.resolve(custom)] : appDirCandidates()) {
    if (dir.endsWith('.asar') && fs.existsSync(dir)) return dir;
    for (const parts of [['resources'], ['Contents', 'Resources'], ['Resources']]) {
      const file = path.join(dir, ...parts, 'app.asar');
      if (fs.existsSync(file)) return file;
    }
  }
  return null;
}

const getBackupPath = (asarPath) => `${asarPath}.langpack.bak`;

/** The language chosen in v0.1.x, so an upgrade keeps it. */
function readLegacyLocale() {
  try {
    const { enabled, locale } = JSON.parse(fs.readFileSync(path.join(LEGACY_DIR, 'config.json'), 'utf8'));
    return enabled !== false && typeof locale === 'string' ? locale : undefined;
  } catch {
    return undefined;
  }
}

/** Removes what v0.1.x left in the home folder; anything else stays. */
function removeLegacyData() {
  if (!fs.existsSync(LEGACY_DIR)) return;
  for (const name of LEGACY_ITEMS) fs.rmSync(path.join(LEGACY_DIR, name), { recursive: true, force: true });
  if (fs.readdirSync(LEGACY_DIR).length === 0) fs.rmdirSync(LEGACY_DIR);
}

module.exports = { resolveAsarPath, getBackupPath, readLegacyLocale, removeLegacyData };
