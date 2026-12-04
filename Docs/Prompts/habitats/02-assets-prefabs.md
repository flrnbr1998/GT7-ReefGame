# 02 — Agent B: Tier-Assets, Prefabs, Icons, Katalog

Lies zuerst `Docs/Prompts/habitats/00-overview.md` (Assets-Tabelle, Vertrag, Datei-Besitz) und `CLAUDE.md` (besonders
`Riff → Setup Decor Corals` / `DecorCoralSetup.cs` als Vorbild: Assets kopieren, Prefabs normieren, Icons rendern, Katalog
füllen; `EditorIconRenderer` + `IconFraming`; `PlayerAvatarFactory` für „Optik-Kopie ohne Skripte“). Agent A baut parallel
die Regeln; du baust nur die Assets-Pipeline.

## Aufgabe
Editor-Menü **`Riff → Setup Habitat Animals`** (`Assets/Editor/HabitatAnimalSetup.cs`), idempotent, mit klarem Log je Art.
Du kannst Unity nicht ausführen — der Code muss beim ersten Lauf des Nutzers funktionieren. Untersuche deshalb vorher die
Dateien genau: `.meta` der Modelle (ModelImporter-Einstellungen, `internalIDToNameTable`, Animations-Takes), die FBX-Header
(ASCII oder Binär; Take-/Clip-Namen per `strings`/Python), `scene.gltf` (JSON: Meshes, Animationen, Materialien, Größe), und
`Assets/Art/Animals/turtle.gltf`/`turtle Variant.prefab` als Beispiel, wie UniGLTF-Modelle im Projekt verwendet werden.

1. **Vorbereiten (einmalig, im Menü oder vorab von dir):** `myllokunmingia-fengjiaoa/source/myllokunmingia.zip` in denselben
   Ordner entpacken (Inhalt erst prüfen; Zip danach liegen lassen). Kyrillische Zeichen in `firefly-squid/textures/
   Opacityаа.png` robust behandeln (Datei per Muster finden, nicht per hartem Namen).
2. **Import-Einstellungen** je Modell per `ModelImporter`: Skalierung, Animation (Legacy oder Generic — entscheide, was mit
   den vorhandenen Bewegungsskripten am einfachsten ist), Swim-Clip auf Loop; keine Kameras/Lichter; Materialien extern.
   Modelle ohne Animation bekommen keine (Agent C wackelt sie prozedural).
3. **Materialien** (Built-in `Standard`, nach `Assets/Art/HabitatAnimals/<Species>/Materials/`): Base Color, Metallic
   (+ Roughness → Smoothness im Alpha, falls nötig per erzeugter Textur), Normal als Normal Map; **`Normal_DirectX`**
   (Hammerhai) mit invertiertem Grün-Kanal als erzeugte Kopie; Opacity/Alpha → Cutout bzw. Fade (Flossen) über eine erzeugte
   Albedo mit Alpha; Manta: Diffuse/Normal/Spec (Specular-Setup oder sinnvoll gemappt); Leuchtkalmar: Basis-Material +
   **Glow-Variante** mit `Emissive` aus `firefly-squid-glowing` (Emission an, Farbe HDR) — erkläre, ob `Sveta.fbx` dasselbe
   Mesh wie `Amime.fbx` ist und welches du für die Variante nimmst. Erzeugte Texturen nach `…/<Species>/Textures/`.
4. **Prefabs** `Assets/Art/HabitatAnimals/<Species>/<Species>.prefab` (+ `FireflySquidGlow.prefab` als `alternatePrefab`):
   reine Optik (Collider, Rigidbodies, Kameras, Lichter, Skripte entfernt), Layer „Ignore Raycast“, Kind-Modell so gedreht/
   verschoben, dass **+Z = vorne** (längste Achse, Kopfseite aus der Mesh-Geometrie oder bekannt) und der **Pivot in der
   Körpermitte** liegt, Länge auf `targetLength` normiert (`PlayerAvatarFactory.TryLocalMeshBounds`-Logik wiederverwenden,
   nicht kopieren). Animator/Animation mit dem Loop-Clip; `cullingMode` = nur sichtbar. Schatten: kleine Fische ohne
   Schattenwurf.
5. **Icons** über `EditorIconRenderer` nach `Assets/Sprites/HabitatIcons/<Species>.png` (Seitenansicht, gleiche Rahmung wie
   Deko-Icons).
6. **Katalog** `Assets/Settings/HabitatSpeciesCatalog.asset` anlegen/ergänzen (bestehende Einträge behalten ihr Tuning, nur
   Prefab/Icon nachtragen) und `GameLifetimeScope._habitatSpeciesCatalog` per `SerializedObject` zuweisen (Feld legt
   Agent A an — fehlt es beim Lauf, Warnung statt Fehler). Defaults (Länge real-ish, aber gut sichtbar):

| Art | Stil | Gruppe | Länge | homeRadius | Höhe über Grund | Tempo |
|---|---|---|---|---|---|---|
| Clownfish | Family | 3–4 | 0,25 m | 3 | 0,3–1,5 | 1,0 |
| YellowTang | School | 6–10 | 0,35 m | 8 | 0,8–4 | 1,4 |
| Bluegill | School | 8–12 | 0,3 m | 7 | 0,8–3,5 | 1,3 |
| FireflySquid | Drift | 4–6 | 0,2 m | 6 | 1–4 | 0,5 (Glow 2, Variante 50 %) |
| MantaRay | Glide | 1 | 4 m | 14 | 4–9 | 2,0 |
| Hammerhead | Patrol | 2 | 3,5 m | 22 | 2–8 | 2,5 |
| Myllokunmingia | School | 3–5 | 0,3 m | 6 | 0,5–2,5 | 0,9 |

## Nicht deine Dateien
Alles in `Assets/Scripts/` außer additiven Änderungen an `HabitatSpeciesCatalog.cs` (nennen); `GameLifetimeScope.cs` (A);
`CLAUDE.md`, Memory (D). Die Original-Ordner in `Assets/Art/Animals/` nicht umbenennen/verschieben (GUIDs), nur
Import-Einstellungen ändern.

## Abschlussbericht
Zusätzlich je Art: gefundene Clips + gewählter Clip, Vorwärtsachse/Rotation, ob Animation vorhanden, Material-Setup,
bekannte Risiken (z. B. UniGLTF-Import des Bluegill, Animations-Typ), und was der Nutzer nach dem Menü-Lauf prüfen soll.
