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

  // Application 카드 내부 행 탐색용 앵커 원문
  const APPLICATION_ROW_ANCHORS = [
    'automatic check for updates',
    'keep in menu bar',
    'prevent sleep',
  ];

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
  const lastTranslatedTextMap = new WeakMap();
  const originalAttrMap = new WeakMap();
  const lastTranslatedAttrMap = new WeakMap();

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
        lastTranslatedTextMap.set(node, orig);
      }
      return;
    }

    let sourceText;
    if (originalTextMap.has(node)) {
      const savedOrig = originalTextMap.get(node);
      const lastWritten = lastTranslatedTextMap.get(node);
      // 직전에 우리가 쓴 번역문(예: 폴란드어 'Ogólne')이거나 원문 그대로라면
      // React가 바꾼 게 아니므로 항상 최초 영문 원문(savedOrig) 기준으로 재번역
      if (node.nodeValue === lastWritten || node.nodeValue === savedOrig) {
        sourceText = savedOrig;
      } else {
        // React가 동적으로 새 텍스트로 교체함 -> 새 원문으로 갱신
        sourceText = node.nodeValue;
        originalTextMap.set(node, sourceText);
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
      lastTranslatedTextMap.set(node, translated);
    } else {
      if (originalTextMap.has(node) && node.nodeValue !== sourceText) {
        node.nodeValue = sourceText;
      }
      if (originalTextMap.has(node)) {
        lastTranslatedTextMap.set(node, sourceText);
      }
      queueMissing(sourceText, parent.tagName, 'text');
    }
  }

  function processElementAttrs(el) {
    if (!el || el.nodeType !== 1 || isExcludedElement(el)) return;
    const activeCode = getActiveLocaleCode();
    let savedAttrs = originalAttrMap.get(el);
    let lastAttrs = lastTranslatedAttrMap.get(el);

    for (const attr of ATTRS) {
      if (!el.hasAttribute(attr)) continue;
      const curVal = el.getAttribute(attr);
      if (!curVal) continue;

      if (activeCode === 'en') {
        if (savedAttrs && savedAttrs.has(attr)) {
          const orig = savedAttrs.get(attr);
          if (curVal !== orig) el.setAttribute(attr, orig);
          if (!lastAttrs) {
            lastAttrs = new Map();
            lastTranslatedAttrMap.set(el, lastAttrs);
          }
          lastAttrs.set(attr, orig);
        }
        continue;
      }

      let sourceVal = curVal;
      if (savedAttrs && savedAttrs.has(attr)) {
        const savedOrig = savedAttrs.get(attr);
        const lastWritten = lastAttrs ? lastAttrs.get(attr) : undefined;
        if (curVal === lastWritten || curVal === savedOrig) {
          sourceVal = savedOrig;
        } else {
          savedAttrs.set(attr, curVal);
          sourceVal = curVal;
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
        if (!lastAttrs) {
          lastAttrs = new Map();
          lastTranslatedAttrMap.set(el, lastAttrs);
        }
        lastAttrs.set(attr, translated);
      } else {
        if (savedAttrs && savedAttrs.has(attr)) {
          if (curVal !== sourceVal) el.setAttribute(attr, sourceVal);
          if (!lastAttrs) {
            lastAttrs = new Map();
            lastTranslatedAttrMap.set(el, lastAttrs);
          }
          lastAttrs.set(attr, sourceVal);
        }
        queueMissing(sourceVal, el.tagName, attr);
      }
    }
  }

  /**
   * Settings 오른쪽 본문 패널을 감지하여 네이티브 스타일의 'Language / 언어' 설정 항목을 주입/동기화한다.
   * 왼쪽 좁은 네비게이션 사이드바(버튼/탭, 폭 < 360px)에는 절대 삽입하지 않는다.
   */
  function isVerticallyStackedCard(cardEl) {
    if (!cardEl || cardEl.children.length < 2) return false;
    const style = window.getComputedStyle(cardEl);
    // 가로 flex/inline-flex 행 컨테이너는 절대 카드가 아님
    if (style && style.display && style.display.indexOf('flex') !== -1 && style.flexDirection !== 'column') {
      return false;
    }
    if (style && style.display && style.display.indexOf('grid') !== -1) {
      return false;
    }
    // 실제 렌더링 좌표로 첫 두 자식이 위→아래로 세로 적층되어 있는지 확인
    const r0 = cardEl.children[0].getBoundingClientRect();
    const r1 = cardEl.children[1].getBoundingClientRect();
    if (r0.width < 320 || r1.width < 320) return false;
    if (r1.top < r0.bottom - 6) return false;
    if (Math.abs(r1.left - r0.left) > 24) return false;
    // 단일 텍스트 컬럼이 아닌, 2개 이상의 설정 스위치/컨트롤을 포함하는 진짜 설정 카드인지 검증
    const controls = cardEl.querySelectorAll('button, input, select, [role="switch"], [role="checkbox"]');
    if (controls.length < 2) return false;
    return true;
  }

  /**
   * Settings → General(일반) → Application 카드(세로 스택 컨테이너)와
   * 마지막 행(Automatic check for updates)을 정확히 찾아 반환한다.
   */
  function findApplicationCardTarget() {
    if (!document.body) return null;
    const candidates = document.querySelectorAll('h1, h2, h3, h4, label, span, div, p');

    for (const anchorText of APPLICATION_ROW_ANCHORS) {
      for (const el of candidates) {
        if (el.id === SETTINGS_CARD_ID || el.closest('#' + SETTINGS_CARD_ID)) continue;
        if (el.closest('button, a, nav, aside, [role="tab"], [role="menuitem"], [role="option"], [role="navigation"]')) {
          continue;
        }
        if (el.childNodes.length === 0 || el.childNodes.length > 3) continue;

        let origText = '';
        for (const child of el.childNodes) {
          if (child.nodeType === 3) {
            origText += getOriginalOrCurrentText(child);
          }
        }
        if (origText.trim().toLowerCase() !== anchorText) continue;

        const rect = el.getBoundingClientRect();
        if (rect.width === 0 && rect.height === 0) continue;
        if (rect.left < 200) continue;

        // 텍스트에서 위로 올라가며 "세로로 쌓인 2개 이상 행을 가진" 진짜 Application 카드를 찾는다.
        let rowEl = el.parentElement;
        for (let depth = 0; depth < 8 && rowEl && rowEl.parentElement; depth++) {
          const cardEl = rowEl.parentElement;
          const rowRect = rowEl.getBoundingClientRect();
          const cardRect = cardEl.getBoundingClientRect();
          if (
            rowRect.width >= 360 &&
            cardRect.width >= 360 &&
            rowRect.height >= 36 &&
            rowRect.height <= 220 &&
            cardRect.height >= 120 &&
            cardRect.height <= 900 &&
            isVerticallyStackedCard(cardEl)
          ) {
            return { cardEl, referenceRow: rowEl };
          }
          rowEl = cardEl;
        }
      }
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
      const parentEl = existing.parentElement;
      const parentRect = parentEl ? parentEl.getBoundingClientRect() : null;
      if (!parentEl || !isVerticallyStackedCard(parentEl) || (parentRect && (parentRect.width < 360 || parentRect.left < 200))) {
        existing.remove();
      } else {
        updateSettingsWidget(existing);
        return;
      }
    }

    const target = findApplicationCardTarget();
    if (!target || !target.cardEl) return;

    const { cardEl, referenceRow } = target;
    const theme = detectThemeColors(referenceRow);
    const refStyle = window.getComputedStyle(referenceRow);
    const rowPadding = (refStyle && refStyle.padding && refStyle.padding !== '0px')
      ? refStyle.padding
      : '14px 16px';
    const dividerColor = (refStyle && refStyle.borderTopColor && refStyle.borderTopWidth && refStyle.borderTopWidth !== '0px')
      ? refStyle.borderTopColor
      : theme.borderColor;

    const row = document.createElement('div');
    row.id = SETTINGS_CARD_ID;
    row.setAttribute('data-langpack-ignore', 'true');
    Object.assign(row.style, {
      display: 'flex',
      flexWrap: 'wrap',
      alignItems: 'center',
      justifyContent: 'space-between',
      gap: '10px 16px',
      padding: rowPadding,
      borderTop: '1px solid ' + dividerColor,
      color: theme.textColor,
      boxSizing: 'border-box',
      width: '100%',
    });

    const left = document.createElement('div');
    Object.assign(left.style, {
      display: 'flex',
      flexDirection: 'column',
      gap: '3px',
      flex: '1 1 240px',
      minWidth: '0',
      wordBreak: 'keep-all',
      overflowWrap: 'break-word',
    });

    const title = document.createElement('div');
    title.setAttribute('data-role', 'lp-title');
    Object.assign(title.style, {
      fontSize: '13.5px',
      fontWeight: '600',
      lineHeight: '1.35',
      color: theme.textColor,
      whiteSpace: 'normal',
      wordBreak: 'keep-all',
    });

    const desc = document.createElement('div');
    desc.setAttribute('data-role', 'lp-desc');
    Object.assign(desc.style, {
      fontSize: '12px',
      lineHeight: '1.45',
      color: theme.mutedColor,
      whiteSpace: 'normal',
      wordBreak: 'keep-all',
    });

    left.appendChild(title);
    left.appendChild(desc);

    const select = document.createElement('select');
    select.id = SETTINGS_SELECT_ID;
    Object.assign(select.style, {
      width: '190px',
      maxWidth: '100%',
      padding: '6px 10px',
      borderRadius: '7px',
      border: '1px solid ' + theme.borderColor,
      background: theme.selectBg,
      color: theme.selectText,
      fontSize: '12.5px',
      cursor: 'pointer',
      outline: 'none',
      flex: '0 0 auto',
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

    row.appendChild(left);
    row.appendChild(select);

    // Application 카드 내부 맨 아래(Automatic check for updates 바로 아래)에 네이티브 행으로 삽입
    cardEl.appendChild(row);
    updateSettingsWidget(row);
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
