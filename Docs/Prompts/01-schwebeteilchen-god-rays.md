# Prompt 01 — Schwebeteilchen (Marine Snow) + God Rays

> Unabhängig von den anderen Prompts. Kann parallel zu 02 laufen (andere Dateien).

## Kontext

Lies zuerst `CLAUDE.md`, Abschnitt „Unterwasser-Look“ (Phasen 1–3 sind fertig: `UnderwaterCameraEffect`,
`Assets/Shaders/Underwater/Underwater.shader`, `UnderwaterConfig` mit den Presets `WaterLook.Murky`/`Reference`,
Wellness-Kopplung über `UnderwaterConfig.ClarityFor`). Offen sind laut CLAUDE.md „Schwebstoff-Partikel (Schritt E)“
und „Phase 4 God Rays“. Diese beiden setzt du jetzt um.

Wichtige Fakten aus CLAUDE.md, die du beachten musst:
- Built-in Render Pipeline, kein URP, kein Post Processing v2.
- Der Effekt läuft als `[ImageEffectOpaque]` → **Transparente (Partikel!) bekommen weder Absorption noch Grading.**
  Die Partikel müssen ihre Distanz-Ausblendung und Wasserfarbe daher selbst mitbringen (eigener Shader oder
  Material-Parameter, gespeist aus demselben `UnderwaterConfig`), sonst leuchten sie im Nebel.
- Riff.unity hat **kein** Directional Light. Die Sonnenrichtung kommt aus `UnderwaterConfig.SunDirectionUnderwater`.
- Hauptkamera hat nur 70 m Far-Plane und hängt als Kind am Spieler (`FishPlayer`).

## Teil A — Schwebeteilchen

Ziel: feine, langsam treibende Schwebstoffe im Wasser, die Tiefe und Bewegung vermitteln, ohne zu stören.

- Ein Partikelvolumen um die Kamera (z. B. Box ~30 × 20 × 30 m), das mitwandert, **ohne** dass Partikel sichtbar
  mit der Kamera mitfahren: Simulation in World Space, Partikel, die das Volumen verlassen, werden auf der
  Gegenseite wieder eingesetzt (Wrap-around) — oder gleichwertige Lösung (z. B. GPU-Shader-Kacheln). Entscheide
  selbst, begründe kurz in CLAUDE.md.
- Zwei Größenklassen: viele winzige Punkte (Marine Snow) + wenige größere, weiche Flocken; leichtes Absinken,
  Perlin-/Strömungsdrift, langsames Taumeln. Keine harten Sprite-Kanten.
- Ausblenden nahe der Kamera (kein Partikel klebt am Bildschirm) und mit Distanz (Farbe läuft in die
  Wasser-Inscatter-Farbe, wie die Geometrie).
- Leichtes Aufleuchten, wenn ein Partikel im Sonnenlicht liegt (Lichtrichtung aus `UnderwaterConfig`).
- **Wellness-Kopplung:** Werte in `WaterLook` aufnehmen (Dichte, Größe, Farbe, Helligkeit), damit sie automatisch
  zwischen trüb und klar blenden: trübes Wasser = deutlich mehr, größer, bräunlich-grün; klares Wasser = wenige,
  feine, helle, leicht glitzernde Teilchen. `lookRevision` hochzählen und `Riff → Setup Underwater` erweitern
  (Partikelsystem anlegen/ersetzen, Material/Textur erzeugen), wie bei den Caustics.
- Mapping-Logik (Wellness → Dichte/Farbe, Wrap-around-Mathe) als pure C# in Core, mit EditMode-Tests.
- Performance: Ziel < 0,5 ms GPU auf Mittelklasse, Partikelanzahl im Config begrenzbar.

## Teil B — God Rays (erst nach Teil A)

Lichtschächte von der gedachten Wasseroberfläche, entlang der gebrochenen Sonnenrichtung.

- Im bestehenden Underwater-Pass (oder einem zusätzlichen Pass auf halber Auflösung): wenige Raymarch-Schritte
  (8–16) von der Kamera bis zur rekonstruierten Tiefe, je Schritt eine auf die Oberfläche projizierte, langsam
  wandernde Rauschmaske (gleiche Wellen wie Snell's Window / Caustics, damit alles zusammenpasst).
- Stärker nahe der Oberfläche, schwächer mit Tiefe und Distanz; in trübem Wasser kürzer und diffuser,
  in klarem Wasser länger und klarer (Werte in `WaterLook`).
- Schalter `godRaysEnabled` + Intensität im Config, abschaltbar für schwache Rechner.
- Achte auf die Kanten an Silhouetten (Tiefe auf halber Auflösung → bilateral/depth-aware upsamplen).

## Abschluss

- EditMode-Tests grün, keine neuen Compiler-Warnungen.
- `CLAUDE.md` im Unterwasser-Abschnitt aktualisieren (Schritt E + Phase 4 auf DONE, neue Klassen, Grenzen),
  Memory-Dateien laut Workflow-Regeln aktualisieren.
- Notiere, welche Menüs der Nutzer im Editor ausführen muss.
- Committe auf `refactor/vcontainer-clean-arch` mit einer `feat:`-Nachricht. Nicht pushen.
