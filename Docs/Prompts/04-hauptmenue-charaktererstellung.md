# Prompt 04 — Hauptmenü, Spielstand-Auswahl + Charaktererstellung (UI)

> Läuft **nach** Prompt 03 (nutzt `ISaveGameService`, `PlayerAnimal`, die Tier-Preview und den Szenenfluss).
> Schöner wird es, wenn Prompt 01 (Schwebeteilchen/God Rays) schon fertig ist — das Menü nutzt den Unterwasser-Look.

## Referenzen

Zwei Referenzbilder liegen in `docs/prompts/references/` — **ansehen (Read-Tool), bevor du baust**:

1. `main_menu_reference.png` — Hauptmenü im Stil eines düsteren Fantasy-Remakes: Vollbild-3D-Szene als
   Hintergrund (Blick durch ein Gitter in eine sonnige Schlucht, starke Licht/Schatten-Kontraste), links ein
   verwitterter Titel-Schriftzug mit Untertitel zwischen Ornamentlinien, darunter eine schlichte, kleine
   Textliste in Großbuchstaben (CONTINUE, NEW GAME, LOAD GAME, SETTINGS, Abstand, QUIT). Keine Buttons mit
   Rahmen, keine Panels — nur Text auf Szene, starke dunkle Vignette, Schwarz-Letterbox rundherum.
2. `character_creation_reference.png` — Charaktererstellung im Stil eines Action-RPGs: links ein schmales,
   dunkles, halbtransparentes Panel mit Zierrahmen; oben Überschrift groß + Untertitel („CHARACTER CREATION“);
   Kategorie-Reiter („BASE“) mit Schulter-Tasten-Hinweis; Zeilen untereinander, je Zeile Label oben links in
   kleinen Großbuchstaben und Wert rechtsbündig darunter, manche mit dünnem Slider + Marker, die gewählte Zeile
   hell umrandet mit leichtem Glow; rechts groß der Charakter vor dunklem Nachthimmel auf Felsboden;
   unten mittig eine kleine Pille „Additional Settings“; ganz unten eine Tastenleiste mit Glyphen
   (Cursor, Change, Zoom, Camera Rotation, Change Action, Back).

Übersetze den Stil in die Unterwasser-Welt des Spiels: statt Fels/Nacht → Riff/Tiefsee, statt Holz/Gold →
Messing/Perlmutt aus `InventoryTheme`. Alles deutsch. Keine Logos/Namen der Referenzspiele übernehmen.

## Teil A — Hauptmenü (`MainMenu.unity`)

- Hintergrund: echte 3D-Unterwasserszene (kleiner, schön gesetzter Riff-Ausschnitt aus vorhandenen
  Korallen-/Fels-/Tier-Prefabs, oder ein Blick in die Riff-Szene — entscheide, was wartbarer ist), Kamera mit
  sehr langsamem Drift, `UnderwaterCameraEffect` im **klaren** Preset, Caustics, God Rays/Schwebeteilchen falls
  vorhanden, ein, zwei Fischschwärme (`FlockManager`). Starke Vignette, Letterbox.
- Links: Titel „RIFF“ (oder vom Nutzer gewünschter Titel — offen lassen, im Theme konfigurierbar) als
  verwitterter Messing-Schriftzug, Untertitel zwischen Rauten-Ornamenten (`InventoryTheme.diamondOrnament`).
- Darunter Textliste: **Fortsetzen** (nur wenn ein Spielstand existiert, lädt den zuletzt gespielten),
  **Neues Spiel**, **Laden**, **Einstellungen**, Abstand, **Beenden**. Hover/Auswahl: Text heller + warmes
  Leuchten + kleine Raute davor, sanfte Fades (unscaled time). Tastatur (W/S, Enter, Esc) und Maus.
- **Laden:** Liste der Spielstände als schlichte Zeilen/Karten: Tier-Portrait, Name, Riff-Zustand (ReefState-Wort
  + Wellness-Balken), Spielzeit, zuletzt gespielt. Löschen mit Bestätigung. Beschädigte Slots markiert.
- **Einstellungen:** minimal (Lautstärke Master/Musik, Vollbild, Maus-Empfindlichkeit, falls existiert) — oder
  sauberer Platzhalter, wenn das den Rahmen sprengt. Werte in `PlayerPrefs` (keine Spielstand-Daten).
- **Beenden** mit kurzer Bestätigung.

## Teil B — Charaktererstellung („Neues Spiel“)

- Layout wie Referenz 2: oben links Überschrift „ERSCHEINUNG“ + Untertitel „CHARAKTERERSTELLUNG“; linkes Panel
  (dunkler Tiefsee-Verlauf, Messingrahmen mit Nieten aus den vorhandenen Inventar-Sprites oder neu per
  `Riff → Generate Inventory UI Sprites`), Reiter „BASIS“ mit Q/E-Hinweis.
- Zeilen: **Name** (Textfeld, Pflicht, max. 20 Zeichen), **Tier** (←/→ wechselt, Wert rechtsbündig), und nur wenn
  günstig umsetzbar: **Farbton** (Slider) / **Größe** (Slider) — als reine Optik am Spieler-Modell. Gewählte Zeile
  hell umrandet mit Glow.
- Rechts: großes Preview des gewählten Tieres (Komponente aus Prompt 03) auf Sand/Fels mit Korallen im
  Hintergrund, Unterwasserlicht + Caustics, Idle-Animation, drehen per Ziehen oder A/D, zoomen per Mausrad.
- Unten mittig eine Pille „Weitere Einstellungen“ (darf vorerst nur ein Platzhalter sein), unten eine
  Tastenleiste im Stil der vorhandenen Key-Caps: „↑↓ Auswahl · ←→ Ändern · Mausrad Zoom · Ziehen Drehen ·
  Enter Ins Riff · Esc Zurück“.
- „Ins Riff“: legt über `ISaveGameService.Create` den Slot an und lädt `Riff.unity`. Sind alle Slots voll →
  Hinweis statt Absturz.
- Kurzer Übergang (Fade zu Schwarz, Blasen, unscaled) beim Szenenwechsel, ggf. Ladebalken bei Async-Load.

## Technik

- Passive Views + pure-C#-Presenter wie im restlichen Projekt (`DialogPanel`/`DialogPresenter`-Muster),
  Presenter EditMode-getestet (Navigation, Fortsetzen nur mit Slot, Validierung Name, volle Slots).
- Eingabe über `IInputService` (ggf. erweitern) bzw. uGUI-Events für Maus — keine verstreuten `Input.GetKey`.
- Farben/Größen/Fonts in `InventoryTheme` (oder eigenem `MenuTheme`, falls sauberer).
- **Font:** Im Projekt gibt es nur LiberationSans SDF. Eine Serifen-/Zierschrift (z. B. eine OFL-lizenzierte
  Google-Font) würde dem Referenz-Look viel näher kommen — **nicht selbst herunterladen**, sondern am Ende dem
  Nutzer einen Vorschlag machen; bis dahin LiberationSans mit Sperrung, Großbuchstaben und Underlay.
- Editor-Menü `Riff → Setup Main Menu` baut Szene + UI reproduzierbar auf (wie die anderen Setup-Menüs) und
  trägt beide Szenen in die Build Settings ein (MainMenu zuerst).

## Abschluss

- Tests grün, `CLAUDE.md` (Szenen-Tabelle, PC-Eingabe-Tabelle, neue Klassen, Editor-Reihenfolge) + Memory
  aktualisieren. Committen (`feat:`), nicht pushen. Editor-Schritte + offene Design-Fragen (Titel, Font) auflisten.
