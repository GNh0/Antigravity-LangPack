#!/usr/bin/env node
'use strict';

const { resolveAsarPath, readLegacyLocale, removeLegacyData } = require('./lib/paths');
const { loadPacks } = require('./lib/hooks');
const patch = require('./lib/patch');

const HELP = `Antigravity 언어팩

사용법:
  node cli.js status                 설치 상태 보기
  node cli.js install [--lang ko]    설치 또는 업데이트 (Antigravity를 종료한 뒤 실행)
  node cli.js uninstall              원본으로 복구 (Antigravity를 종료한 뒤 실행)

옵션:
  --lang <언어>   처음 표시할 언어. auto는 시스템 언어, 생략하면 지금 설정 유지
  --app <경로>    Antigravity 설치 폴더 또는 app.asar`;

function parse(argv) {
  const options = {};
  for (let i = 1; i < argv.length; i++) {
    const m = /^--(lang|app)(?:=(.*))?$/.exec(argv[i]);
    if (!m) throw new Error(`알 수 없는 옵션: ${argv[i]}`);
    options[m[1]] = m[2] ?? argv[++i];
    if (!options[m[1]]) throw new Error(`--${m[1]} 값이 없습니다.`);
  }
  return { command: argv[0], options };
}

/** The app itself is done at this point; leftovers are no reason to fail. */
function cleanUp() {
  try {
    removeLegacyData();
  } catch (err) {
    console.warn(`이전 버전의 데이터를 지우지 못했습니다: ${err.message}`);
  }
}

function run() {
  const { command, options } = parse(process.argv.slice(2));
  if (!['status', 'install', 'uninstall'].includes(command)) return console.log(HELP);

  const asarPath = resolveAsarPath(options.app);
  if (!asarPath) throw new Error('Antigravity를 찾지 못했습니다. --app으로 설치 폴더를 지정해 주세요.');

  if (command === 'status') {
    const s = patch.readState(asarPath);
    console.log(`Antigravity : v${s.version} (${asarPath})`);
    console.log(`언어팩      : ${s.installed ? '설치됨' : '설치 안 됨'}`);
    console.log(`원본 백업   : ${s.backup ? '있음' : '없음'}`);
    return undefined;
  }
  if (command === 'install') {
    const languages = ['auto', 'en', ...Object.keys(loadPacks())];
    if (options.lang && !languages.includes(options.lang)) {
      throw new Error(`지원하지 않는 언어: ${options.lang}\n지원 언어: ${languages.join(', ')}`);
    }
    const legacy = readLegacyLocale();
    patch.install(asarPath, options.lang ?? (languages.includes(legacy) ? legacy : undefined));
    cleanUp();
    return console.log('설치했습니다. Antigravity를 실행한 뒤 설정 > 일반 > 애플리케이션에서 언어를 바꿀 수 있습니다.');
  }
  const result = patch.uninstall(asarPath);
  cleanUp();
  return console.log(result === 'clean' ? '언어팩이 설치되어 있지 않습니다.' : '원본으로 복구했습니다.');
}

try {
  run();
} catch (err) {
  const busy = err.code === 'EBUSY' || err.code === 'EPERM' || err.code === 'EACCES';
  console.error(busy ? '[오류] app.asar를 바꿀 수 없습니다. Antigravity를 트레이까지 완전히 종료한 뒤 다시 실행해 주세요. Program Files에 설치했다면 관리자 권한이 필요합니다.' : `[오류] ${err.message}`);
  process.exitCode = 1;
}
