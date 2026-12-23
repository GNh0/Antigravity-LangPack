# Antigravity-LangPack

Google **Antigravity Desktop App**에 **언어 설정(Language Setting)** 기능을 추가해 주는 비공식 다국어 언어팩입니다.

## 지원 언어 (총 16개)

| 코드 | 언어 | 문구 / 동적 패턴 |
| :--- | :--- | :--- |
| `en` | English (Original) | 기본 원본 |
| `ko` | 한국어 (Korean) | 273 / 22 |
| `ja` | 日本語 (Japanese) | 273 / 22 |
| `zh-CN` | 中文 (简体) | 273 / 22 |
| `zh-TW` | 繁體中文 (Traditional Chinese) | 273 / 22 |
| `es` | Español (Spanish) | 273 / 22 |
| `fr` | Français (French) | 273 / 22 |
| `de` | Deutsch (German) | 273 / 22 |
| `it` | Italiano (Italian) | 273 / 22 |
| `pt-BR` | Português (Brasil) | 273 / 22 |
| `ru` | Русский (Russian) | 273 / 22 |
| `vi` | Tiếng Việt (Vietnamese) | 273 / 22 |
| `th` | ไทย (Thai) | 273 / 22 |
| `id` | Bahasa Indonesia (Indonesian) | 273 / 22 |
| `tr` | Türkçe (Turkish) | 273 / 22 |
| `pl` | Polski (Polish) | 273 / 22 |

> `locales/` 폴더에 새 `<언어코드>.json` 파일을 추가하면 Antigravity 설정 화면의 언어 드롭다운에 자동으로 표시됩니다.

## 핵심 특징

- **단일 GUI 설치기 (`dist/Antigravity-LanguagePack-Setup.exe`)**: Node.js나 터미널 없이 파일 1개만 더블클릭해 설치·복구 가능 (16개 언어 전부 내장)
- **Antigravity 설정(Settings) 화면에 `언어 (Language)` 항목 자동 추가**:
  - 설치 후 Antigravity의 **Settings** 화면을 열면 현재 다크/라이트 테마에 맞춘 언어 선택 드롭다운이 나타납니다.
  - 원하는 언어를 선택하면 **앱 재시작 없이 즉시 전체 UI가 변환**됩니다.
  - 상단 메뉴바 `Language` 메뉴와 `Ctrl+Alt+L` 단축키로도 즉시 전환 가능
- **안전한 원본 백업 & 100% 복구**: 설치 시 `app.asar.langpack.bak` 자동 생성, 설치기의 **[원본으로 복구]** 버튼 한 번으로 원상 복귀
- **사용자 콘텐츠 보호**: 채팅 메시지 본문, 코드 블록(`<pre>`, `<code>`), 입력창, 터미널 영역은 번역 제외
- **미번역 자동 수집기 (Collector)**: 앱 업데이트로 새 메뉴가 생겼을 때 미번역 영문 UI만 자동 수집 → AI 일괄 번역 → 병합

## 설치 방법 (Windows 일반 사용자)

1. [Releases](https://github.com/GNh0/Antigravity-LangPack/releases) 또는 [`dist/Antigravity-LanguagePack-Setup.exe`](dist/Antigravity-LanguagePack-Setup.exe)를 다운로드해 더블클릭합니다.
2. 초기 언어를 선택하고 **[언어팩 설치 / 업데이트]** 버튼을 누릅니다. (실행 중인 Antigravity는 확인 후 자동 종료 → 적용 → 자동 재실행됩니다.)
3. Antigravity의 **Settings(설정)** 화면에 생긴 **`언어 (Language)`** 항목에서 언제든 16개 언어 중 원하는 언어로 바꿀 수 있습니다.
4. 제거하려면 같은 설치기에서 **[원본으로 복구 (제거)]** 버튼을 누르면 됩니다.

## 프로젝트 구조

```text
Antigravity-LangPack/
├── dist/
│   └── Antigravity-LanguagePack-Setup.exe   # 단일 파일 GUI 설치기 (16개 언어 내장)
├── installer/
│   ├── Program.cs                           # WinForms GUI 설치기 소스
│   ├── AsarPatcher.cs                       # 순수 C# ASAR 리더/패처
│   └── build-exe.ps1                        # .exe 빌드 스크립트
├── locales/                                 # 15개 번역 JSON + glossary.json
├── runtime/
│   ├── main-bridge.js                       # Main 프로세스 IPC + 핫리로드 + Language 메뉴
│   └── dom-engine.js                        # Preload DOM 번역 + Settings 언어 항목 주입 + Collector
├── lib/
│   ├── asar.js                              # 순수 Node.js ASAR 패처 (CLI용)
│   ├── hooks.js                             # 마커 기반 훅 삽입/제거
│   └── paths.js                             # 경로 탐지 및 설정 관리
├── tools/
│   ├── validate.js                          # 언어팩 JSON/정규식/중복 키 검증기
│   └── merge-missing.js                     # 수집된 미번역 추출/병합 도구
├── cli.js                                   # 개발자/macOS·Linux용 CLI
└── test/
    └── test-all.js                          # 자동화 테스트
```

## 번역 추가 & `.exe` 다시 빌드하기 (개발자용)

```powershell
# 1. 수집된 미번역 문구 추출 -> 번역 -> 병합
node tools/merge-missing.js export collected-todo.json
node tools/merge-missing.js apply collected-todo.json

# 2. 모든 언어팩 유효성 검사 및 자동 테스트
node tools/validate.js
node test/test-all.js

# 3. 최신 언어팩을 내장한 설치기 .exe 다시 빌드 (약 1초)
npm run build-exe
```
