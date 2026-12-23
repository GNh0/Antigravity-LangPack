/**
 * Runs in the app's sandboxed preload script. Hands page.js and the
 * translations to the page before the app's own bundle starts.
 * `__CONFIG__` and `__PAGE__` are filled in by lib/hooks.js.
 */
(function agyLangpackPreload() {
  try {
    const local = /^https?:$/.test(location.protocol) && /^(127\.0\.0\.1|localhost|\[::1\])$/.test(location.hostname);
    if (!local || window.top !== window) return;
    const { contextBridge, ipcRenderer } = require('electron');
    const config = __CONFIG__;
    config.platform = process.platform;
    contextBridge.executeInMainWorld({ func: __PAGE__, args: [config] });

    // The language picked in the installer is applied once per installation.
    if (config.install) {
      const DONE = 'agy.langpack.install';
      const items = ipcRenderer.sendSync('storage:get-items-sync');
      if (items && items[DONE] !== config.install.id) {
        ipcRenderer.invoke('storage:update-items', { [DONE]: config.install.id, 'agy.locale': config.install.locale }).catch(() => {});
      }
    }
    // Lets the tray menu follow the language without a restart.
    ipcRenderer.on('storage:changed', (_event, changes) => {
      if (changes && 'agy.locale' in changes) ipcRenderer.send('agy-langpack:locale-changed');
    });
  } catch (err) {
    console.error('[agy-langpack] preload:', err);
  }
})();
