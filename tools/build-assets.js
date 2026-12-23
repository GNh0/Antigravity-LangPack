#!/usr/bin/env node
'use strict';
/** Writes what the installer embeds: both hooks and the language names. */
const fs = require('fs');
const path = require('path');
const hooks = require('../lib/hooks');

const out = path.resolve(process.argv[2] || path.join(__dirname, '..', 'dist', 'assets'));
fs.mkdirSync(out, { recursive: true });

const OWN_NAMES = { si: 'සිංහල', 'zh-CN': '简体中文', 'zh-TW': '繁體中文' };
const ownName = (tag) => {
  const name = OWN_NAMES[tag] || new Intl.DisplayNames([tag], { type: 'language' }).of(tag);
  return name.charAt(0).toLocaleUpperCase(tag) + name.slice(1);
};
const GREETINGS = {
  en: 'Hello', ko: '안녕하세요', ja: 'こんにちは', 'zh-CN': '你好', 'zh-TW': '您好', fr: 'Bonjour', de: 'Guten Tag', it: 'Ciao',
  es: 'Hola', 'es-419': 'Buen día', 'pt-BR': 'Olá', ru: 'Привет', vi: 'Xin chào', id: 'Halo', th: 'สวัสดี', tr: 'Merhaba',
  hi: 'नमस्ते', bn: 'হ্যালো', pl: 'Cześć', nl: 'Hallo', fil: 'Kumusta', uk: 'Привіт', ms: 'Hai', ro: 'Salut', sv: 'Hej',
  si: 'ආයුබෝවන්', cs: 'Ahoj', fi: 'Hei', uz: 'Salom', kk: 'Сәлем',
};
// Same order as the app's own language list.
const ORDER = 'ko en ja zh-CN zh-TW fr de it es es-419 pt-BR ru vi id th tr hi bn pl nl fil uk ms ro sv si cs fi uz kk'.split(' ');
const codes = ['en', ...Object.keys(hooks.loadPacks())];
const languages = Object.fromEntries([...ORDER.filter((c) => codes.includes(c)), ...codes.filter((c) => !ORDER.includes(c))].map((c) => {
  if (!GREETINGS[c]) throw new Error(`No greeting for ${c}`);
  return [c, [ownName(c), GREETINGS[c]]];
}));

fs.writeFileSync(path.join(out, 'main-hook.js'), hooks.mainHook());
fs.writeFileSync(path.join(out, 'preload-hook.js'), hooks.preloadHook());
fs.writeFileSync(path.join(out, 'languages.json'), JSON.stringify(languages, null, 2));
console.log(`${Object.keys(languages).length} languages -> ${out}`);
