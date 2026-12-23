# Antigravity Language Pack

**English** · [한국어](docs/README.ko.md) · [日本語](docs/README.ja.md) · [简体中文](docs/README.zh-CN.md) · [繁體中文](docs/README.zh-TW.md) · [Español](docs/README.es.md) · [Français](docs/README.fr.md) · [Deutsch](docs/README.de.md) · [Português (Brasil)](docs/README.pt-BR.md) · [Русский](docs/README.ru.md) · [Tiếng Việt](docs/README.vi.md) · [Indonesia](docs/README.id.md)

An unofficial language pack that lets you use the Google **Antigravity desktop app** for Windows in 30 languages.

![Installer](docs/installer-en.png)

## Install

1. Download `Antigravity-LanguagePack-Setup.exe` from [Releases](https://github.com/GNh0/Antigravity-LangPack/releases/latest) and run it.
2. Choose a display language and select **Install**.

The installer finds Antigravity by itself. If Antigravity is open, it asks before closing it and opens it again afterwards.

> The program is not code-signed, so Windows may show a "Windows protected your PC" message. Select **More info > Run anyway**.

## Change the language

A **Language** setting appears in **Settings > General > Application**. A change applies right away, without a restart.

![The Language setting](docs/settings.png)

## Restore the original

Run the installer again and select **Restore original**. Your conversations and settings stay as they are.

An Antigravity update can remove the language pack. Run the installer once more if that happens.

## Languages

English, 한국어, 日本語, 简体中文, 繁體中文, Français, Deutsch, Italiano, Español, Español latinoamericano, Português (Brasil), Русский, Tiếng Việt, Indonesia, ไทย, Türkçe, हिन्दी, বাংলা, Polski, Nederlands, Filipino, Українська, Melayu, Română, Svenska, සිංහල, Čeština, Suomi, O‘zbek, Қазақ тілі

## How it works

- Antigravity already contains these translations, but they are switched off. The language pack switches them on and fills in the text they leave in English.
- The Language setting follows the Application card when an app update adds or moves settings.
- Conversations, code, input fields and terminals are never translated.
- Product names and texts written for the agent, such as skill descriptions, stay in English. Plugin descriptions and a few rarely seen texts are translated into Korean only.

## Development

You need Node.js 18 or later, and the .NET SDK to build the installer.

```powershell
node tools/validate.js      # check the translations
npm test                    # run the tests
npm run build-exe           # build dist/Antigravity-LanguagePack-Setup.exe

node cli.js status
node cli.js install --lang ko
node cli.js uninstall
```

| Folder | Contents |
| --- | --- |
| `locales/` | Extra translations per language |
| `runtime/` | Code that runs inside the app: page (`page.js`), bridge (`preload.js`), tray and dialogs (`main.js`) |
| `lib/`, `cli.js` | Reading, patching and restoring the app file; command line tool |
| `installer/` | The installer (WPF, MVVM) |
| `tools/`, `test/` | Translation checks, build tools, tests |

This project is not affiliated with Google.
