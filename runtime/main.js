/**
 * Runs in the app's main process. Translates what the page cannot reach: the
 * tray menu, the quit confirmation and other native dialogs.
 * Labels of the application menu are left alone because the app looks its own
 * items up by label. `__CONFIG__` is filled in by lib/hooks.js.
 */
(function agyLangpackMain() {
  try {
    const { app, dialog, ipcMain, Menu, MenuItem, Tray } = require('electron');
    const fs = require('fs');
    const path = require('path');
    const { packs } = __CONFIG__;

    const match = (tag) => {
      const wanted = String(tag || '').toLowerCase();
      const names = Object.keys(packs);
      const exact = names.find((n) => n.toLowerCase() === wanted);
      if (exact) return exact;
      const [language, ...rest] = wanted.split('-');
      if (language === 'en') return 'en';
      if (language === 'zh') return rest.some((r) => /^(hant|tw|hk|mo)$/.test(r)) ? 'zh-TW' : 'zh-CN';
      if (language === 'es' && rest.length && rest[0] !== 'es') return 'es-419';
      if (language === 'pt') return 'pt-BR';
      return names.find((n) => n.toLowerCase() === language) || null;
    };
    const readPreference = () => {
      try {
        return JSON.parse(fs.readFileSync(path.join(app.getPath('userData'), 'app_storage.json'), 'utf8'))['agy.locale'];
      } catch {
        return null;
      }
    };
    const currentPack = () => {
      const preference = readPreference();
      const tags = preference ? [preference] : app.getPreferredSystemLanguages();
      for (const tag of tags) {
        const name = match(tag);
        if (name) return packs[name] || null;
      }
      return null;
    };

    const TEMPLATES = [
      [/^(\d+) agents? running$/, '{n} agents running', '{n}'],
      [/^Open (?!workspace)(.+)$/, 'Open {app}', '{app}'],
    ];
    const translate = (text, pack = currentPack()) => {
      if (!pack || typeof text !== 'string') return text;
      if (Object.prototype.hasOwnProperty.call(pack, text)) return pack[text];
      for (const [re, key, slot] of TEMPLATES) {
        const m = re.exec(text);
        if (m && pack[key]) return pack[key].replace(slot, () => m[1]);
      }
      return text;
    };

    // The app keeps the English menu it built; the tray shows a translated copy.
    const translatedMenu = (menu) => {
      const pack = currentPack();
      if (!menu || !pack) return menu;
      const copy = new Menu();
      for (const item of menu.items) {
        const { id, type, enabled, visible, checked, icon, sublabel, toolTip, accelerator, submenu } = item;
        const options = { type, enabled, visible, label: translate(item.label, pack) };
        for (const [k, v] of Object.entries({ id, icon, sublabel, toolTip, accelerator })) if (v) options[k] = v;
        if (type === 'checkbox' || type === 'radio') options.checked = checked;
        if (submenu) options.submenu = submenu;
        else if (type !== 'separator') options.click = (...args) => item.click(...args);
        copy.append(new MenuItem(options));
      }
      return copy;
    };
    const shown = new Map(); // tray -> the app's own menu
    const setContextMenu = Tray.prototype.setContextMenu;
    Tray.prototype.setContextMenu = function (menu) {
      if (menu) shown.set(this, menu);
      else shown.delete(this);
      let output = menu;
      try {
        output = translatedMenu(menu);
      } catch (err) {
        console.error('[agy-langpack] tray:', err);
      }
      return setContextMenu.call(this, output);
    };
    ipcMain.on('agy-langpack:locale-changed', () => {
      for (const [tray, menu] of shown) {
        if (tray.isDestroyed()) shown.delete(tray);
        else tray.setContextMenu(menu);
      }
    });

    const translateOptions = (options) => {
      const pack = currentPack();
      if (!pack || !options || typeof options !== 'object') return options;
      const output = { ...options };
      for (const key of ['title', 'message', 'detail', 'buttonLabel']) {
        if (key in output) output[key] = translate(output[key], pack);
      }
      if (Array.isArray(output.buttons)) output.buttons = output.buttons.map((b) => translate(b, pack));
      return output;
    };
    for (const name of ['showMessageBox', 'showMessageBoxSync', 'showOpenDialog', 'showOpenDialogSync', 'showSaveDialog']) {
      const original = dialog[name];
      dialog[name] = function (...args) {
        const at = args.length - 1;
        if (at >= 0) args[at] = translateOptions(args[at]);
        return original.apply(dialog, args);
      };
    }
    const showErrorBox = dialog.showErrorBox;
    dialog.showErrorBox = (title, content) => showErrorBox.call(dialog, translate(title), content);
  } catch (err) {
    console.error('[agy-langpack] main:', err);
  }
})();
