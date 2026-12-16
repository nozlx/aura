# Aura

Passt deinen ganzen Desktop an deinen Hintergrund an. Aura holt sich die stärksten Farben aus deinem Hintergrundbild und räumt deine Symbole so hin, dass sie das Motiv nicht verdecken.

## Was Aura macht

- **Farben:** Taskleiste und Windows-Farbe passen zum Bild.
- **Symbole aus dem Weg:** Sie wandern an ruhige Stellen am Rand.
- **Symbole als Form:** Stern, Kreis, Herz, Blitz oder Rahmen. Du ziehst die Form in der Vorschau, wohin du willst, und stellst die Größe ein. Was nicht in die Form passt, kommt ordentlich an den Rand.
- **Fertige Packs:** Dein Bild, Doom, Silver Surfer, Blutmond, Synthwave, Goldrausch, Kirschblüte und Tiefsee.
- **Alles wie vorher:** Ein Knopf stellt Symbole, Windows-Farbe und Taskleiste wieder zurück.

In der Vorschau siehst du vorher genau, wo jedes Symbol landet.

## Starten

Du brauchst Windows 11.

1. Klick auf **Code** und dann auf **Download ZIP** und entpacke die Datei.
2. Doppelklick auf `build.bat`. Das baut `Aura.exe`.
3. Doppelklick auf `Aura.exe`, Pack aussuchen, **Anwenden**.

Für die leuchtende Taskleiste brauchst du zusätzlich [Nova Taskbar](https://github.com/nozlx/nova-taskbar). Starte sie einfach vorher. Ohne sie ändert Aura nur Symbole und Windows-Farbe.

## Gut zu wissen

- Symbole werden nur verschoben. Aura bewegt, löscht oder öffnet keine deiner Dateien.
- Den Zustand vor dem ersten Anwenden merkt sich Aura in `Vorher.txt` neben der EXE. Lösch die Datei nicht, sonst geht „Alles wie vorher“ nicht mehr.
- Aura schaltet „Symbole automatisch anordnen“ und „Am Raster ausrichten“ aus, sonst hält keine Form. Beim Zurücksetzen wird beides wieder wie vorher.
- Es geht nicht ins Internet und braucht keine Admin-Rechte.
- Die Packs sind nur Farben und Formen, es sind keine Bilder dabei.
- Der Code steht in [Aura.cs](Aura.cs), [Desktop.cs](Desktop.cs) und [Shapes.cs](Shapes.cs).
