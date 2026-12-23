/**
 * Antigravity Language Pack - DOM Localization & Settings Injection Engine
 * (Sandboxed Preload Safe: pure DOM + electron.ipcRenderer)
 *
 * 주요 기능:
 * 1. Antigravity Settings 화면을 감지해 'Language / 언어' 설정 항목을 네이티브 스타일로 자동 주입
 *    - 드롭다운에서 언어 선택 시 즉시 전체 UI 실시간 변환 (재시작 불필요)
 * 2. WeakMap에 원본 영문 문자열을 보존해 언어 변경/원본 복귀 시 무손실 전환
 * 3. 채팅 본문/코드 블록/입력창/터미널 등 사용자 콘텐츠 영역 보호
 * 4. 동적 숫자·시간 문구 정규식 패턴 치환
 * 5. Collector 모드 시 미번역 UI 영문 자동 수집
 * 6. 단축키: Ctrl+Alt+L (언어 순환 전환), Ctrl+Alt+Shift+L (미번역 수집기 토글)
 */
function __agyLangpackStartDomEngine(ipcRenderer) {
  if (globalThis.__AGY_LANGPACK_DOM_STARTED__) return;
  globalThis.__AGY_LANGPACK_DOM_STARTED__ = true;

  const ATTRS = ['placeholder', 'title', 'aria-label'];
  const SETTINGS_CARD_ID = '__agy-langpack-settings-section';
  const SETTINGS_SELECT_ID = '__agy-langpack-language-select';

  const DEFAULT_EXCLUDE_SELECTORS = [
    'code',
    'pre',
    'kbd',
    'script',
    'style',
    'noscript',
    'textarea',
    'input',
    '[contenteditable="true"]',
    '.xterm',
    '.monaco-editor',
    '.cm-editor',
    '.CodeMirror',
    '.prose',
    '.markdown-body',
    '[data-langpack-ignore="true"]',
    '[data-message-role]',
    '[data-testid*="message"]',
    '[data-testid*="chat-content"]',
    '[data-testid*="markdown"]',
    '[data-testid*="terminal"]',
    '[data-testid*="diff"]',
  ];

  // Settings 화면 내 'Appearance / App Settings / Theme' 섹션을 탐지하기 위한 앵커 원문
  const SETTINGS_ANCHOR_TEXTS = new Set([
    'appearance',
    'app settings',
    'conversation width',
    'keep computer awake',
    'run in background',
    'auto-check for updates',
    'tool execution policy',
    'global settings',
  ]);

  const UI_LABELS = {
    en: {
      title: 'Language',
      desc: 'Choose the display language for the Antigravity interface.',
      collectLabel: 'Collect untranslated UI strings',
      toastPrefix: 'Language',
    },
    ko: {
      title: '언어 (Language)',
      desc: 'Antigravity 인터페이스의 표시 언어를 선택합니다.',
      collectLabel: '미번역 UI 문구 자동 수집',
      toastPrefix: '언어 변경',
    },
    ja: {
      title: '言語 (Language)',
      desc: 'Antigravity インターフェースの表示言語を選択します。',
      collectLabel: '未翻訳UI文字列を自動収集',
      toastPrefix: '言語',
    },
    'zh-CN': {
      title: '语言 (Language)',
      desc: '选择 Antigravity 界面的显示语言。',
      collectLabel: '自动收集未翻译的界面文本',
      toastPrefix: '语言',
    },
  };

  const originalTextMap = new WeakMap();
  const originalAttrMap = new WeakMap();

  let currentState = null;
  let exactMap = new Map();
  let lowerMap = new Map();
  let compiledPatterns = [];
  let combinedExcludeSelector = DEFAULT_EXCLUDE_SELECTORS.join(',');

  let observer = null;
  let scanScheduled = false;
  const pendingRoots = new Set();

  const reportedSet = new Set();
  const missingQueue = [];
  let flushTimer = null;

  function getActiveLocaleCode() {
    if (!currentState || !currentState.config || !currentState.config.enabled) return 'en';
    return currentState.config.locale || 'en';
  }

  function getUiLabels() {
    const code = getActiveLocaleCode();
    const packUi = currentState && currentState.pack && currentState.pack.ui;
    const fallback = UI_LABELS[code] || UI_LABELS.en;
    return {
      title: (packUi && packUi.languageSettingTitle) || fallback.title,
      desc: (packUi && packUi.languageSettingDescription) || fallback.desc,
      collectLabel: (packUi && packUi.collectLabel) || fallback.collectLabel,
      toastPrefix: fallback.toastPrefix,
    };
  }

  function compileState(state) {
    currentState = state;
    exactMap = new Map();
    lowerMap = new Map();
    compiledPatterns = [];

    const pack = state && state.pack;
    if (pack && pack.strings) {
      for (const [k, v] of Object.entries(pack.strings)) {
        const key = String(k).trim();
        if (!key || typeof v !== 'string') continue;
        exactMap.set(key, v);
        lowerMap.set(key.toLowerCase(), v);
      }
    }

    if (pack && Array.isArray(pack.patterns)) {
      for (const p of pack.patterns) {
        if (!p || !p.regex || typeof p.replace !== 'string') continue;
        try {
          compiledPatterns.push({
            re: new RegExp(p.regex, p.flags || ''),
            replace: p.replace,
          });
        } catch {
          // ignore invalid regex
        }
      }
    }

    const extraSelectors = (pack && Array.isArray(pack.excludeSelectors)) ? pack.excludeSelectors : [];
    combinedExcludeSelector = [...DEFAULT_EXCLUDE_SELECTORS, ...extraSelectors].join(',');
  }

  function isExcludedElement(el) {
    if (!el || el.nodeType !== 1) return false;
    try {
      if (el.closest(combinedExcludeSelector)) return true;
    } catch {
      try {
        if (el.closest(DEFAULT_EXCLUDE_SELECTORS.join(','))) return true;
      } catch {
        return false;
      }
    }
    return false;
  }

  function isCandidateUiEnglish(text) {
    if (!text) return false;
    const t = text.trim();
    if (t.length < 2 || t.length > 100) return false;
    if (/[가-힣\u3040-\u30ff\u4e00-\u9fff]/.test(t)) return false;
    if (!/[A-Za-z]{2,}/.test(t)) return false;
    if (/^(https?:\/\/|file:\/\/|[A-Za-z]:\\|\/[\w.-]+|[\w.-]+\.(js|ts|tsx|jsx|json|md|py|exe|dll|asar|css|html|yml|yaml|sql|cs)$)/i.test(t)) {
      return false;
    }
    if (/^[\w.+-]+@[\w.-]+\.[A-Za-z]{2,}$/.test(t)) return false;
    if (/^[0-9a-f]{7,64}$/i.test(t)) return false;
    if (/^[A-Z0-9_]{3,}$/.test(t)) return false;
    if (/^(--?[a-z0-9-]+|\/[a-z0-9-]+)$/i.test(t)) return false;
    if (t.includes('\n')) return false;
    return true;
  }

  function translateString(rawText) {
    if (!rawText) return null;
    const trimmed = rawText.trim();
    if (!trimmed) return null;

    let translated = exactMap.get(trimmed);
    if (translated === undefined) {
      translated = lowerMap.get(trimmed.toLowerCase());
    }
    if (translated === undefined) {
      for (const pat of compiledPatterns) {
        if (pat.re.test(trimmed)) {
          translated = trimmed.replace(pat.re, pat.replace);
          break;
        }
      }
    }

    if (translated === undefined || translated === trimmed) {
      return null;
    }

    const leading = rawText.match(/^\s*/)[0];
    const trailing = rawText.match(/\s*$/)[0];
    return leading + translated + trailing;
  }

  function queueMissing(text, tag, attr) {
    if (!currentState || !currentState.config || !currentState.config.collectMissing) return;
    const trimmed = text.trim();
    if (reportedSet.has(trimmed)) return;
    if (!isCandidateUiEnglish(trimmed)) return;

    reportedSet.add(trimmed);
    missingQueue.push({ text: trimmed, tag: (tag || '').toLowerCase(), attr: attr || 'text' });

    if (!flushTimer) {
      flushTimer = setTimeout(() => {
        flushTimer = null;
        if (missingQueue.length === 0) return;
        const batch = missingQueue.splice(0, 100);
        try {
          ipcRenderer.invoke('agy-langpack:report-missing', batch).catch(() => {});
        } catch {
          // ignore
        }
      }, 1200);
    }
  }

  function getOriginalOrCurrentText(node) {
    if (originalTextMap.has(node)) return originalTextMap.get(node);
    return node.nodeValue || '';
  }

  function processTextNode(node) {
    const parent = node.parentElement;
    if (!parent || isExcludedElement(parent)) return;

    const activeCode = getActiveLocaleCode();

    if (activeCode === 'en') {
      if (originalTextMap.has(node)) {
        const orig = originalTextMap.get(node);
        if (node.nodeValue !== orig) {
          node.nodeValue = orig;
        }
      }
      return;
    }

    let sourceText;
    if (originalTextMap.has(node)) {
      const savedOrig = originalTextMap.get(node);
      const expectedTranslated = translateString(savedOrig);
      if (node.nodeValue === expectedTranslated) {
        return;
      }
      // 다른 언어로 전환된 경우 savedOrig 기준으로 재번역해야 함
      // React가 새 영문 텍스트로 교체했을 때만 savedOrig 갱신
      if (node.nodeValue !== savedOrig && isCandidateUiEnglish(node.nodeValue)) {
        sourceText = node.nodeValue;
        originalTextMap.set(node, sourceText);
      } else {
        sourceText = savedOrig;
      }
    } else {
      sourceText = node.nodeValue;
    }

    const translated = translateString(sourceText);
    if (translated !== null) {
      if (!originalTextMap.has(node)) {
        originalTextMap.set(node, sourceText);
      }
      if (node.nodeValue !== translated) {
        node.nodeValue = translated;
      }
    } else {
      // 번역이 없는 새 언어로 전환됐다면 이전 언어 잔재가 남지 않게 원문 복원
      if (originalTextMap.has(node) && node.nodeValue !== sourceText) {
        node.nodeValue = sourceText;
      }
      queueMissing(sourceText, parent.tagName, 'text');
    }
  }

  function processElementAttrs(el) {
    if (!el || el.nodeType !== 1 || isExcludedElement(el)) return;
    const activeCode = getActiveLocaleCode();
    let savedAttrs = originalAttrMap.get(el);

    for (const attr of ATTRS) {
      if (!el.hasAttribute(attr)) continue;
      const curVal = el.getAttribute(attr);
      if (!curVal) continue;

      if (activeCode === 'en') {
        if (savedAttrs && savedAttrs.has(attr)) {
          const orig = savedAttrs.get(attr);
          if (curVal !== orig) el.setAttribute(attr, orig);
        }
        continue;
      }

      let sourceVal = curVal;
      if (savedAttrs && savedAttrs.has(attr)) {
        const savedOrig = savedAttrs.get(attr);
        const expected = translateString(savedOrig);
        if (curVal === expected) continue;
        if (curVal !== savedOrig && isCandidateUiEnglish(curVal)) {
          savedAttrs.set(attr, curVal);
          sourceVal = curVal;
        } else {
          sourceVal = savedOrig;
        }
      }

      const translated = translateString(sourceVal);
      if (translated !== null) {
        if (!savedAttrs) {
          savedAttrs = new Map();
          originalAttrMap.set(el, savedAttrs);
        }
        if (!savedAttrs.has(attr)) {
          savedAttrs.set(attr, sourceVal);
        }
        if (curVal !== translated) {
          el.setAttribute(attr, translated);
        }
      } else {
        if (savedAttrs && savedAttrs.has(attr) && curVal !== sourceVal) {
          el.setAttribute(attr, sourceVal);
        }
        queueMissing(sourceVal, el.tagName, attr);
      }
    }
  }

  /**
   * Settings 화면을 감지하여 네이티브 스타일의 'Language / 언어' 설정 항목을 주입/동기화한다.
   */
  function findSettingsAnchorContainer() {
    if (!document.body) return null;
    const candidates = document.querySelectorAll('h1, h2, h3, h4, label, span, div, p');
    for (const el of candidates) {
      if (el.id === SETTINGS_CARD_ID || el.closest('#' + SETTINGS_CARD_ID)) continue;
      if (el.childNodes.length === 0 || el.childNodes.length > 3) continue;

      let origText = '';
      for (const child of el.childNodes) {
        if (child.nodeType === 3) {
          origText += getOriginalOrCurrentText(child);
        }
      }
      const norm = origText.trim().toLowerCase();
      if (!norm || !SETTINGS_ANCHOR_TEXTS.has(norm)) continue;

      // 사이드바 탭 버튼이 아니라 실제 설정 본문 패널 안의 항목인지 확인 (폭이 충분히 넓고 main/dialog/scroll 영역 내부)
      const rect = el.getBoundingClientRect();
      if (rect.width === 0 && rect.height === 0) continue;
      if (el.closest('nav, aside') && rect.left < 260) continue;

      // 해당 설정 섹션 블록 컨테이너 탐색
      let section = el.parentElement;
      for (let depth = 0; depth < 4 && section && section.parentElement; depth++) {
        const sRect = section.getBoundingClientRect();
        if (sRect.width >= 320 && sRect.height >= 36 && sRect.height < 600) {
          return section;
        }
        section = section.parentElement;
      }
      return el.parentElement;
    }
    return null;
  }

  function detectThemeColors(referenceEl) {
    try {
      const bodyStyle = window.getComputedStyle(document.body);
      const refStyle = referenceEl ? window.getComputedStyle(referenceEl) : bodyStyle;
      const bg = bodyStyle.backgroundColor || 'rgb(24, 24, 27)';
      const rgb = bg.match(/\d+/g);
      const isLight = rgb && rgb.length >= 3
        ? (Number(rgb[0]) * 0.299 + Number(rgb[1]) * 0.587 + Number(rgb[2]) * 0.114) > 140
        : false;

      return {
        isLight,
        textColor: refStyle.color || (isLight ? '#18181b' : '#f4f4f5'),
        mutedColor: isLight ? 'rgba(24,24,27,0.62)' : 'rgba(244,244,245,0.62)',
        cardBg: isLight ? 'rgba(0,0,0,0.03)' : 'rgba(255,255,255,0.04)',
        borderColor: isLight ? 'rgba(0,0,0,0.12)' : 'rgba(255,255,255,0.12)',
        selectBg: isLight ? '#ffffff' : '#1e1f26',
        selectText: isLight ? '#18181b' : '#f4f4f5',
      };
    } catch {
      return {
        isLight: false,
        textColor: '#f4f4f5',
        mutedColor: 'rgba(244,244,245,0.62)',
        cardBg: 'rgba(255,255,255,0.04)',
        borderColor: 'rgba(255,255,255,0.12)',
        selectBg: '#1e1f26',
        selectText: '#f4f4f5',
      };
    }
  }

  function updateSettingsWidget(card) {
    const labels = getUiLabels();
    const activeCode = getActiveLocaleCode();
    const locales = (currentState && Array.isArray(currentState.availableLocales) && currentState.availableLocales.length > 0)
      ? currentState.availableLocales
      : [{ code: 'en', name: 'English (Original)' }, { code: 'ko', name: '한국어 (Korean)' }];

    const titleEl = card.querySelector('[data-role="lp-title"]');
    const descEl = card.querySelector('[data-role="lp-desc"]');
    const selectEl = card.querySelector('#' + SETTINGS_SELECT_ID);

    if (titleEl) titleEl.textContent = labels.title;
    if (descEl) descEl.textContent = labels.desc;

    if (selectEl) {
      const sig = locales.map((l) => l.code + ':' + l.name).join('|');
      if (selectEl.dataset.optionsSig !== sig) {
        selectEl.innerHTML = '';
        for (const loc of locales) {
          const opt = document.createElement('option');
          opt.value = loc.code;
          opt.textContent = loc.name;
          selectEl.appendChild(opt);
        }
        selectEl.dataset.optionsSig = sig;
      }
      if (selectEl.value !== activeCode) {
        selectEl.value = activeCode;
      }
    }
  }

  function ensureSettingsLanguageControl() {
    const existing = document.getElementById(SETTINGS_CARD_ID);
    if (existing && existing.isConnected) {
      updateSettingsWidget(existing);
      return;
    }

    const anchor = findSettingsAnchorContainer();
    if (!anchor || !anchor.parentElement) return;

    const theme = detectThemeColors(anchor);
    const card = document.createElement('div');
    card.id = SETTINGS_CARD_ID;
    card.setAttribute('data-langpack-ignore', 'true');
    Object.assign(card.style, {
      display: 'flex',
      alignItems: 'center',
      justifyContent: 'space-between',
      gap: '16px',
      padding: '12px 14px',
      margin: '10px 0',
      borderRadius: '10px',
      background: theme.cardBg,
      border: '1px solid ' + theme.borderColor,
      color: theme.textColor,
      boxSizing: 'border-box',
      width: '100%',
    });

    const left = document.createElement('div');
    Object.assign(left.style, { display: 'flex', flexDirection: 'column', gap: '3px', minWidth: '0' });

    const title = document.createElement('div');
    title.setAttribute('data-role', 'lp-title');
    Object.assign(title.style, { fontSize: '13px', fontWeight: '600', color: theme.textColor });

    const desc = document.createElement('div');
    desc.setAttribute('data-role', 'lp-desc');
    Object.assign(desc.style, { fontSize: '12px', color: theme.mutedColor });

    left.appendChild(title);
    left.appendChild(desc);

    const select = document.createElement('select');
    select.id = SETTINGS_SELECT_ID;
    Object.assign(select.style, {
      minWidth: '175px',
      padding: '6px 10px',
      borderRadius: '7px',
      border: '1px solid ' + theme.borderColor,
      background: theme.selectBg,
      color: theme.selectText,
      fontSize: '12.5px',
      cursor: 'pointer',
      outline: 'none',
      flexShrink: '0',
    });

    select.addEventListener('change', () => {
      const nextCode = select.value;
      const patch = nextCode === 'en'
        ? { enabled: false, locale: 'en' }
        : { enabled: true, locale: nextCode };
      ipcRenderer.invoke('agy-langpack:set-config', patch).then(() => {
        const chosen = (currentState?.availableLocales || []).find((l) => l.code === nextCode);
        showToast(getUiLabels().toastPrefix + ': ' + (chosen ? chosen.name : nextCode));
      }).catch(() => {});
    });

    card.appendChild(left);
    card.appendChild(select);

    // 앵커 섹션 바로 위(또는 아래)에 깔끔하게 삽입
    anchor.parentElement.insertBefore(card, anchor);
    updateSettingsWidget(card);
  }

  function scanRoot(root) {
    if (!root) return;
    if (root.nodeType === 3) {
      processTextNode(root);
      return;
    }
    if (root.nodeType !== 1 && root.nodeType !== 9 && root.nodeType !== 11) return;

    if (root.nodeType === 1) {
      if (isExcludedElement(root)) return;
      processElementAttrs(root);
    }

    const walker = document.createTreeWalker(
      root,
      NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT,
      {
        acceptNode(n) {
          if (n.nodeType === 1 && isExcludedElement(n)) {
            return NodeFilter.FILTER_REJECT;
          }
          return NodeFilter.FILTER_ACCEPT;
        },
      }
    );

    let cur;
    while ((cur = walker.nextNode())) {
      if (cur.nodeType === 3) {
        processTextNode(cur);
      } else if (cur.nodeType === 1) {
        processElementAttrs(cur);
      }
    }

    ensureSettingsLanguageControl();
  }

  function scheduleScan(root) {
    if (root) pendingRoots.add(root);
    if (scanScheduled) return;
    scanScheduled = true;
    requestAnimationFrame(() => {
      scanScheduled = false;
      const targets = Array.from(pendingRoots);
      pendingRoots.clear();
      if (targets.length === 0) return;
      if (targets.includes(document.body) || targets.length > 25) {
        scanRoot(document.body);
      } else {
        for (const t of targets) {
          if (t && t.isConnected) scanRoot(t);
        }
      }
    });
  }

  function showToast(message) {
    if (!currentState?.config?.showToast) return;
    try {
      let el = document.getElementById('__agy-langpack-toast');
      if (!el) {
        el = document.createElement('div');
        el.id = '__agy-langpack-toast';
        el.setAttribute('data-langpack-ignore', 'true');
        Object.assign(el.style, {
          position: 'fixed',
          right: '16px',
          bottom: '16px',
          zIndex: '2147483647',
          padding: '8px 14px',
          borderRadius: '8px',
          background: 'rgba(20, 22, 28, 0.92)',
          color: '#f3f4f6',
          fontSize: '12px',
          fontFamily: 'system-ui, -apple-system, "Malgun Gothic", sans-serif',
          boxShadow: '0 6px 20px rgba(0,0,0,0.35)',
          border: '1px solid rgba(255,255,255,0.12)',
          pointerEvents: 'none',
          transition: 'opacity 0.2s ease',
          opacity: '0',
        });
        document.body.appendChild(el);
      }
      el.textContent = message;
      el.style.opacity = '1';
      clearTimeout(el.__hideTimer);
      el.__hideTimer = setTimeout(() => {
        el.style.opacity = '0';
      }, 2200);
    } catch {
      // ignore
    }
  }

  function installHotkeys() {
    window.addEventListener(
      'keydown',
      (e) => {
        // Ctrl+Alt+L: 설치된 언어팩 순환 전환 (en -> ko -> ja -> zh-CN -> ...)
        if (e.ctrlKey && e.altKey && !e.shiftKey && e.code === 'KeyL') {
          e.preventDefault();
          const locales = (currentState && currentState.availableLocales) || [{ code: 'en', name: 'English' }];
          const curCode = getActiveLocaleCode();
          const curIdx = locales.findIndex((l) => l.code === curCode);
          const nextLoc = locales[(curIdx + 1) % locales.length];
          const patch = nextLoc.code === 'en'
            ? { enabled: false, locale: 'en' }
            : { enabled: true, locale: nextLoc.code };
          ipcRenderer.invoke('agy-langpack:set-config', patch).then(() => {
            showToast(getUiLabels().toastPrefix + ': ' + nextLoc.name);
          }).catch(() => {});
        }
        // Ctrl+Alt+Shift+L: 미번역 자동 수집기 토글
        if (e.ctrlKey && e.altKey && e.shiftKey && e.code === 'KeyL') {
          e.preventDefault();
          const nextCollect = !(currentState?.config?.collectMissing);
          ipcRenderer.invoke('agy-langpack:set-config', { collectMissing: nextCollect }).then(() => {
            showToast(nextCollect ? 'Language Pack Collector: ON' : 'Language Pack Collector: OFF');
          }).catch(() => {});
        }
      },
      true
    );
  }

  function startObserver() {
    if (observer || !document.body) return;
    observer = new MutationObserver((mutations) => {
      for (const m of mutations) {
        if (m.type === 'childList') {
          for (const added of m.addedNodes) {
            scheduleScan(added);
          }
        } else if (m.type === 'characterData') {
          scheduleScan(m.target);
        } else if (m.type === 'attributes') {
          scheduleScan(m.target);
        }
      }
    });
    observer.observe(document.body, {
      childList: true,
      subtree: true,
      characterData: true,
      attributes: true,
      attributeFilter: ATTRS,
    });
  }

  function boot() {
    ipcRenderer
      .invoke('agy-langpack:get-state')
      .then((state) => {
        compileState(state);
        if (document.body) {
          scanRoot(document.body);
          startObserver();
        }
        installHotkeys();
      })
      .catch(() => {});

    ipcRenderer.on('agy-langpack:state-changed', (_event, nextState) => {
      compileState(nextState);
      if (document.body) {
        scanRoot(document.body);
      }
    });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', boot, { once: true });
  } else {
    boot();
  }
}

if (typeof module !== 'undefined' && module.exports) {
  module.exports = { __agyLangpackStartDomEngine };
}
