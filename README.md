# KH Union χ Dark Road – PC-Launcher, deutsche Übersetzung & Mods

Fanprojekt für die Offline-Version **5.0.1 WW** von *Kingdom Hearts Union χ Dark Road*.
Das Spiel läuft nativ unter Windows über [win.apk](https://github.com/israel2176/win.apk);
dieses Repository enthält nur die eigenen Teile drumherum.

> **Keine Spieldateien enthalten.** APK, OBB-Dateien, Grafiken und die Originaltexte gehören
> Square Enix / Disney und sind nicht Teil dieses Projekts. Du brauchst deine eigene Kopie des Spiels.

## Inhalt

| Ordner | Was |
|---|---|
| `Tools/Launcher` | Launcher (WinForms, .NET): Fenster/Vollbild, Auflösung, Textsprache DE/EN/JP mit japanischer Sprachausgabe, Spielstände (neu, löschen, auswählen, Import/Export), Mods. Oberfläche auf Deutsch und Englisch. |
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

Voraussetzungen: Windows 10/11 x64, .NET SDK 11, win.apk 1.1.0.

```powershell
dotnet publish Tools/Launcher -c Release -o Native/launcher
dotnet publish Tools/BgadTool -c Release -o Tools/BgadTool/bin/out
```

Die deutschen Texte werden mit `BgadTool` gegen die eigenen Spieldaten gebaut (`tr-export` → Übersetzung zusammenführen → `tr-build` → `bake`).
Das Einrichten aus der eigenen APK und den OBB-Dateien ist noch nicht automatisiert.

## Hinweise

* In den KHUX-Zwischensequenzen filtert das Spiel Umlaute heraus; dort steht deshalb „ae/oe/ue/ss“ (`Tools/uxdrama-ascii.ps1`).
* Inoffizielles Fanprojekt, keine Verbindung zu Square Enix oder Disney.
