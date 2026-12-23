# Antigravity 언어팩

[English](../README.md) · **한국어** · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · [繁體中文](README.zh-TW.md) · [Español](README.es.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Português (Brasil)](README.pt-BR.md) · [Русский](README.ru.md) · [Tiếng Việt](README.vi.md) · [Indonesia](README.id.md)

Windows용 Google **Antigravity 데스크톱 앱**을 30개 언어로 쓸 수 있게 해 주는 비공식 언어팩입니다.

![설치 화면](installer.png)

## 설치

1. [Releases](https://github.com/GNh0/Antigravity-LangPack/releases/latest)에서 `Antigravity-LanguagePack-Setup.exe`를 받아 실행합니다.
2. 표시 언어를 고르고 **설치**를 누릅니다.

Antigravity가 설치된 폴더는 자동으로 찾습니다. Antigravity가 켜져 있으면 닫아도 되는지 먼저 묻고, 끝나면 다시 엽니다.

> 코드 서명이 없는 프로그램이라 Windows가 "PC 보호" 창을 띄울 수 있습니다. **추가 정보 > 실행**을 누르면 됩니다.

## 언어 바꾸기

**설정 > 일반 > 애플리케이션**에 **언어** 항목이 생깁니다. 바꾸면 앱을 다시 켜지 않아도 바로 적용됩니다.

![설정 화면의 언어 항목](settings.png)

## 원본으로 되돌리기

설치 프로그램을 다시 실행해 **원본으로 복구**를 누르세요. 대화와 설정은 그대로입니다.

Antigravity가 업데이트되면 언어팩이 사라질 수 있습니다. 그때는 설치 프로그램을 한 번 더 실행하세요.

## 지원 언어

English, 한국어, 日本語, 简体中文, 繁體中文, Français, Deutsch, Italiano, Español, Español latinoamericano, Português (Brasil), Русский, Tiếng Việt, Indonesia, ไทย, Türkçe, हिन्दी, বাংলা, Polski, Nederlands, Filipino, Українська, Melayu, Română, Svenska, සිංහල, Čeština, Suomi, O‘zbek, Қазақ тілі

## 어떻게 동작하나요

- Antigravity 안에는 이 번역들이 이미 들어 있지만 꺼져 있습니다. 언어팩은 이 기능을 켜고, 영어로 남아 있는 문구를 채웁니다.
- 앱이 업데이트되어 설정이 추가되거나 위치가 바뀌어도 언어 항목은 애플리케이션 카드를 따라갑니다.
- 대화, 코드, 입력란, 터미널은 번역하지 않습니다.
- 제품 이름과 스킬 설명처럼 에이전트가 읽는 글은 영어 그대로 둡니다. 플러그인 설명과 드물게 보이는 일부 문구는 한국어만 번역되어 있습니다.

## 개발

Node.js 18 이상이 필요합니다. 설치 프로그램 빌드에는 .NET SDK도 필요합니다.

```powershell
node tools/validate.js      # 번역 파일 검사
npm test                    # 자동 테스트
npm run build-exe           # dist/Antigravity-LanguagePack-Setup.exe 빌드

node cli.js status
node cli.js install --lang ko
node cli.js uninstall
```

| 폴더 | 내용 |
| --- | --- |
| `locales/` | 언어별 추가 번역 |
| `runtime/` | 앱 안에서 도는 코드: 화면(`page.js`), 연결(`preload.js`), 트레이와 대화상자(`main.js`) |
| `lib/`, `cli.js` | 앱 파일 읽기·수정·복구, 명령줄 도구 |
| `installer/` | 설치 프로그램 (WPF, MVVM) |
| `tools/`, `test/` | 번역 검사, 빌드 도구, 자동 테스트 |

이 프로젝트는 Google과 관련이 없습니다.
