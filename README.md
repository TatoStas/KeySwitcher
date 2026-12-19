<div align="center">

<img src="docs/poster.png" alt="KeySwitcher — EN / RU / UK / PL Auto Keyboard Switcher" width="320" />

# KeySwitcher

**Automatic Keyboard Layout Switcher for Windows 10 / 11 (x64)**  
**EN • RU • UK • PL** — *Punto Switcher alternative with Ukrainian & Polish support, transliteration, and typo autocorrection.*

[![Download Release](https://img.shields.io/badge/Download-KeySwitcher.exe%20(v1.0.1)-2563EB?style=for-the-badge)](https://github.com/TatoStas/KeySwitcher/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/TatoStas/KeySwitcher/total?style=for-the-badge&color=10B981&label=Downloads)](https://github.com/TatoStas/KeySwitcher/releases)
[![Views](https://komarev.com/ghpvc/?username=TatoStas-KeySwitcher&style=for-the-badge&color=0EA5E9&label=Views)](https://github.com/TatoStas/KeySwitcher)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64)-0284C7?style=for-the-badge)](#system-requirements)
[![Donate PayPal](https://img.shields.io/badge/☕%20Support-PayPal-B45309?style=for-the-badge)](https://www.paypal.com/ncp/payment/VJNDJ26XEQB42)

Author: **TaToStas**

</div>

---

## ⬇️ Download

Download the standalone single-file executable from [**Releases**](https://github.com/TatoStas/KeySwitcher/releases/latest) — no `.NET Runtime` installation required.

---

## ✨ Features (English)

- **4 Languages:** English (`EN`), Russian (`RU`), Ukrainian (`UK`, including *Ukrainian Enhanced*), and Polish (`PL`, including *Polski programisty*).
- **Smart Language Detection:** Embedded ~60,000-word frequency dictionaries + character trigram models for `EN / RU / UK / PL` using dynamic Windows `ToUnicodeEx` layout simulation.
- **Polish `AltGr` Instant Trigger:** Typing `Right Alt + a/c/e/l/n/o/s/x/z` (`ą, ć, ę, ł, ń, ó, ś, ź, ż`) while in `EN` or Cyrillic automatically switches to `PL` (and recognizes ASCII-folded Polish like `czesc`).
- **Latin → Cyrillic Transliteration:** Automatically converts transliterated words (`privet` → `привет`, `pryvit` → `привіт`, `dyakuyu` → `дякую`) without breaking real `EN` or `PL` words. Manual trigger via **`Ctrl + Pause`**.
- **Distance-1 Typo Autocorrection:** Fixes common single-edit typos (`helllo` → `hello`, `приевт` → `привет`, `прівіт` → `привіт`, `przerpaszam` → `przepraszam`).
- **Manual Hotkey & Undo:** Press **`Pause`** (or `Scroll Lock` / `F12` / `Right Ctrl` / double `Shift`) to convert the last word (even after Space) and cycle through layouts. Immediate **`Backspace`** reverts auto-switches and learns exceptions.
- **Privacy & Control:** Ignores password fields, supports per-process exclusions (terminals, password managers), plays subtle synthesized audio feedback, and includes a **4-language UI** (`UK / RU / PL / EN`).

---

## 🇺🇦 Українською

**KeySwitcher** — автоматичний перемикач розкладки клавіатури для Windows (аналог Punto Switcher) із повноцінною підтримкою **української**, **польської**, **російської** та **англійської** мов.

- Розрізняє схожі кириличні розкладки (`RU ↔ UK`, включно з *Ukrainian Enhanced*).
- Миттєво перемикає на польську (`PL`) при вводі через `AltGr` (`ą, ć, ę, ł, ń, ó, ś, ź, ż`) і розпізнає польські слова без діакритики (`czesc`).
- Вміє переводити трансліт у кирилицю автоматично (`pryvit → привіт`, `privet → привет`) або вручну по **`Ctrl + Pause`**.
- Виправляє друкарські помилки (`прівіт → привіт`, `приевт → привет`, `helllo → hello`).
- **`Pause`** виправляє останнє слово й перебирає мови по колу. Автозапуск увімкнено за замовчуванням.

---

## 🇷🇺 На русском

**KeySwitcher** — автономный автоматический переключатель раскладки для Windows 10/11 (аналог Punto Switcher с поддержкой украинского и польского языков).

- Словари (~60 000 слов на язык) + триграммы: точно различает `EN / RU / UK / PL` и работает с любыми вариантами системных раскладок через `ToUnicodeEx`.
- Мгновенный переход на `PL` при вводе польских букв через `AltGr`.
- Автоматический и ручной (**`Ctrl + Pause`**) транслит латиницы в кириллицу (`privet → привет`, `pryvit → привіт`).
- Автоисправление опечаток (`helllo → hello`, `приевт → привет`), звук, откат по `Backspace`, исключения процессов и паролей.

---

## 🇵🇱 Po polsku

**KeySwitcher** — automatyczny przełącznik układu klawiatury dla systemu Windows 10/11 obsługujący **EN / RU / UK / PL**.

- Natychmiastowe przełączanie na układ **Polski (programisty)** po użyciu `AltGr` (`ą, ć, ę, ł, ń, ó, ś, ź, ż`) oraz rozpoznawanie polskich słów wpisanych w innym układzie.
- Automatyczna i ręczna (**`Ctrl + Pause`**) transliteracja z łaciny na cyrylicę (`privet → привет`, `pryvit → привіт`).
- Autokorekta pojedynczych literówek (`przerpaszam → przepraszam`, `helllo → hello`).
- Klawisz **`Pause`** konwertuje ostatnie słowo i przełącza układy cyklicznie.

---

## ⌨️ Hotkeys

| Shortcut | Action |
| :--- | :--- |
| **`Pause`** *(configurable)* | Convert last word (even after Space) / cycle through installed layouts |
| **`Ctrl + Pause`** | Force transliterate last Latin word to Cyrillic (`RU` / `UK`) |
| **`Backspace`** *(right after auto-switch)* | Undo last switch/correction and add word to ignore list |

---

## 💻 System Requirements

- **OS:** Windows 10 / Windows 11 (64-bit)
- **RAM:** ~150 MB (200 MB+ recommended)
- **Disk:** ~150 MB (~70 MB single-file `KeySwitcher.exe`)
- **Layouts:** Desired keyboard layouts (`EN`, `RU`, `UK`, `PL`) enabled in Windows

---

## 🛠️ Build from Source

```powershell
# Run unit tests
dotnet test KeySwitcher.sln

# Publish self-contained single-file executable
dotnet publish src\KeySwitcher.App\KeySwitcher.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o .
```
