# KH Union χ Dark Road – PC Launcher, Mods & German Translation

**[Deutsch weiter unten](#deutsch)**

Fan project for the offline version **5.0.1 WW** of *Kingdom Hearts Union χ Dark Road*.
The game runs natively on Windows through [win.apk](https://github.com/israel2176/win.apk) – no emulator, no browser.
This repository only contains our own parts around it: launcher, installer, tools, mods and a German translation.

> **No game files included.** The APK, OBB files, artwork and original texts belong to
> Square Enix / Disney and are not part of this project. You need your own copy of the game.

## Features

* **Installer** in the classic wizard style – point it at your game files, done.
* **Launcher** styled after the game:
  * Window (freely movable) or fullscreen, resolution up to 2560 × 1440
  * Text language **English / Deutsch / 日本語**, Japanese voice-over (with the Japanese version)
  * Save games: create, select, rename, delete, export/import
  * Change the game-file path or rebuild at any time
  * Launcher UI in English and German
* **Mods**
  * In game (F9): game speed 1×–4×
  * In the launcher, before starting: EXP/BP ×2 or ×4, one-hit kill, god mode (enemy attack 0)
  * Dark Road save mods: set values (BP, tickets, level …) and **Unlock everything** (permanent – back up your save first)
* **German translation** of menus, story (Union χ and Dark Road) and all tables, with a font that has ä/ö/ü/ß

## Installation

1. Download `KH-DarkRoad-Setup-v1.0.exe` from the [releases](../../releases) and run it.
2. Choose the folder with your game files: the APK of KHUX 5.0.1 (WW) and
   `main.76.com.square_enix.android_googleplay.khuxww.obb` / `patch.87.com.square_enix.android_googleplay.khuxww.obb`.
3. Optional: tick *"I also have the Japanese version"* and choose its folder (`khuxjp`, APK + OBB) –
   this adds Japanese voices and Japanese text.
4. Done. The installer downloads win.apk 1.1.0 from GitHub (SHA-256 checked), builds the language versions
   and sets up the launcher. Your game files are only read, never changed.

If `Win.apk-windows-x64.zip` lies next to the setup or next to your game files, the download is skipped.
Moved your game files? Launcher → tab **Game files** → "Change game files / rebuild".

Requirements: Windows 10/11 x64, about 4.5 GB free space (less if installed on the same drive as the game files).

## Repository layout

| Folder | What |
|---|---|
| `Tools/Launcher` | Launcher (WinForms, .NET). Also performs the setup – German texts, font and BgadTool are embedded. |
| `Tools/Installer` | Inno Setup script (classic wizard), own artwork (`make-images.ps1`), readme files. |
| `Tools/BgadTool` | Reads and writes the game's encrypted BGAD containers (`extract`, `bake`, translation pipeline). |
| `Tools/ArmDis` | Small ARM64 disassembler (using win.apk's LLVM) for finding addresses. |
| `Tools/Fonts` | M PLUS Rounded 1c Medium with vertical metrics matched to the original font. License: SIL OFL 1.1. |
| `Translation` | German translation (`id` + `de` only): UI, tables, Union χ story, Dark Road story, glossary. |

## Building

Requirements: .NET SDK 11, [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
.\Tools\make-release.ps1
```

Publishes the launcher as one self-contained `KH DarkRoad.exe` and builds `dist\KH-DarkRoad-Setup-v1.0.exe` from it.

## Notes

* Battle mods (EXP, one-hit kill, god mode) are built into the enemy tables at start and have not been tested in every battle.
* In the Union χ cutscenes the game drops umlauts; the German text there uses "ae/oe/ue/ss" (`Tools/uxdrama-ascii.ps1`).
* Unofficial fan project, not affiliated with Square Enix or Disney.

## License

Our code, installer, artwork and the German translation: [MIT](LICENSE).
The bundled font is under the [SIL Open Font License 1.1](Tools/Fonts/OFL.txt); win.apk keeps its own license (AGPL-3.0).
The game itself is not part of this repository.

---

## Deutsch

Fanprojekt für die Offline-Version **5.0.1 WW** von *Kingdom Hearts Union χ Dark Road*.
Das Spiel läuft nativ unter Windows über [win.apk](https://github.com/israel2176/win.apk).
Dieses Repository enthält nur die eigenen Teile: Launcher, Installer, Werkzeuge, Mods und die deutsche Übersetzung.

> **Keine Spieldateien enthalten.** APK, OBB-Dateien, Grafiken und Originaltexte gehören Square Enix / Disney.
> Du brauchst deine eigene Kopie des Spiels.

**Installation**

1. `KH-DarkRoad-Setup-v1.0.exe` aus den [Releases](../../releases) herunterladen und starten.
2. Den Ordner mit deinen Spieldateien wählen: APK von KHUX 5.0.1 (WW) sowie `main.76.…khuxww.obb` und `patch.87.…khuxww.obb`.
3. Optional den Haken *„Ich habe auch die japanische Version“* setzen und deren Ordner wählen – für japanische Stimmen und Text.
4. Fertig. Der Installer lädt win.apk, baut Deutsch und Englisch und richtet den Launcher ein. Deine Dateien werden nur gelesen.

**Im Launcher:** Fenster oder Vollbild, Auflösung, Textsprache Deutsch/English/日本語, Spielstände verwalten,
Mods (Spielgeschwindigkeit per F9, EXP/BP ×2/×4, 1-Hit-Kill, God-Modus, Spielstand-Werte, „Alles freischalten“ – endgültig!)
und den Pfad zu den Spieldaten ändern.

**Hinweis:** In den Union-χ-Zwischensequenzen zeigt das Spiel keine Umlaute an, dort steht „ae/oe/ue/ss“.
