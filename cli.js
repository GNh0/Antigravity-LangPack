#!/usr/bin/env node
'use strict';

const fs = require('fs');
const path = require('path');
const {
  PROJECT_ROOT,
  USER_DATA_DIR,
  CONFIG_FILE,
  MISSING_FILE,
  resolveAsarPath,
  getBackupPath,
  readConfig,
  writeConfig,
  writeRuntimePointer,
} = require('./lib/paths');
const asar = require('./lib/asar');
const hooks = require('./lib/hooks');

function parseArgs(argv) {
  const args = argv.slice(2);
  const cmd = args[0] || 'help';
  const opts = {};
  for (let i = 1; i < args.length; i++) {
    const a = args[i];
    if (a.startsWith('--')) {
      const [k, v] = a.slice(2).split('=');
      if (v !== undefined) {
        opts[k] = v;
      } else if (args[i + 1] && !args[i + 1].startsWith('--')) {
        opts[k] = args[++i];
      } else {
        opts[k] = true;
      }
    }
  }
  return { cmd, opts };
}

function cmdStatus(opts) {
  const asarPath = resolveAsarPath(opts.app);
  const config = readConfig();
  console.log('=== Antigravity Language Pack 상태 ===');
  console.log(`프로젝트 경로 : ${PROJECT_ROOT}`);
  console.log(`사용자 설정   : ${CONFIG_FILE}`);
  console.log(`활성화 여부   : ${config.enabled ? 'ON' : 'OFF'} (언어: ${config.locale})`);
  console.log(`미번역 수집기 : ${config.collectMissing ? 'ON' : 'OFF'}`);

  if (!asarPath) {
    console.log('Antigravity   : 자동 탐지 실패 (--app <경로> 옵션으로 지정 가능)');
    return;
  }

  const backupPath = getBackupPath(asarPath);
  const mainJs = asar.readFileText(asarPath, 'dist/main.js') || '';
  const preloadJs = asar.readFileText(asarPath, 'dist/preload.js') || '';
  const pkgRaw = asar.readFileText(asarPath, 'package.json');
  let appVersion = 'unknown';
  try {
    appVersion = JSON.parse(pkgRaw).version || 'unknown';
  } catch {
    // ignore
  }

  console.log(`Antigravity   : ${asarPath} (v${appVersion})`);
  console.log(`Main 훅       : ${hooks.hasMainHook(mainJs) ? '설치됨' : '미설치'}`);
  console.log(`Preload 훅    : ${hooks.hasPreloadHook(preloadJs) ? '설치됨' : '미설치'}`);
  console.log(`원본 백업     : ${fs.existsSync(backupPath) ? backupPath : '없음'}`);

  if (fs.existsSync(MISSING_FILE)) {
    try {
      const m = JSON.parse(fs.readFileSync(MISSING_FILE, 'utf8'));
      console.log(`수집된 미번역 : ${m.count || 0}개 (${MISSING_FILE})`);
    } catch {
      // ignore
    }
  }
}

function cmdInstall(opts) {
  const asarPath = resolveAsarPath(opts.app);
  if (!asarPath) {
    console.error('[오류] Antigravity 설치 경로를 찾지 못했습니다. --app "<설치경로>"로 지정해 주세요.');
    process.exit(1);
  }

  const backupPath = getBackupPath(asarPath);
  const mainJs = asar.readFileText(asarPath, 'dist/main.js');
  const preloadJs = asar.readFileText(asarPath, 'dist/preload.js');

  if (!mainJs || !preloadJs) {
    console.error('[오류] app.asar 내부에서 dist/main.js 또는 dist/preload.js를 찾을 수 없습니다.');
    process.exit(1);
  }

  // 1. 런타임 포인터 및 기본 설정 기록
  const ptr = writeRuntimePointer();
  const locale = typeof opts.lang === 'string' ? opts.lang : 'ko';
  const collectMissing = Boolean(opts.collect);
  writeConfig({ enabled: true, locale, collectMissing });

  // 2. 원본 백업 (클린 원본 상태일 때는 항상 최신 원본으로 백업 갱신하여 업데이트 후 구버전 복구 방지)
  const alreadyHooked = hooks.hasMainHook(mainJs) || hooks.hasPreloadHook(preloadJs);
  if (!alreadyHooked) {
    fs.copyFileSync(asarPath, backupPath);
    console.log(`[백업] 최신 원본 저장 완료: ${backupPath}`);
  } else if (fs.existsSync(backupPath)) {
    console.log(`[백업] 기존 원본 백업 유지: ${backupPath}`);
  } else {
    console.log('[백업] 이미 패치된 상태이며 기존 백업 파일이 없습니다 (제거 시 훅 제거로 복구됩니다).');
  }

  // 3. 훅 적용 후 임시 파일로 빌드 -> 원자적 교체 시도
  const patchedMain = hooks.applyMainHook(mainJs);
  const patchedPreload = hooks.applyPreloadHook(preloadJs);
  const tmpAsar = `${asarPath}.langpack.tmp`;

  try {
    asar.rewriteAsar(asarPath, tmpAsar, {
      'dist/main.js': patchedMain,
      'dist/preload.js': patchedPreload,
    });
    fs.renameSync(tmpAsar, asarPath);
  } catch (err) {
    try {
      if (fs.existsSync(tmpAsar)) fs.unlinkSync(tmpAsar);
    } catch {
      // ignore
    }
    if (err.code === 'EBUSY' || err.code === 'EPERM') {
      console.error('[오류] app.asar가 사용 중입니다. Antigravity를 완전히 종료(트레이 포함)한 뒤 다시 실행해 주세요.');
    } else {
      console.error('[오류] 패치 적용 실패:', err.message);
    }
    process.exit(1);
  }

  console.log('');
  console.log('[완료] Antigravity 언어팩 설치가 완료되었습니다!');
  console.log(`- 활성 언어 : ${locale}`);
  console.log(`- 사전 위치 : ${ptr.localesDir}`);
  console.log('- 단축키    : Ctrl+Alt+L (한국어/영문 토글), Ctrl+Alt+Shift+L (미번역 수집기 토글)');
  console.log('- Antigravity를 다시 실행하면 적용됩니다.');
}

function cmdUninstall(opts) {
  const asarPath = resolveAsarPath(opts.app);
  if (!asarPath) {
    console.error('[오류] Antigravity 설치 경로를 찾지 못했습니다.');
    process.exit(1);
  }

  const backupPath = getBackupPath(asarPath);

  if (fs.existsSync(backupPath)) {
    try {
      fs.copyFileSync(backupPath, asarPath);
      fs.unlinkSync(backupPath);
      console.log(`[복구] 원본 백업으로 완전히 복구했습니다: ${asarPath}`);
      return;
    } catch (err) {
      if (err.code === 'EBUSY' || err.code === 'EPERM') {
        console.error('[오류] app.asar가 사용 중입니다. Antigravity를 완전히 종료한 뒤 다시 실행해 주세요.');
        process.exit(1);
      }
      throw err;
    }
  }

  // 백업이 없으면 마커 기반으로 훅만 깔끔히 제거
  const mainJs = asar.readFileText(asarPath, 'dist/main.js');
  const preloadJs = asar.readFileText(asarPath, 'dist/preload.js');
  if (!mainJs || !preloadJs) {
    console.error('[오류] app.asar를 읽을 수 없습니다.');
    process.exit(1);
  }

  if (!hooks.hasMainHook(mainJs) && !hooks.hasPreloadHook(preloadJs)) {
    console.log('[안내] 언어팩 훅이 설치되어 있지 않습니다.');
    return;
  }

  const tmpAsar = `${asarPath}.langpack.tmp`;
  try {
    asar.rewriteAsar(asarPath, tmpAsar, {
      'dist/main.js': hooks.removeMainHook(mainJs),
      'dist/preload.js': hooks.removePreloadHook(preloadJs),
    });
    fs.renameSync(tmpAsar, asarPath);
    console.log('[복구] 훅을 제거하여 원본 상태로 되돌렸습니다.');
  } catch (err) {
    try {
      if (fs.existsSync(tmpAsar)) fs.unlinkSync(tmpAsar);
    } catch {
      // ignore
    }
    if (err.code === 'EBUSY' || err.code === 'EPERM') {
      console.error('[오류] app.asar가 사용 중입니다. Antigravity를 완전히 종료한 뒤 다시 실행해 주세요.');
    } else {
      console.error('[오류] 복구 실패:', err.message);
    }
    process.exit(1);
  }
}

function cmdToggle(enabled) {
  const cfg = writeConfig({ enabled });
  console.log(`[설정] 언어팩 ${cfg.enabled ? '활성화(ON)' : '비활성화(OFF)'} -> ${CONFIG_FILE}`);
  console.log('Antigravity가 실행 중이라면 몇 초 내 자동으로 반영됩니다.');
}

function cmdCollect(opts) {
  const next = opts.off ? false : true;
  const cfg = writeConfig({ collectMissing: next });
  console.log(`[설정] 미번역 자동 수집기 ${cfg.collectMissing ? 'ON' : 'OFF'}`);
  console.log(`수집 파일 위치: ${MISSING_FILE}`);
}

function cmdMissing() {
  if (!fs.existsSync(MISSING_FILE)) {
    console.log('수집된 미번역 문구가 아직 없습니다.');
    console.log('수집하려면: node cli.js collect 실행 후 Antigravity 화면을 둘러보세요.');
    return;
  }
  const data = JSON.parse(fs.readFileSync(MISSING_FILE, 'utf8'));
  const entries = Object.entries(data.items || {}).sort((a, b) => (b[1].seen || 0) - (a[1].seen || 0));
  console.log(`=== 수집된 미번역 문구 (${entries.length}개) ===`);
  for (const [text, info] of entries.slice(0, 50)) {
    console.log(`  [x${info.seen}] (${info.tag || '-'}:${info.attr || 'text'}) ${text}`);
  }
  if (entries.length > 50) {
    console.log(`  ... 외 ${entries.length - 50}개 (전체 목록: ${MISSING_FILE})`);
  }
}

function printHelp() {
  console.log(`
Antigravity Language Pack CLI

사용법:
  node cli.js status                   현재 설치 및 설정 상태 확인
  node cli.js install [--lang ko]      언어팩 훅 설치 (원본 자동 백업, Antigravity 종료 후 실행)
  node cli.js uninstall                원본으로 100% 복구 (Antigravity 종료 후 실행)
  node cli.js enable                   언어팩 켜기 (핫리로드)
  node cli.js disable                  언어팩 끄기 / 영문 원본 복귀 (핫리로드)
  node cli.js collect [--off]          미번역 문구 자동 수집기 켜기/끄기
  node cli.js missing                  수집된 미번역 문구 상위 50개 보기

옵션:
  --app "<경로>"                       Antigravity 설치 폴더 또는 app.asar 직접 지정
`);
}

const { cmd, opts } = parseArgs(process.argv);
switch (cmd) {
  case 'status':
    cmdStatus(opts);
    break;
  case 'install':
    cmdInstall(opts);
    break;
  case 'uninstall':
    cmdUninstall(opts);
    break;
  case 'enable':
    cmdToggle(true);
    break;
  case 'disable':
    cmdToggle(false);
    break;
  case 'collect':
    cmdCollect(opts);
    break;
  case 'missing':
    cmdMissing();
    break;
  default:
    printHelp();
    break;
}
