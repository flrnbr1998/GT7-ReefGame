# 9 — Baumkoralle wird Tischkoralle

## Ausgangslage
`TreeCoralGrowth : CoralGrowthBase` (L-System, `isTreeCoral`, `branchObject`) auf `TreeCoralObject.prefab`; Anzeigename „Baumkoralle“ an 13 Stellen (Code + Assets + Tests).

## Änderungen
- Umbenannt (`git mv` samt `.meta`, GUID `b619550a…` bleibt): `Gameplay/TreeCoralGrowth.cs` → `TableCoralGrowth.cs` (`TableCoralGrowth : ProceduralCoralGrowth`, 20 s, Farben beige / türkis / orange-braun, `OnStarted` setzt Farbe).
- `Gameplay/ProceduralCoralGrowth.cs`: additiv `protected readonly List<Vector2> Uvs` (vor jedem `BuildMesh` geleert, `SetUVs` nur bei `Uvs.Count == Vertices.Count`; andere Korallen unverändert).
- Neu Core: `TableCoralShape.cs`, `TableCoralLayout.cs` (`CoralTable`, `TableCoralLayoutResult`, `Generate`, `OutlineRadius`), `TableCoralMesh.cs` (Build mit UVs).
- Neu: `Assets/Shaders/Corals/TableCoral.shader` (`Riff/Table Coral`), `Assets/Editor/TableCoralSetup.cs` (Menü **Riff → Setup Table Coral**), `ProceduralCoralPreview.WriteMesh` hat optionalen `uvs`-Parameter.
- Umbenennung „Baumkoralle“ → „Tischkoralle“: `CoralType.cs`, `CoralCatalogSetup.cs`, `StoryQuestContent.cs` (inkl. neuer Quest-Text „Pflanze 3 Tischkorallen – in ihrem Schatten ruhen Jungfische.“), `ReefTradeSetup.cs` (Tagline), Assets `CoralCatalog.asset`, `ReefTrade_Blau.asset`, `Turtle_01_Straws`, `Turtle_02_TreeCorals` (gleicher Text wie Code, `\u2013`-Escape, einzeilig), `Manta_02_Garden`; Tests `CollectionPresenterTests`, `NotificationPresenterTests`. `grep -rni baumkoralle Assets (*.cs, *.asset, ohne ThirdParty)` = 0 Treffer. `CoralType.TreeCoral`, Dateinamen, Prefab-Name, questIds unberührt.
- Neu `Assets/Tests/EditMode/TableCoralTests.cs` (10 Tests, inkl. Namens-Test).

## Tests / Compile
- Unter Unity-Mono (csc aus DotNetSdkRoslyn + mono.exe, Reflection-Runner): `TableCoralTests` 10/10; Regression `WildCoralTests` 9/9, `BubbleCoralTests` 8/8, `StaghornCoralTests` 6/6 (inkl. Winding, Größe über 50 Seeds). Messung über 200 Seeds: Höhe 2,17–3,61 m, Breite max. 5,07 m, max. 8273 Vertices.
- Compile fehlerfrei: Core-Teilmenge, Gameplay-Teilmenge (CoralGrowthBase + alle Wachstumsklassen + `TableCoralGrowth`), Editor (`TableCoralSetup`, `ProceduralCoralPreview`).
- Nicht ausgeführt: `CollectionPresenterTests`/`NotificationPresenterTests`/`StoryQuestContentTests` (nur Strings geändert; `CollectionPresenter` liegt in Gameplay, nicht einzeln kompiliert), Shader nicht kompiliert (kein Unity-Editor), kein Gesamt-Compile aller Assemblies (vorbestehende Fremdfehler wie `Assets/VRM/Editor`/`StoryChainFlowTests` nicht geprüft).

## Abweichungen
1. Platte i liegt auf `StielEnde.y + (i+1) × Abstand` (kumulativ, die erste Platte also einen Abstand über dem Stiel-Ende statt exakt darauf). Grund: mit `i × Abstand` ergäbe sich bei 3 Platten nur ~1,6 m Höhe, der Test verlangt ≥ 1,8 m. Plattenmitten steigen weiter streng.
2. UV `u` = Winkel × **Plattenradius am Rand** (nicht lokaler Radius), damit die Aststreifen radial laufen statt Spiralen; `v` = Abstand zur Mitte in m. Die Naht hat ein Duplikat-Vertex (m+1 pro Ring), damit `u` nicht rückspringt.
3. Rauschen (`noiseAmplitude`) wirkt additiv in m (±4 cm × Skalierung) auf die Höhe, nicht als Faktor auf die absolute y-Koordinate (würde hohe Platten verschieben). Oben/unten derselbe Wert, Dicke bleibt konstant.
4. Rand-Ästchen: gleichmäßig nach **Bogenlänge** des Umrisses verteilt (Phase + Länge + Seitenknick aus Hash von `FringeSeed`), Anzahl fix nach der vollen Größe, damit sie beim Wachsen nicht springen.
5. Ring 0 der Platte besteht aus m+1 deckungsgleichen Vertices (statt Fächer mit eigenem Mittelpunkt), dadurch einige degenerierte Dreiecke; Normale dort immer nach oben/unten.
6. Prefab-Feld `branchObject` bleibt als verwaiste Serialisierung bis zum nächsten Speichern durch Setup Table Coral.

## Editor-Reihenfolge
**Setup Table Coral** → **Setup Coral Catalog** (Icon + Name „Tischkoralle“) → Szene speichern. Setup Reef Trade nicht nötig (Asset per Text geändert); optional **Create Example Dialogs** (meldet keine Abweichung, Texte identisch).

## Offen / Play-Test
Plattengröße und Staffelung (Treppen-Look), Rand-Fransen (Dichte/Länge), Streifen/Spitzen nah und fern (Fade), Unterseite im trüben Wasser, Wachstum (Stiel → Platte für Platte, 20 s), BoxCollider bei breiten Platten (Bounds der Preview, Seed 1234, Seeds anderer Korallen können abweichen), Form nach dem Laden, Bleichen/Recolor über `_Color`, Shader-Compile in Unity.
