# Prompt 07 — Müll-Locator-Partikel größer, auch an kleinem Müll gut sichtbar

> Baut auf Prompt 06 auf (`TrashLocatorEffect`, `TrashLocatorMath`, `TrashLocatorConfig`, `Riff → Setup Trash Locator`).

## Kontext

Lies `CLAUDE.md` (Eintrag „Müll-Locator-Partikel“) und die drei Klassen oben.

**Play-Test des Nutzers:** Am Fass (≈ 1 m) sieht man den Effekt gerade so. An kleinem Müll (Becher, Strohhalm,
„random“, Größe ≈ 0,1–0,3 m) ist er zu klein, um ihn im Seegras zu sehen — und gerade dort soll er helfen.

**Ursache im Code:** `TrashLocatorMath.SizeScale` skaliert linear mit der größten Bounds-Seite relativ zu
`referenceSize` (1 m) und klemmt auf `minSizeScale` 0,4 — ein 0,2-m-Strohhalm bekommt also nur 40 % der ohnehin
kleinen Startgröße (`BuildDefault`: Glitzer 0,07–0,16 m, Kugel-Radius 0,35 m, Boden-Glow 1,2 m). Der Effekt
schrumpft genau dort, wo er am wichtigsten ist.

## Aufgabe

1. **Größe von der Objektgröße entkoppeln:** Der Effekt soll eine sichtbare **Mindestgröße** haben, unabhängig
   davon, wie klein der Müll ist. Vorschlag: Skalierung sublinear (z. B. `sqrt`) und `minSizeScale` ≈ 1,0, sodass
   kleiner Müll dieselbe Effektgröße wie ein 1-m-Objekt bekommt und großer Müll nur moderat größer wird
   (`maxSizeScale` ≈ 2). Entscheide selbst, begründe kurz.
2. **Grundgröße anheben** (in `BuildDefault` **und** als Werte des Prefabs/der Config, die `Setup Trash Locator`
   erzeugt): Glitzerpunkte etwa doppelt so groß (≈ 0,15–0,3 m), Aufstiegshöhe/Lebensdauer so, dass die Säule über
   Seegras (≈ 0,5–1 m hoch) hinausreicht, Boden-Glow etwas größer und heller. Emission leicht erhöhen
   (≈ 8–10/s in Mid), nicht in ein Feuerwerk kippen.
3. **Mittlere Distanz:** `midSizeBoost` so wählen, dass der Effekt bei 15–40 m noch einige Pixel groß ist
   (Partikel dürfen mit der Distanz nicht unter ~2–3 px fallen — ggf. `ParticleSystemRenderer.minParticleSize`
   nutzen).
4. **Bestehende Assets:** `Riff → Setup Trash Locator` überschreibt bisher nichts. Wenn der Nutzer das Menü schon
   ausgeführt hat, liegen alte Werte in `Assets/Settings/TrashLocatorConfig.asset` und dem Locator-Prefab. Sorge
   dafür, dass die neuen Defaults ankommen — z. B. Revisionsfeld in der Config wie `UnderwaterConfig.lookRevision`
   (ältere Revision → Größen-Felder auf neue Defaults, übriges Tuning bleibt) und Prefab neu aus `BuildDefault`
   erzeugen, wenn es unverändert vom Generator stammt. Nichts still verwerfen, was der Nutzer offensichtlich
   getunt hat; im Zweifel per Log melden.
5. **Tests:** `TrashLocatorMathTests` an die neue Größenformel anpassen bzw. ergänzen (kleiner Müll bekommt
   mindestens die Mindestgröße, großer bleibt unter dem Maximum, monoton steigend).
6. **Doku:** `CLAUDE.md`-Eintrag „Müll-Locator-Partikel“ aktualisieren (neue Formel, Defaults, Revision);
   Memory nur, falls neue Klassen/Bindings dazukommen.

## Regeln

Coding-Regeln aus `CLAUDE.md`. Kein Unity-Editor verfügbar: per Grep alle Referenzen prüfen, Szenen/Prefabs nicht
per Text umbauen, stattdessen das Editor-Menü anpassen. Nichts committen, keinen Branch wechseln,
uncommittete Änderungen des Nutzers nicht anfassen.

## Fertig, wenn

- Becher/Strohhalm/random zeigen einen Effekt mindestens so groß wie heute am Fass, über Seegras hinaus sichtbar.
- Kompiliert, Tests angepasst.
- Abschlussbericht: neue Werte, Formel, was der Nutzer im Editor tun muss (Menü erneut ausführen → Szene speichern
  → Play-Test im Seegras bei 5 / 15 / 35 m).
