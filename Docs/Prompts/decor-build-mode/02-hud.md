# 02 — Agent B: HUD des Deko-Bau-Modus

Lies zuerst `docs/prompts/decor-build-mode/00-overview.md` und `CLAUDE.md` (Inventar-Redesign, Schriftstil „Stencil Noir“,
`ThemeText`, `InventoryTheme`, Kompass-Leiste als Beispiel für eine View, die sich in `Awake` selbst baut; `PauseMenuView` als
Beispiel für eine Laufzeit-View mit eigenem Overlay-Canvas). Agent A baut parallel Logik + Presenter; du baust nur die View.

## Vertrag
`Assets/Scripts/Core/Interfaces/IDecorBuildHudView.cs` — implementiere ihn in `Assets/Scripts/Gameplay/DecorBuildHudView.cs`
(Platzhalter ersetzen, Klassenname bleibt; Agent A hängt die Komponente zur Laufzeit an „DecorSystem“, es gibt kein Setup-Menü dafür —
sie muss sich komplett selbst bauen). Die View ist passiv: keine Eingabe lesen, keine Services.

## Layout (angelehnt an den Referenz-Screenshot, in unserem Stil)
- **Kopf links oben:** Plakette „◇ DEKO-BAU“ (Titel-Stufe, Stencil-Gelb), darunter der Sub-Modus „Platzieren“ / „Bearbeiten“.
- **Unten links, über der Leiste:** Objekt-Leiste — links ein Kategorie-Schild („Kategorie: Weichkorallen“, Überschriften-Stufe) mit
  ↑/↓-Pfeilen, daneben gepoolte quadratische Slots wie im Sammlung-Reiter (Slot-Hintergrund, Messingrahmen, Icon, Badge mit Bestand
  „×3“; Bestand 0 = Silhouette/grau; gewählter Slot gelb umrandet und etwas größer; ‹ › am Rand, wenn mehr Stücke als Platz). Der
  gewählte Slot bleibt sichtbar (horizontal mitscrollen).
- **Unterer Balken über die ganze Breite** (dunkler Tiefsee-Verlauf, Messing-Linie oben): erste Zeile der Name des Stücks
  (Überschrift) + Detail (Caption); darunter die Tastenhinweise in 3–4 Spalten, je Hinweis Tasten-Kappe(n) (`InventoryTheme` Key-Cap-
  Sprite wie in Inventar/Karte) + Label. Reihenfolge wie übergeben; ein Hinweis mit „/“ in den Keys = mehrere Kappen.
- **Status:** mittig über dem Balken, kurz eingeblendet, Warnung in der Mangel-Farbe des Themes.
- Ein-/Ausblenden per CanvasGroup-Fade, unscaled time. Unter Dialog/Pause sortieren (Sort-Order wie andere HUD-Overlays prüfen),
  das Fadenkreuz bleibt darüber sichtbar.
- Skaliert sauber auf 16:9 und 21:9 (CanvasScaler wie die anderen Laufzeit-Views).

## Theme
Nötige Farben/Größen als neue Felder in `InventoryTheme` (`decorBuild*`, mit Initialisierern; keine Revision nötig, solange nur neue
Felder). Wiederverwende vorhandene Sprites (Slot, Rahmen, Badge, Key-Cap, Raute, Panel-Verlauf). Falls ein neues Sprite nötig ist
(z. B. Pfeil-Glyphe), über `Assets/Editor/InventoryUISprites.cs` erzeugen und im Bericht sagen, welches Menü laufen muss; im Code einen
Fallback haben, wenn das Sprite fehlt. Alle Texte über `ThemeText.Apply` (+ `ThemeText.Shadow` wo sinnvoll). Keine Unicode-Glyphen, die
der Font nicht hat (siehe `FontCharset`, Pfeile ↑↓←→ fehlen evtl. → Sprites oder „‹ ›“ nur wenn vorhanden).

## Tests
Eine kleine pure Hilfslogik für das Mitscrollen/Fenster der Slots (welche Indizes sichtbar sind, wann ‹ › zeigen) in Core mit
EditMode-Tests. Die View selbst nur per Compile-Check.

## Nicht deine Dateien
Alles aus dem Besitz von Agent A (Input, Controller, Kamera, Presenter, Core-Deko-Logik, GameLifetimeScope, Katalog), `CLAUDE.md`,
Memory. `IDecorBuildHudView.cs` nur additiv ändern und das im Bericht begründen (Agent A arbeitet gleichzeitig dagegen).
