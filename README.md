# KH Union χ Dark Road – PC-Launcher, deutsche Übersetzung & Mods

Fanprojekt für die Offline-Version **5.0.1 WW** von *Kingdom Hearts Union χ Dark Road*.
Das Spiel läuft nativ unter Windows über [win.apk](https://github.com/israel2176/win.apk);
dieses Repository enthält nur die eigenen Teile drumherum.

> **Keine Spieldateien enthalten.** APK, OBB-Dateien, Grafiken und die Originaltexte gehören
> Square Enix / Disney und sind nicht Teil dieses Projekts. Du brauchst deine eigene Kopie des Spiels.

## Installation

1. `KH-DarkRoad-Setup-v1.0.exe` aus den Releases herunterladen und starten.
2. Den Ordner mit deinen Spieldateien angeben: die APK von KHUX 5.0.1 (WW) und
   `main.76.com.square_enix.android_googleplay.khuxww.obb` / `patch.87.com.square_enix.android_googleplay.khuxww.obb`.
3. Optional die japanische Version (`khuxjp`, APK + OBB) angeben – daraus kommen japanische Stimmen und japanischer Text.
4. Fertig. Der Installer lädt win.apk 1.1.0 von GitHub (SHA-256 geprüft), baut deutsche und englische Version
   und richtet den Launcher ein. Deine Spieldateien werden nur gelesen.

Liegt `Win.apk-windows-x64.zip` neben dem Setup oder bei den Spieldateien, entfällt der Download.
Wenn du die Spieldateien später verschiebst: Launcher → Reiter **Spieldaten** → „Spieldaten ändern / neu einrichten“.

## Inhalt

| Ordner | Was |
|---|---|
| `Tools/Launcher` | Launcher (WinForms, .NET) im Stil des Spiels: Fenster/Vollbild, Auflösung, Textsprache DE/EN/JP, Spielstände (neu, löschen, auswählen, Import/Export), Mods, Spieldaten-Pfad. Oberfläche auf Deutsch und Englisch. Enthält die Einrichtung (deutsche Texte, Schrift und BgadTool sind eingebettet). |
| `Tools/Installer` | Inno-Setup-Skript im klassischen Assistenten-Stil, eigene Grafiken (`make-images.ps1`), Liesmich. |
| `Tools/BgadTool` | Liest und schreibt die verschlüsselten BGAD-Container des Spiels (`extract`, `bake`, Übersetzungs-Pipeline). |
| `Tools/ArmDis` | Kleiner ARM64-Disassembler (über das LLVM von win.apk) zum Finden von Adressen. |
| `Tools/Fonts` | M PLUS Rounded 1c Medium mit an die Originalschrift angepassten Höhenwerten (für ä/ö/ü/ß). Lizenz: SIL OFL 1.1. |
| `Translation` | Deutsche Übersetzung (nur `id` + `de`), aufgeteilt in UI, Tabellen, UX-Story und DR-Story, dazu das Glossar. |

## Mods

* **Im Spiel (F9):** Spielgeschwindigkeit 1×–4×.
* **Im Launcher (vor dem Start):**
  * EXP/BP ×2 oder ×4, 1-Hit-Kill, God-Modus (Gegner-Angriff 0) – werden beim Start in die Gegner-Tabellen gebaut.
  * Spielstand-Mods für Dark Road: Werte setzen (BP, Tickets, Level …) und **Alles freischalten** (endgültig, vorher Spielstand sichern).

## Bauen

Voraussetzungen: Windows 10/11 x64, .NET SDK 11, [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
.\Tools\make-release.ps1
```

Das veröffentlicht den Launcher als eine eigenständige `KH DarkRoad.exe` und baut daraus `dist\KH-DarkRoad-Setup-v1.0.exe`.

## Hinweise

* In den KHUX-Zwischensequenzen filtert das Spiel Umlaute heraus; dort steht deshalb „ae/oe/ue/ss“ (`Tools/uxdrama-ascii.ps1`).
* Inoffizielles Fanprojekt, keine Verbindung zu Square Enix oder Disney.
