# Aufgabe 1: Tier-Vorschauen (Bewohner-Icons) werden nicht gerendert
Bericht: `.claude/agent-reports/1_habitat_icons.md`. Zuerst `_common.md` lesen.

Symptom: Inventar → Sammlung → Kategorie „Bewohner“: alle Slots leer (nur Rahmen + Anzahl-Badge), Tooltip funktioniert („Gelber Doktorfisch · 1× eingezogen“). Auch das Kategorie-Icon „Bewohner“ (nutzt das Clownfisch-Icon) ist leer.

Bereits belegt (nicht erneut untersuchen):
- `Assets/Sprites/HabitatIcons/*.png` (7 Stück, je 1225 Byte, 256²) sind VOLLSTÄNDIG transparent (Alpha überall 0). `HabitatSpeciesCatalog.asset` referenziert sie korrekt. Das Problem ist also das Rendern, nicht die UI.
- Erzeugt werden sie in `Assets/Editor/HabitatAnimalSetup.cs` (`LoadOrRenderIcon`, ~Z. 863) über `EditorIconRenderer.RenderToSprite(prefab, path, IconResolution, spec.iconView)`. `LoadOrRenderIcon` behält eine vorhandene Datei → kaputte Icons werden nie neu gerendert.
- Die Tier-Materialien nutzen den eigenen Shader `Assets/Shaders/HabitatAnimals/HabitatAnimal.shader` (Cull Off, Alpha-Test); die Modelle sind FBX mit SkinnedMeshRenderer + Legacy-Animation. Müll/Korallen-Icons über denselben Renderer funktionieren.

Vorgehen:
1. Finde die echte Ursache in `EditorIconRenderer` (Editor-Ordner; per Grep finden) im Zusammenspiel mit diesen Prefabs. Kandidaten, gezielt prüfen: (a) der Shader schreibt Alpha 0 / `ColorMask RGB` / Alpha aus Textur-Alpha, das bei den Diffuse-Texturen 0 ist → der Renderer liest Alpha als Maske; (b) SkinnedMeshRenderer: `sharedMesh`-Vertices vs. Bounds/`localBounds`, Renderer im inaktiven Halter / `updateWhenOffscreen`, Bones-Skalierung (FBX in cm → Mesh winzig/riesig) → Kamera rahmt daneben; (c) Filterregel „nur aktive Mesh-/SkinnedMeshRenderer mit Vertices“ schließt die Tiere aus; (d) Layer/Culling-Mask der Icon-Kamera; (e) `IconFraming`-Zuschnitt verwirft alles bei Alpha 0.
2. Behebe es an der Ursache, ohne die funktionierenden Müll/Korallen-Icons zu verändern (z. B. bei Bedarf Alpha im Icon aus der Abdeckung statt aus dem Shader-Alpha rekonstruieren, oder für den Icon-Render ein Ersatzmaterial; begründen).
3. `HabitatAnimalSetup.LoadOrRenderIcon`: ein vorhandenes, komplett transparentes Icon gilt als kaputt und wird neu gerendert (Prüfung pure, z. B. kleine Core-Hilfsfunktion „ist leer“ auf Alpha-Werten, mit Test). Bewusst gesetzte Icons sonst nie überschreiben. Danach muss `entry.icon` auf das neue Sprite zeigen (GUID bleibt bei gleichem Pfad gleich – prüfen).
4. Falls der Renderer nach dem Rendern ein leeres Bild bekommt: Warnung im Report-Log von `Setup Habitat Animals` („Icon leer: <Art>“) statt stiller Ablage.
5. Tests: Hilfsfunktion „leer“ + ggf. `IconFraming` mit Alpha-0-Eingabe.
Nutzer-Schritt im Bericht: `Riff → Setup Habitat Animals` erneut, danach `Riff → Setup Inventory Panel` (falls das Kategorie-Icon beim Bau gesetzt wird – prüfen und angeben).
