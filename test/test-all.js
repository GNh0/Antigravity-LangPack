#!/usr/bin/env node
'use strict';
const assert = require('assert');
const fs = require('fs');
const os = require('os');
const path = require('path');
const vm = require('vm');
const { EventEmitter } = require('events');

const asar = require('../lib/asar');
const hooks = require('../lib/hooks');
const patch = require('../lib/patch');
const { getBackupPath } = require('../lib/paths');
const { validate } = require('../tools/validate');

const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'agy-langpack-test-'));
let failed = 0;
function test(name, run) {
  try {
    run();
    console.log(`PASS ${name}`);
  } catch (err) {
    failed++;
    console.error(`FAIL ${name}\n     ${err.message}`);
  }
}

let serial = 0;
function makeApp(version = '2.43.0') {
  const file = path.join(dir, `app-${++serial}.asar`);
  asar.createAsarFromMap(file, {
    'package.json': JSON.stringify({ name: 'antigravity', version }),
    'dist/main.js': '"use strict";\nmain();\n',
    'dist/preload.js': '"use strict";\npreload();\n',
    'assets/other.txt': 'unchanged 한글',
  });
  return file;
}

/** Runs the main-process hook against a stand-in for Electron. */
function runMain(preference, systemLanguages = ['en-US']) {
  const userData = fs.mkdtempSync(path.join(dir, 'user-'));
  const save = (value) => fs.writeFileSync(path.join(userData, 'app_storage.json'), JSON.stringify(value ? { 'agy.locale': value } : {}));
  save(preference);
  class MenuItem {
    constructor(options) { Object.assign(this, options); }
  }
  class Menu {
    constructor(items = []) { this.items = items; }
    append(item) { this.items.push(item); }
  }
  class Tray {
    setContextMenu(menu) { this.menu = menu; }
    isDestroyed() { return false; }
  }
  const asked = [];
  const record = (...args) => asked.push(args.at(-1));
  const electron = {
    app: { getPath: () => userData, getPreferredSystemLanguages: () => systemLanguages },
    dialog: { showMessageBox: record, showMessageBoxSync: record, showOpenDialog: record, showOpenDialogSync: record, showSaveDialog: record, showErrorBox: (title) => asked.push(title) },
    ipcMain: new EventEmitter(), Menu, MenuItem, Tray,
  };
  const errors = [];
  vm.runInNewContext(hooks.mainHook(), {
    require: (name) => (name === 'electron' ? electron : require(name)),
    console: { error: (...args) => errors.push(args.join(' ')) },
  });
  assert.deepStrictEqual(errors, []);
  return { ...electron, asked, save };
}

test('packs are complete and keep their placeholders', () => assert.deepStrictEqual(validate(hooks.loadPacks()), []));

test('install, reinstall and restore give back the same file', () => {
  const file = makeApp();
  const original = fs.readFileSync(file);
  patch.install(file, 'ko');
  assert.ok(patch.readState(file).installed);
  assert.strictEqual(asar.readFileText(file, 'assets/other.txt'), 'unchanged 한글');
  assert.match(asar.readFileText(file, 'dist/preload.js'), /"install":\{"id":"\d+","locale":"ko"\}/);
  patch.install(file, 'auto');
  assert.strictEqual(asar.readFileText(file, 'dist/main.js').split('AGY_LANGPACK_MAIN_START').length, 2);
  assert.match(asar.readFileText(file, 'dist/preload.js'), /"locale":null/);
  assert.strictEqual(patch.uninstall(file), 'restored');
  assert.ok(fs.readFileSync(file).equals(original));
  assert.ok(!fs.existsSync(getBackupPath(file)));
});

test('an updated app is never downgraded to the old backup', () => {
  const file = makeApp('2.43.0');
  patch.install(file);
  fs.copyFileSync(makeApp('2.44.0'), file);
  assert.strictEqual(patch.uninstall(file), 'clean');
  assert.strictEqual(patch.readState(file).version, '2.44.0');
  patch.install(file);
  assert.strictEqual(patch.readState(getBackupPath(file)).version, '2.44.0');
});

test('without a usable backup the hooks are cut out', () => {
  const file = makeApp();
  patch.install(file);
  fs.rmSync(getBackupPath(file));
  assert.strictEqual(patch.uninstall(file), 'stripped');
  assert.strictEqual(patch.readState(file).main, '"use strict";\nmain();\n');
});

test('a damaged backup is not used', () => {
  for (const damage of [(b) => fs.truncateSync(b, fs.statSync(b).size - 5), (b) => fs.writeFileSync(b, 'not an asar')]) {
    const file = makeApp();
    patch.install(file);
    damage(getBackupPath(file));
    assert.strictEqual(patch.uninstall(file), 'stripped');
    assert.strictEqual(patch.readState(file).main, '"use strict";\nmain();\n');
    assert.strictEqual(asar.readFileText(file, 'assets/other.txt'), 'unchanged 한글');
  }
});

test('both hooks are valid scripts', () => {
  new vm.Script(hooks.mainHook());
  new vm.Script(hooks.preloadHook());
});

test('tray menu follows the language and still works', () => {
  const ko = hooks.loadPacks().ko;
  const app = runMain('ko');
  let clicked = 0;
  const menu = new app.Menu([
    { label: '3 agents running', type: 'normal', enabled: false, visible: true },
    { type: 'separator', enabled: true, visible: true },
    { label: 'Quit', type: 'normal', enabled: true, visible: true, click: () => clicked++ },
  ]);
  const tray = new app.Tray();
  tray.setContextMenu(menu);
  assert.deepStrictEqual(tray.menu.items.map((i) => i.label), [ko['{n} agents running'].replace('{n}', '3'), undefined, ko.Quit]);
  tray.menu.items[2].click();
  assert.strictEqual(clicked, 1);
  assert.strictEqual(menu.items[2].label, 'Quit');
  app.save('en');
  app.ipcMain.emit('agy-langpack:locale-changed');
  assert.strictEqual(tray.menu.items[2].label, 'Quit');
});

test('native dialogs are translated, their other options are not', () => {
  const ja = hooks.loadPacks().ja;
  const app = runMain(null, ['ja-JP']);
  app.dialog.showMessageBox({}, { type: 'question', buttons: ['Cancel', 'Quit'], message: 'Are you sure you want to quit?', defaultId: 1 });
  assert.deepStrictEqual({ ...app.asked[0], buttons: [...app.asked[0].buttons] },
    { type: 'question', buttons: [ja.Cancel, ja.Quit], message: ja['Are you sure you want to quit?'], defaultId: 1 });
});

test('system languages map to the closest pack', () => {
  const packs = hooks.loadPacks();
  const quit = (...tags) => {
    const app = runMain(null, tags);
    app.dialog.showMessageBox({ message: 'Quit' });
    return app.asked[0].message;
  };
  assert.strictEqual(quit('zh-Hant-HK'), packs['zh-TW'].Quit);
  assert.strictEqual(quit('zh-CN'), packs['zh-CN'].Quit);
  assert.strictEqual(quit('es-MX'), packs['es-419'].Quit);
  assert.strictEqual(quit('en-GB', 'ko-KR'), 'Quit');
  assert.strictEqual(quit('xx', 'de-AT'), packs.de.Quit);
});

fs.rmSync(dir, { recursive: true, force: true });
console.log(failed ? `${failed} failed` : 'all passed');
process.exitCode = failed ? 1 : 0;
