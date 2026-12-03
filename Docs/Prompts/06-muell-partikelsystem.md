# Prompt 06 — Jeder Müll bekommt ein eigenes Partikelsystem (Auffindbarkeit)

> Nach Prompt 05 ausführen (beide fassen Müll-Prefabs an).

## Kontext

Lies `CLAUDE.md`, besonders „Müll übers ganze Riff + diversere Müllsorten“, „Müll-Sammelanzeige“,
„Unterwasser-Look“ (Transparente laufen nach dem `[ImageEffectOpaque]`-Pass → keine Absorption/Grading)
und den Fix „Item-Icons unlesbar klein“ (Partikel-Kinder blähten Icon-Bounds auf — `EditorIconRenderer`
filtert sie inzwischen heraus; das muss so bleiben).

**Wunsch des Nutzers:** Jeder liegende Müll soll ein eigenes Partikelsystem haben, damit man ihn besser findet,
besonders wenn er im Gras/zwischen Pflanzen liegt.

## Anforderungen

1. **Ein gemeinsamer Effekt, zur Laufzeit an jedem Müll** — nicht 30 Prefabs von Hand bestücken.
   Neue Komponente `TrashLocatorEffect` (Gameplay) auf jedem Müll-Prefab bzw. von `TrashPickupHandler`
   erzeugt (entscheide und begründe; DI-Regeln aus CLAUDE.md beachten, keine Editor-usings im Runtime-Code).
   Das Partikelsystem ist ein Kind-Objekt, das per Prefab-Referenz aus einer Config kommt (z. B. neues Feld in
   `TrashSpawnConfig` oder eigenes kleines `TrashLocatorConfig`-SO in `Core/Config`) — Fallback: per Code
   gebautes ParticleSystem, falls keine Config/kein Prefab da ist.
2. **Optik (Vorschlag, im Code tunbar):** von unten aufsteigende kleine Blasen/Glitzerpunkte + sanfter
   Puls-Schimmer am Boden, hell-türkis/weißlich, additiv, sodass er im Gras und in trübem Wasser auffällt,
   aber nicht wie ein Feuerwerk wirkt. Emission gering (≈ 3–8 Partikel/s), `simulationSpace = World`,
   Startgröße skaliert mit der Bounds-Größe des Mülls (sichtbare Mesh-Renderer, Partikel ausgenommen),
   Position = Oberkante der Mesh-Bounds. Folgt dem Müll beim Absinken.
3. **Verhalten:**
   - Läuft nur, solange der Müll im Riff liegt (`TrashPickupHandler.Active`). Beim `StartPickup` Emission
     stoppen, vorhandene Partikel ausklingen lassen, nicht mit dem Müll zur Kamera fliegen und **niemals**
     über `stopAction: Destroy` o. ä. den Müll-Root zerstören.
   - Distanz-LOD: in der Nähe (< ~6 m) dezenter, in mittlerer Distanz (bis ~40 m) deutlicher, weiter weg aus
     (Performance bei 100+ Müllteilen). Prüfung gedrosselt (nicht jedes Frame je Objekt, z. B. gestaffelt).
   - Optional: Wellness/Wasser-Klarheit berücksichtigen (in trübem Wasser etwas heller) — nur wenn einfach
     über `UnderwaterCameraEffect.CurrentLook` lesbar.
   - Kollidiert nicht mit dem bestehenden `TrashHighlight` (Hover-Gelb) — der bleibt unverändert.
4. **Icon-Render und Bounds:** Das Partikel-Kind darf weder `EditorIconRenderer`/`IconFraming`, noch
   `TrashCollectionSetup` (Größen-Normalisierung der Varianten), noch die Collider/Raycasts beim Aufheben
   beeinflussen (kein Collider, Layer „Ignore Raycast“).
5. **Editor:** `Riff → Setup Trash Collection` bzw. `Riff → Setup Trash Spawner` erweitern (oder eigenes
   `Riff → Setup Trash Locator`), das das Partikel-Prefab + Material (`Assets/Art/VFX/TrashLocator/…`,
   Built-in-Pipeline, `Particles/Standard Unlit` additiv oder `Legacy Shaders/Particles/Additive`) anlegt und
   der Config zuweist, nichts Bestehendes überschreibt. Keine SDK-Ordner anfassen.
6. **Tests:** pure-C#-Teile (LOD-Stufen, Größen-Skalierung aus Bounds) in Core auslagern und EditMode-testen.
7. **Doku:** `CLAUDE.md` neuer `[DONE, Code]`-Eintrag in Phase 2 + Architektur-Übersicht; Memory
   `architecture_refactor_state.md` und ggf. `vcontainer_bindings.md` aktualisieren.

## Fertig, wenn

- Jeder gespawnte Müll (alle Sorten aus der `TrashSpawnConfig`) zeigt den Effekt, solange er liegt; beim Aufheben
  klingt er aus.
- Kompiliert, Tests grün, Icons unverändert.
- Abschlussbericht nennt die nötigen Editor-Schritte (Menü ausführen → Szene speichern → Play-Test, Dichte/Farbe
  im Gras prüfen).
