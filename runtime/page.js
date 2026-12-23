/**
 * Runs in the page's own JavaScript world, before the app's bundle.
 *
 * Antigravity already ships complete translations for its interface, but keeps
 * them behind the `enable-i18n` experiment. This script
 *   1. turns that experiment on through the hook the app itself provides,
 *   2. fills the few messages the shipped catalogs leave in English,
 *   3. translates interface text that never goes through the catalogs,
 *   4. adds a Language row to Settings > General > Application.
 *
 * The function is serialized into the preload script, so it must not refer to
 * anything outside its own body.
 */
function agyLangpackPage(cfg) {
  'use strict';
  if (window.__agyLangpack) return;
  const state = { version: cfg.version, locale: 'en', preference: null };
  window.__agyLangpack = state;

  const packs = cfg.packs || {};
  const has = (o, k) => Object.prototype.hasOwnProperty.call(o, k);
  const findPack = (tag) => {
    const t = String(tag || '').toLowerCase();
    return Object.keys(packs).find((k) => k.toLowerCase() === t) || null;
  };
  const guard = (name, fn) => {
    try {
      return fn();
    } catch (err) {
      console.warn(`[agy-langpack] ${name}:`, err);
      return undefined;
    }
  };

  // ---------------------------------------------------------------- 1. switch
  const FLAG = 'enable-i18n';
  const enableFlag = (reply) => {
    const list = reply?.experimentConfig?.experiments;
    if (!Array.isArray(list)) return reply;
    const found = list.find((e) => e?.keyString === FLAG);
    if (found) found.disabled = false;
    else if (list.length) list.push({ ...list[0], keyString: FLAG, disabled: false });
    return reply;
  };
  const previousDecorator = globalThis.__JETSKI_LS_CLIENT_DECORATOR__;
  globalThis.__JETSKI_LS_CLIENT_DECORATOR__ = (original) => {
    const client = typeof previousDecorator === 'function' ? previousDecorator(original) : original;
    return new Proxy(client, {
      get(target, prop) {
        const value = Reflect.get(target, prop, target);
        if (typeof value !== 'function') return value;
        if (prop !== 'getMendelFlags') return value.bind(target);
        return async (...args) => {
          const reply = await value.apply(target, args);
          return guard('flag', () => enableFlag(reply)) || reply;
        };
      },
    });
  };

  // -------------------------------------------------------------- 2. catalogs
  // Outside macOS there is no menu bar to keep the app in, so the shipped
  // wording is wrong there and is replaced even though it is translated.
  const REPLACE_ALWAYS = new Set(
    cfg.platform === 'darwin'
      ? []
      : [
          'Keep in menu bar',
          'Keep the app accessible from the menu bar and running in the background when all windows are closed.',
        ]
  );
  // House style of the shipped Korean catalog that reads unnaturally.
  const REWRITE = { ko: [['보관처리', '보관'], ['실행취소', '실행 취소'], ['대화목록', '대화 목록']] };

  const catalogs = {};
  let englishIds = null;
  const indexEnglish = (en) => {
    englishIds = new Map();
    for (const id of Object.keys(en)) {
      const text = en[id]?.message;
      if (typeof text !== 'string') continue;
      if (!englishIds.has(text)) englishIds.set(text, []);
      englishIds.get(text).push(id);
    }
  };

  const mergeCatalog = (locale, catalog, en) => {
    const pack = packs[locale];
    for (const text of Object.keys(pack)) {
      for (const id of englishIds.get(text) || []) {
        const entry = catalog[id];
        if (!entry || entry.message === en[id].message || REPLACE_ALWAYS.has(text)) {
          catalog[id] = { ...en[id], ...entry, message: pack[text] };
        }
      }
    }
    for (const [from, to] of REWRITE[locale] || []) {
      for (const id of Object.keys(catalog)) {
        const entry = catalog[id];
        if (entry.message?.includes(from)) entry.message = entry.message.split(from).join(to);
      }
    }
    return catalog;
  };

  /** Picks the particle for "을(를)"-style text once the real word is known. */
  const PARTICLES = {
    '을(를)': ['을', '를'],
    '이(가)': ['이', '가'],
    '은(는)': ['은', '는'],
    '와(과)': ['과', '와'],
    '(으)로': ['으로', '로'],
  };
  const PARTICLE_RE = /([가-힣0-9])(["'”’)\]]*)(을\(를\)|이\(가\)|은\(는\)|와\(과\)|\(으\)로)/g;
  // Final sound of each digit as read in Korean: 0 none, 8 is ㄹ, 1 anything else.
  const DIGIT_FINAL = [1, 8, 0, 1, 0, 0, 1, 8, 8, 0];
  const fixParticles = (text) =>
    text.replace(PARTICLE_RE, (_, last, quotes, particle) => {
      const final = /[0-9]/.test(last) ? DIGIT_FINAL[last] : (last.charCodeAt(0) - 0xac00) % 28;
      const open = final === 0 || (particle === '(으)로' && final === 8);
      return last + quotes + PARTICLES[particle][open ? 1 : 0];
    });
  const wrapGetMessage = () => {
    const i18n = window.chrome?.i18n;
    if (!i18n || typeof i18n.getMessage !== 'function' || i18n.getMessage.agyLangpack) return;
    const original = i18n.getMessage;
    const wrapped = (...args) => {
      const text = original(...args);
      return state.locale === 'ko' && typeof text === 'string' && text.includes('(') ? fixParticles(text) : text;
    };
    wrapped.agyLangpack = true;
    i18n.getMessage = wrapped;
  };

  const nativeFetch = window.fetch;
  const CATALOG_RE = /\/i18n\/([^/]+)\.json$/;
  window.fetch = function fetch(input, init) {
    const reply = nativeFetch.apply(this, arguments);
    let url;
    let match;
    try {
      url = new URL(typeof input === 'string' ? input : input?.url || String(input), location.href);
      match = CATALOG_RE.exec(url.pathname);
    } catch {
      return reply;
    }
    if (!match) return reply;
    const locale = findPack(decodeURIComponent(match[1]));
    if (!locale) return reply;
    return reply.then(async (response) => {
      if (!response.ok) return response;
      const untouched = response.clone();
      try {
        const enUrl = url.href.replace(/\/i18n\/[^/]+\.json/, '/i18n/en.json');
        const [catalog, en] = await Promise.all([
          response.json(),
          nativeFetch.call(window, enUrl, { credentials: 'same-origin' }).then((r) => r.json()),
        ]);
        indexEnglish(en);
        catalogs[locale] = mergeCatalog(locale, catalog, en);
        wrapGetMessage();
        return new Response(JSON.stringify(catalog), {
          status: 200,
          headers: { 'content-type': 'application/json' },
        });
      } catch (err) {
        console.warn('[agy-langpack] catalog left as shipped:', err);
        return untouched;
      }
    });
  };

  /** Interface text in the current language, looked up by its English source. */
  const t = (text) => {
    const pack = packs[state.locale];
    if (!pack) return text;
    for (const id of englishIds?.get(text) || []) {
      const message = catalogs[state.locale]?.[id]?.message;
      if (message) return message;
    }
    return has(pack, text) ? pack[text] : text;
  };

  // ------------------------------------------------- 3. text outside catalogs
  // Never touched: what people and agents write, code, terminals and editors.
  const CONTENT = [
    'head',
    '[data-markdown-root]:not([data-testid="nux-card"] *)',
    '[data-testid^="user-message"]',
    '[data-testid="agent-response"]',
    '[contenteditable="true"]',
    'pre',
    'code',
    'textarea',
    '.monaco-editor',
    '.cm-editor',
    '.xterm',
    // Rows and headers that show a name somebody chose.
    '[data-testid^="conversation-row-"]',
    '[data-testid="conversation-navigator-card"]',
    '[data-testid="project-selector-item"]',
    '[data-testid="project-selector-trigger"]',
    '[data-testid="ssh-host-project-item"]',
    '[data-testid^="sidecar-row-"]',
    '[data-testid="sidecar-project-link"]',
    '[data-testid^="sidebar-agent-row-"]',
    '[data-testid="sidebar-agent-hover-card"]',
    '[data-testid^="new-team-agent-row-"]',
    '[data-testid^="new-tab-result-"]',
    '[data-testid="running-subagent-title"]',
    '[data-testid$="-tab-header-title"]',
    '[data-testid="tab-file-tree-sidebar"]',
    '[data-testid="csv-file-viewer"]',
  ].join(',');
  // Short or prompt-like texts that could also be somebody's title.
  const MARKET = '[data-testid="customizations-marketplace"],[data-testid="marketplace-category-chip"]';
  const CUSTOMIZATIONS = '[data-testid*="customization"]';
  const SUGGESTION = '[data-testid^="suggested-action-row"]';
  const ROLE = '[data-testid^="persona-option"]';
  const TERMS = '[data-testid="post-onboarding-terms-body"],[data-testid="cloud-resource-disclosure-terms"]';
  const UPDATE = '[data-testid$="-update-button"]';
  const ONLY_IN = {
    Skills: CUSTOMIZATIONS,
    'Mcp Tools': CUSTOMIZATIONS,
    'Mcp Servers': CUSTOMIZATIONS,
    Rules: CUSTOMIZATIONS,
    Hooks: CUSTOMIZATIONS,
    Plugins: CUSTOMIZATIONS,
    Agents: CUSTOMIZATIONS,
    Subagents: CUSTOMIZATIONS,
    Science: `${MARKET},${ROLE}`,
    Business: MARKET,
    'Developer Tools': MARKET,
    'Install {x}': CUSTOMIZATIONS,
    'Build me a web app': SUGGESTION,
    'Add a Gemini feature to my app': SUGGESTION,
    'Bring over my setup from other Agentic Developer Tools': SUGGESTION,
    'Brief me on my meetings every morning': SUGGESTION,
    'Catch up on my recent meeting notes': SUGGESTION,
    'Turn a doc into a slide deck': SUGGESTION,
    'Summarize a spreadsheet': SUGGESTION,
    'Check a BigQuery table for anomalies': SUGGESTION,
    'Build a dashboard from my sheet': SUGGESTION,
    'Analyze user trends and retention cohorts': SUGGESTION,
    'Query research databases for recent papers on a topic': SUGGESTION,
    'Explore the proteins behind our 24-hour body clock.': SUGGESTION,
    'Predict the functional impact of a genomic variant': SUGGESTION,
    'Explore the synthesis of aspirin.': SUGGESTION,
    'Build a page from my Figma design': SUGGESTION,
    'Turn a screenshot into a web page': SUGGESTION,
    'Write a design brief from my research': SUGGESTION,
    'Software Engineering': ROLE,
    'Knowledge Work': ROLE,
    'Data & Analytics': ROLE,
    Design: ROLE,
    and: TERMS,
    Continue: '[data-testid="post-onboarding-terms-continue"]',
    here: '[data-testid="feature-banner"]',
    Update: UPDATE,
    'Updating...': UPDATE,
    'Update {x}': UPDATE,
    'Updating {x}': UPDATE,
  };
  const TEMPLATES = [
    [/^Install (.+)$/, 'Install {x}'],
    [/^More actions for (.+)$/, 'More actions for {x}'],
    [/^Update (.+)$/, 'Update {x}'],
    [/^Updating (.+)$/, 'Updating {x}'],
  ];
  // Shelf names the app puts, in English, inside its own translated labels
  // ("See more in Build with Google").
  const SHELVES = [
    'Build with Google',
    'Productivity & Project Management',
    'Cloud Hosting & Deployment',
    'Developer Tools',
    'More Plugins',
    'Science',
    'Business',
  ];
  const ATTRIBUTES = ['aria-label', 'title', 'placeholder'];
  const written = new WeakMap(); // node -> { slot: { source, output } }

  const translate = (source, element, isAttribute) => {
    const pack = packs[state.locale];
    if (!pack) return null;
    const text = source.trim();
    if (!text) return null;
    if (has(pack, text)) {
      if (has(ONLY_IN, text) && !element.closest(ONLY_IN[text])) return null;
      if (element.closest(CONTENT)) return null;
      return source.replace(text, () => pack[text]);
    }
    if (isAttribute) {
      for (const [re, key] of TEMPLATES) {
        const m = re.exec(text);
        if (m && has(ONLY_IN, key) && !element.closest(ONLY_IN[key])) return null;
        if (m && has(pack, key) && !element.closest(CONTENT)) return pack[key].replace('{x}', () => m[1]);
      }
      if (element.matches('button') && element.closest(MARKET) && !element.closest('[data-testid="customization-card"]')) {
        const shelf = SHELVES.find((name) => text.includes(name));
        if (shelf && has(pack, shelf)) return source.replace(shelf, () => pack[shelf]);
      }
    }
    return null;
  };
  const apply = (node, slot, element, value, write) => {
    const slots = written.get(node);
    const known = slots?.[slot];
    const source = known && known.output === value ? known.source : value;
    const output = translate(source, element, slot !== 'text') ?? source;
    if (output !== source) {
      if (slots) slots[slot] = { source, output };
      else written.set(node, { [slot]: { source, output } });
    } else if (known) {
      delete slots[slot];
    }
    if (output !== value) write(output);
  };
  const visitText = (node) => {
    const parent = node.parentElement;
    if (parent && node.nodeValue) apply(node, 'text', parent, node.nodeValue, (v) => (node.nodeValue = v));
  };
  const visitAttribute = (el, name) => {
    const value = el.getAttribute(name);
    if (value) apply(el, name, el, value, (v) => el.setAttribute(name, v));
  };
  const visitTree = (root) => {
    if (root.nodeType === Node.TEXT_NODE) return visitText(root);
    if (root.nodeType !== Node.ELEMENT_NODE) return undefined;
    const walker = document.createTreeWalker(root, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT);
    for (let node = root; node; node = walker.nextNode()) {
      if (node.nodeType === Node.TEXT_NODE) visitText(node);
      else for (const name of ATTRIBUTES) if (node.hasAttribute(name)) visitAttribute(node, name);
    }
    return undefined;
  };

  // --------------------------------------------------------- 4. Language row
  // Rows carry their setting key as id. The first one present decides where the
  // row goes, so it follows the card when the app reorders or moves settings.
  const ROW_ID = 'agy-langpack-language';
  const ANCHORS = [
    'autoCheckForUpdates',
    'runInBackground',
    'keepComputerAwake',
    'app-version',
    'sendMessageShortcut',
    'queuedMessageDeliveryStrategy',
    'account-telemetry',
  ];
  const KNOWN_LOCALES = ['en', ...Object.keys(packs)];
  const OWN_NAMES = { si: 'සිංහල', 'zh-CN': '简体中文', 'zh-TW': '繁體中文' };
  const LABEL = 'Language';
  const DESCRIPTION = 'Display language for the application interface';
  const AUTO = 'System default';

  const ownName = (tag) => {
    if (OWN_NAMES[tag]) return OWN_NAMES[tag];
    const name = guard('name', () => new Intl.DisplayNames([tag], { type: 'language' }).of(tag)) || tag;
    return name.charAt(0).toLocaleUpperCase(tag) + name.slice(1);
  };
  /** The app's own i18n state: which languages it offers and whether it is on. */
  const readAppI18n = (el) => {
    const key = Object.keys(el).find((k) => k.startsWith('__reactFiber$'));
    for (let fiber = key && el[key]; fiber; fiber = fiber.return) {
      const value = fiber.memoizedProps?.value;
      if (value && Array.isArray(value.supportedLocales)) return value;
    }
    return null;
  };
  const optionsFor = (anchor) => {
    const offered = readAppI18n(anchor)?.supportedLocales || KNOWN_LOCALES;
    return ['auto', ...offered.filter((l) => !/^en-XA$/i.test(l))];
  };
  const optionLabel = (value) => (value === 'auto' ? t(AUTO) : ownName(value));

  const CHEVRON = 'M480-357.85L253.85-584L296-626.15l184,184l184-184L706.15-584L480-357.85Z';
  const CHECK =
    'M382-339.38L727.54-684.92q8.92-8.92 20.88-9.12t21.27,9.12T779-663.54t-9.31,21.38l-362.38,363Q396.46-268.31 382-268.31t-25.31-10.85l-167-167q-8.92-8.92-8.81-21.19t9.42-21.58t21.38-9.31t21.38,9.31L382-339.38Z';
  const icon = (path, size, className) => {
    const ns = 'http://www.w3.org/2000/svg';
    const svg = document.createElementNS(ns, 'svg');
    for (const [k, v] of Object.entries({
      width: size, height: size, viewBox: '0 -960 960 960', fill: 'currentColor', 'aria-hidden': 'true', class: className,
    })) svg.setAttribute(k, v);
    svg.appendChild(document.createElementNS(ns, 'path')).setAttribute('d', path);
    return svg;
  };
  const make = (tag, className, text) => {
    const el = document.createElement(tag);
    if (className) el.className = className;
    if (text !== undefined) el.textContent = text;
    return el;
  };

  let row = null; // { root, label, description, button, value, anchor }
  let popup = null;

  /** Builds the row with the class names of a real neighbouring row. */
  const buildRow = (anchor) => {
    const model = anchor.firstElementChild;
    const text = model?.firstElementChild;
    const head = text?.children[0];
    const usable = model?.children.length === 2 && text.children.length === 2 && head.firstElementChild;
    const classOf = (el, fallback) => (usable && el ? el.className : fallback);

    const root = make('div', usable ? anchor.className : 'w-full');
    root.id = ROW_ID;
    const line = root.appendChild(
      make('div', classOf(model, 'py-2 px-3 w-full bg-transparent flex justify-between gap-4 items-center'))
    );
    const left = line.appendChild(make('div', classOf(text, 'min-w-0 flex-1 flex flex-col gap-0.5')));
    const label = left
      .appendChild(make('div', classOf(head, 'flex min-w-0 items-center gap-1.5')))
      .appendChild(make('span', classOf(head?.firstElementChild, 'min-w-0')));
    label.id = `${ROW_ID}-label`;
    const description = left.appendChild(
      make('span', classOf(text?.children[1], 'text-sm text-muted-foreground whitespace-pre-wrap'))
    );
    description.id = `${ROW_ID}-description`;

    const button = line.appendChild(make('div', 'shrink-0')).appendChild(
      make(
        'button',
        'agy-select-trigger appearance-none px-2 py-1 bg-secondary text-secondary-foreground hover:text-foreground rounded-md border-none cursor-pointer flex items-center gap-1 justify-between min-w-[120px] normal-case'
      )
    );
    button.type = 'button';
    const value = button.appendChild(make('span', 'truncate'));
    value.id = `${ROW_ID}-value`;
    button.appendChild(icon(CHEVRON, 16, 'w-3 h-3 shrink-0 opacity-70 ml-auto'));
    button.setAttribute('role', 'combobox');
    button.setAttribute('aria-haspopup', 'listbox');
    button.setAttribute('aria-expanded', 'false');
    button.setAttribute('aria-labelledby', `${label.id} ${value.id}`);
    button.setAttribute('aria-describedby', description.id);
    button.addEventListener('click', () => (popup ? closePopup(true) : openPopup()));
    button.addEventListener('keydown', (e) => {
      if (!popup && (e.key === 'ArrowDown' || e.key === 'ArrowUp')) {
        e.preventDefault();
        openPopup();
      }
    });
    return { root, label, description, button, value, anchor };
  };

  const setText = (el, text) => {
    if (el.textContent !== text) el.textContent = text;
  };
  const refreshRow = () => {
    if (!row) return;
    setText(row.label, t(LABEL));
    setText(row.description, t(DESCRIPTION));
    setText(row.value, optionLabel(state.preference || 'auto'));
  };
  const removeRow = () => {
    closePopup(false);
    row?.root.remove();
    row = null;
  };
  const placeRow = () => {
    if (!window.nativeStorage?.updateItems) return;
    let anchor = null;
    for (const id of ANCHORS) if ((anchor = document.getElementById(id))) break;
    if (!anchor?.parentElement) {
      if (row) removeRow();
      return;
    }
    if (row && row.anchor === anchor && row.root.parentElement === anchor.parentElement && !row.root.nextElementSibling) return;
    if (readAppI18n(anchor)?.enabled === false) {
      if (row) removeRow();
      return;
    }
    if (row?.anchor !== anchor) {
      removeRow();
      row = buildRow(anchor);
    }
    refreshRow();
    anchor.parentElement.appendChild(row.root);
  };

  const choose = (value) => {
    closePopup(true);
    state.preference = value === 'auto' ? null : value;
    refreshRow();
    Promise.resolve(
      window.nativeStorage.updateItems({
        'agy.locale': state.preference,
        'agy.i18n.autoLocaleBannerDismissed': 'true',
      })
    ).catch((err) => console.warn('[agy-langpack] language not saved:', err));
  };

  function closePopup(refocus) {
    if (!popup) return;
    const { root, dispose } = popup;
    popup = null;
    dispose();
    root.remove();
    if (!row) return;
    row.button.setAttribute('aria-expanded', 'false');
    row.button.removeAttribute('aria-controls');
    if (refocus) row.button.focus({ preventScroll: true });
  }

  function openPopup() {
    const current = state.preference || 'auto';
    const theme = row.root.closest('.dark, .light');
    const root = make('div', theme ? (theme.classList.contains('dark') ? 'dark' : 'light') : '');
    root.style.cssText = 'position:fixed;left:0;top:0;z-index:6000';
    const panel = root.appendChild(
      make(
        'div',
        'agy-overlay surface-glass border rounded-lg bg-card text-foreground no-focus-ring flex flex-col shadow-md overflow-hidden max-w-[400px] w-max min-w-[120px]'
      )
    );
    const list = panel.appendChild(
      make('div', 'p-1 overflow-auto flex-1 flex flex-col overscroll-y-none w-full min-h-0 gap-px max-h-60')
    );
    list.id = `${ROW_ID}-list`;
    list.setAttribute('role', 'listbox');
    list.setAttribute('aria-labelledby', row.label.id);

    const items = optionsFor(row.anchor).map((value) => {
      const selected = value === current;
      const item = list.appendChild(
        make(
          'div',
          'agy-overlay-item w-full text-left whitespace-nowrap transition-colors duration-150 select-none rounded-md flex items-center gap-1.5 px-2 py-1 text-compact outline-none no-focus-ring text-secondary-foreground data-[selected]:text-foreground cursor-pointer focus:bg-secondary focus:text-foreground shrink-0'
        )
      );
      item.setAttribute('role', 'option');
      item.setAttribute('aria-selected', String(selected));
      item.tabIndex = -1;
      const label = item
        .appendChild(make('div', 'flex-grow flex flex-col min-w-0 text-left'))
        .appendChild(make('div', 'truncate', optionLabel(value)));
      if (value !== 'auto') label.lang = value;
      if (selected) {
        item.dataset.selected = '';
        item.appendChild(make('span', 'shrink-0')).appendChild(icon(CHECK, 18, ''));
      }
      item.addEventListener('pointermove', () => {
        if (document.activeElement !== item) item.focus({ preventScroll: true });
      });
      item.addEventListener('click', () => choose(value));
      return item;
    });

    let typed = '';
    let typedAt = 0;
    root.addEventListener('keydown', (e) => {
      const at = items.indexOf(document.activeElement);
      const go = (i) => items[Math.max(0, Math.min(items.length - 1, i))].focus();
      e.stopPropagation();
      if (e.key === 'Escape' || e.key === 'Tab') closePopup(true);
      else if (e.key === 'ArrowDown') go(at + 1);
      else if (e.key === 'ArrowUp') go(at < 0 ? items.length - 1 : at - 1);
      else if (e.key === 'Home') go(0);
      else if (e.key === 'End') go(items.length - 1);
      else if (e.key === 'Enter' || e.key === ' ') items[at]?.click();
      else if (e.key.length === 1 && !e.ctrlKey && !e.metaKey && !e.altKey) {
        typed = (e.timeStamp - typedAt < 700 ? typed : '') + e.key.toLowerCase();
        typedAt = e.timeStamp;
        items.find((i) => i.textContent.toLowerCase().startsWith(typed))?.focus();
      } else return;
      e.preventDefault();
    });

    const outside = (e) => {
      if (!root.contains(e.target) && !row?.button.contains(e.target)) closePopup(false);
    };
    const moved = (e) => {
      if (!(e.target instanceof Node && root.contains(e.target))) closePopup(false);
    };
    document.addEventListener('pointerdown', outside, true);
    window.addEventListener('scroll', moved, true);
    window.addEventListener('resize', moved);
    window.addEventListener('blur', moved);
    popup = {
      root,
      dispose() {
        document.removeEventListener('pointerdown', outside, true);
        window.removeEventListener('scroll', moved, true);
        window.removeEventListener('resize', moved);
        window.removeEventListener('blur', moved);
      },
    };

    document.body.appendChild(root);
    const box = row.button.getBoundingClientRect();
    const size = panel.getBoundingClientRect();
    const below = box.bottom + 4;
    const top = below + size.height <= innerHeight - 8 ? below : Math.max(8, box.top - 4 - size.height);
    root.style.top = `${Math.round(top)}px`;
    root.style.left = `${Math.round(Math.max(8, Math.min(box.right, innerWidth - 8) - size.width))}px`;
    row.button.setAttribute('aria-expanded', 'true');
    row.button.setAttribute('aria-controls', list.id);
    const active = items.find((i) => i.getAttribute('aria-selected') === 'true') || items[0];
    active.focus({ preventScroll: true });
    list.scrollTop = active.offsetTop - list.clientHeight / 2 + active.offsetHeight / 2;
  }

  // ------------------------------------------------------------------ wiring
  const syncLocale = () => {
    const next = findPack(document.documentElement?.lang) || 'en';
    if (next === state.locale) return false;
    state.locale = next;
    return true;
  };
  const retranslate = () => {
    if (document.body) visitTree(document.body);
    refreshRow();
  };
  const onMutations = (records) => {
    if (syncLocale()) {
      retranslate();
    } else {
      // In English too: text that was off the page during a switch comes back translated.
      for (const r of records) {
        if (r.type === 'characterData') visitText(r.target);
        else if (r.type === 'attributes') {
          if (r.attributeName !== 'lang') visitAttribute(r.target, r.attributeName);
        } else r.addedNodes.forEach(visitTree);
      }
    }
    if (records.some((r) => r.type === 'childList')) placeRow();
  };
  new MutationObserver((records) => guard('update', () => onMutations(records))).observe(document, {
    subtree: true,
    childList: true,
    characterData: true,
    attributes: true,
    attributeFilter: [...ATTRIBUTES, 'lang'],
  });

  const readPreference = (items) => {
    if (!items || !has(items, 'agy.locale')) return;
    state.preference = items['agy.locale'] || null;
    refreshRow();
  };
  const connectStorage = () => {
    const storage = window.nativeStorage;
    if (!storage?.getItems) return;
    storage.onChanged?.(readPreference);
    storage.getItems().then(readPreference, () => {});
  };
  // The app's preload publishes nativeStorage before any page script runs.
  if (window.nativeStorage) connectStorage();
  else document.addEventListener('DOMContentLoaded', connectStorage, { once: true });
}

if (typeof module !== 'undefined') module.exports = agyLangpackPage;
