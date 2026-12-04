# 10 — Oberflächen-Texturen (Relief + Muster) für Geweih- und Wildkoralle

Bericht nach `.claude/agent-reports/10_coral_surface_textures.md`.
Zuerst `.claude/skills/delegate/agent-rules.md` lesen, dann in `CLAUDE.md` per Grep: „Wildkoralle als Stylophora“, „Geweihkoralle als Acropora“. Danach **vollständig lesen**: `Assets/Shaders/Corals/StaghornCoral.shader`, `WildCoral.shader`; `Assets/Scripts/Gameplay/ProceduralCoralGrowth.cs`; `Assets/Scripts/Core/ProceduralCoralMath.cs`; `Assets/Editor/ProceduralCoralPreview.cs`, `WildCoralSetup.cs`, `StaghornCoralSetup.cs`; Tests `WildCoralTests.cs`, `StaghornCoralTests.cs`, `ProceduralCoralMathTests.cs`.

## Soll
Geweihkoralle und Wildkoralle bekommen echtes **Oberflächen-Relief** (Normal-Map) und ein **Helligkeitsmuster** aus den vorhandenen Textur-Atlanten der Custom-Modelle — über den bestehenden prozeduralen Farben. Farbvarianten, Wild-Polypen, Geweih-Koralliten und -Spitzen, Bleichen/Recolor (`_Color` & Co.) funktionieren unverändert. Ohne zugewiesene Texturen sieht alles **exakt wie bisher** aus.
- Geweih ← `Korallen_Element_closed` (weiche Beulen, Leopardenflecken).
- Wild ← `Korallen_Element_hohl` (feine Körnung).

## Bereits belegt
- Quellen (1024², PNG, **gebackene UV-Atlanten**: Inseln + strahlenförmig gestreckte Padding-Ränder, *keine* Kacheltexturen):
  - `Assets/Art/CustomModels/Korallen_Element_closed/Textur/Korallen_Element_closed_Korallen_Element_closed_AlbedoTransparency.png` + `…_Normal.png`
  - `Assets/Art/CustomModels/Korallen_Element_hohl/Korallen_element_hohl_textur/Korallen_Element_hohl_korallen element_hohl_AlbedoTransparency.png` + `…_Normal.png` (Leerzeichen im Namen!)
  - Saubere rechteckige Mantel-Inseln (Bild-Pixel, Ursprung **oben links**): closed ca. x 556–736, y 400–980 (rechts davon bei x≈745 eine Naht-Linie — nicht einschließen); hohl ca. x 400–580, y 520–1010 (Inseln getrennt bei x≈385 und x≈580).
- Die prozeduralen Meshes haben **keine UVs und keine Tangenten** (`ProceduralCoralGrowth.RebuildMesh` Z. 75–86 setzt nur Vertices/Normals/Colors/optional UVs; `ProceduralCoralPreview.WriteMesh` ebenso).
- `ProceduralCoralMath.PerpendicularBasis(Vector3 dir, out Vector3 u, out Vector3 v)` (Core, Z. 19) liefert eine orthonormale Basis.
- Materialien: `Assets/Art/Corals/Stackhorn/StaghornCoral.mat` (`StaghornCoralSetup.MaterialPath`), `Assets/Art/Corals/RandomCoral/WildCoral.mat` (`WildCoralSetup.MaterialPath`).
- Beide Shader: Surface-Shader `Standard`, `vertex:vert`, Input `objPos` (Objektraum); Staghorn hat zusätzlich `float4 color : COLOR` (r = Basis-Verdunklung, b = Spitze).

## Vorgehen
1. Core `SeamlessTile` + Tests schreiben (Entscheidung 1), offline grün.
2. Tangenten (Entscheidung 2).
3. Editor-Menü (Entscheidung 3). Da Unity nicht läuft: die Kachel-Pipeline zusätzlich **offline** mit einem kleinen C#-Skript unter Unity-Mono (oder Python mit PIL, falls vorhanden) auf die echten PNGs anwenden und Vorschauen (`<Name>_preview_2x2.png`, je Kachel 2×2 gekachelt) in den Scratchpad schreiben; mit Read ansehen: keine gestreckten Padding-Streifen im Ausschnitt, keine sichtbare Naht in der 2×2-Kachelung. Ausschnitte ggf. anpassen und die finalen Werte im Bericht nennen. Die PNG-Ausgaben selbst erzeugt das Menü in Unity — keine PNGs ins Projekt committen/schreiben.
4. Shader (Entscheidung 4), mit fxc kompilieren, soweit möglich (Surface-Shader: generierten Code-Teil oder nur Syntax prüfen; was nicht ging, im Bericht).

## Entscheidungen (verbindlich)
1. **Core, pure:** neu `Assets/Scripts/Core/SeamlessTile.cs`, `public static class SeamlessTile` (nur `UnityEngine.Color`/`Mathf`, Pixel-Arrays zeilenweise, Index `y*w+x`, y wie `Texture2D.GetPixels` = **unten** zuerst):
   - `Color[] Crop(Color[] px, int w, int h, int x, int y, int cw, int ch)` (x/y in GetPixels-Koordinaten; wirft `ArgumentOutOfRangeException` außerhalb).
   - `Color[] Resample(Color[] px, int w, int h, int nw, int nh)` bilinear.
   - `Color[] MakeSeamless(Color[] px, int w, int h, float blend)`: `shifted` = Bild um (w/2, h/2) zyklisch verschoben; `blendPx = blend × min(w,h)` (blend ∈ (0; 0,5), sonst Exception); Maske `m = clamp01(min(dx, dy) / blendPx)` mit `dx = min(x, w−1−x)`, `dy = min(y, h−1−y)`; Ergebnis = `lerp(shifted, original, m)` → an den Rändern stammt alles aus `shifted`, dessen Kanten zyklisch zusammenpassen.
   - `Color[] ToDetail(Color[] px)`: Luminanz `0,2126 r + 0,7152 g + 0,0722 b`; Mittelwert μ, Standardabweichung σ; `d = clamp01(0,5 + (lum − μ) × 0,25 / max(σ, 1e-4))`; Ausgabe Graustufe (r=g=b=d, a=1).
   - `Color[] RenormalizeNormals(Color[] px)`: `n = rgb×2−1`, normalisieren (Länge 0 → (0,0,1)), zurück `n×0,5+0,5`, a=1.
2. **Tangenten:** neu `ProceduralCoralMath.Tangents(IReadOnlyList<Vector3> normals, List<Vector4> result)` (leert `result`, je Normale `PerpendicularBasis(n, out u, out _)` → `new Vector4(u.x,u.y,u.z,1)`). `ProceduralCoralGrowth`: Feld `private readonly List<Vector4> _tangents`, in `RebuildMesh` nach `SetNormals` berechnen + `_mesh.SetTangents(_tangents)`. `ProceduralCoralPreview.WriteMesh` ebenso (lokale Liste). Gilt für alle prozeduralen Korallen. Vertex-Zahlen bleiben gleich (bestehende Snapshot-Tests müssen grün bleiben).
3. **Editor-Menü** neu `Assets/Editor/CoralSurfaceTextureSetup.cs`, `Riff/Setup Coral Surface Textures`, `internal static class`:
   - Zwei Einträge (`internal static readonly` Datensatz: Name, Quell-Albedo, Quell-Normal, Ausschnitt in **Bild-Pixeln oben links**): `Staghorn` (closed, x 556, y 400, w 180, h 580) und `Wild` (hohl, x 400, y 520, w 180, h 490) — ggf. nach Schritt 3 korrigiert. Umrechnung nach GetPixels-y: `y' = 1024 − y − h`.
   - Quellen per `File.ReadAllBytes` + `new Texture2D(2,2)` + `ImageConversion.LoadImage(tex, bytes, false)` lesen (Quell-Importer **nie** ändern), `GetPixels`, danach `DestroyImmediate`.
   - Pipeline je Textur: Crop → Resample 512×512 → `MakeSeamless(…, 0,25)` → Albedo: `ToDetail`; Normal: `RenormalizeNormals`. Als PNG speichern nach `Assets/Art/Corals/SurfaceTextures/{Name}_Detail.png` / `{Name}_Normal.png` (Ordner anlegen; überschreibt nur diese eigenen Dateien), `AssetDatabase.ImportAsset`.
   - Importer: Detail → `TextureImporterType.SingleChannel`, `textureShape 2D`, Kanal Red (`TextureImporterSettings.singleChannelComponent = Red`), `sRGBTexture = false`, `wrapMode Repeat`, Mipmaps an, `anisoLevel 8`, `maxTextureSize 512`. Normal → `TextureImporterType.NormalMap`, Repeat, Mipmaps an, `anisoLevel 8`, `maxTextureSize 512`. Danach `SaveAndReimport`.
   - `internal static void ApplyTo(Material m, string name)`: lädt beide Texturen; fehlen sie, nichts tun; sonst `_DetailTex` + `_SurfaceNormal` setzen, `EditorUtility.SetDirty`. Das Menü wendet es auf `StaghornCoral.mat` und `WildCoral.mat` an (fehlt ein Material: Warnung „erst Setup Staghorn/Wild Coral“).
   - `StaghornCoralSetup.Setup` und `WildCoralSetup.Setup` rufen am Ende `CoralSurfaceTextureSetup.ApplyTo(material, "Staghorn"/"Wild")`.
   - Log am Ende: Hinweis auf **Setup Coral Catalog** (Icons).
4. **Shader** (`StaghornCoral.shader`, `WildCoral.shader`), gleiche neue Properties und gleicher Code-Block (in beiden Dateien kopiert — kein cginc, wie bisher jeder Korallen-Shader eigenständig):
   - `_DetailTex ("Surface Detail (R)", 2D) = "grey" {}` — **grey**, damit ohne Textur `detail × 2 = 1` (unverändert).
   - `_DetailStrength` Range(0,1): Geweih 0,5, Wild 0,4. `_SurfaceNormal ("Surface Normal", 2D) = "bump" {}`. `_NormalStrength` Range(0,2) = 0,8. `_TileSize ("Tile Size (m)", Float)`: Geweih 0,6, Wild 0,5. `_TriplanarSharpness` Range(1,8) = 4.
   - Input zusätzlich: `float3 objN; float3 wT; float3 wB; float3 wN;` (eigene Namen, **nicht** `worldNormal`). In `vert`: `o.objN = v.normal; o.wN = UnityObjectToWorldNormal(v.normal); o.wT = UnityObjectToWorldDir(v.tangent.xyz); o.wB = cross(o.wN, o.wT) * v.tangent.w * unity_WorldTransformParams.w;`
   - Triplanar: `N = normalize(IN.objN)`, `p = IN.objPos / max(_TileSize, 0.01)`, `w = pow(abs(N), _TriplanarSharpness); w /= (w.x+w.y+w.z);` Detail: `detail = tex2D(_DetailTex,p.zy).r*w.x + tex2D(_DetailTex,p.xz).r*w.y + tex2D(_DetailTex,p.xy).r*w.z;` Albedo des **Körpers** (vor Polyp- bzw. Koralliten-/Spitzen-Blend): `body *= lerp(1.0, detail * 2.0, _DetailStrength);`
   - Normale (Whiteout-Blend, Objektraum), `s` = Stärke:
     ```
     float3 nX = UnpackScaleNormal(tex2D(_SurfaceNormal, p.zy), s);
     float3 nY = UnpackScaleNormal(tex2D(_SurfaceNormal, p.xz), s);
     float3 nZ = UnpackScaleNormal(tex2D(_SurfaceNormal, p.xy), s);
     nX = float3(nX.xy + N.zy, abs(nX.z) * N.x);
     nY = float3(nY.xy + N.xz, abs(nY.z) * N.y);
     nZ = float3(nZ.xy + N.xy, abs(nZ.z) * N.z);
     float3 objNormal = normalize(nX.zyx * w.x + nY.xzy * w.y + nZ.xyz * w.z);
     float3 wn = UnityObjectToWorldNormal(objNormal);
     o.Normal = normalize(float3(dot(wn, normalize(IN.wT)), dot(wn, normalize(IN.wB)), dot(wn, normalize(IN.wN))));
     ```
     `s = _NormalStrength × fade × mask`: `fade = saturate(1.5 − 128 × length(fwidth(p)))` (Relief verschwindet, wenn eine Kachel kleiner als ~64 px wird); `mask` Geweih = `1 − IN.color.b` (Spitzen glatt), Wild = `1 − ring` (Polypen glatt; `ring` vorher berechnen).
   - Alles Übrige (Farben, Polypen, Koralliten, Emission, Smoothness) unverändert. Header-Kommentar um einen Satz ergänzen: Relief/Muster triplanar im Objektraum, weil die Äste keine UVs haben; Tangenten nur als Basis für die Rückrechnung.

## Nicht
- Bubble-/Table-Shader, `CoralGrowthBase`, Korallen-Formen (`*Shape`, `*Skeleton`, `*Mesh`), Prefabs, Szenen, Quell-Texturen/-Materialien unter `Assets/Art/CustomModels/` nicht ändern. `Korallen_Element_NEW` nicht benutzen.
- Keine UVs für die Röhren, keine Albedo-Farben aus den Texturen (nur Luminanz-Detail), keine cginc-Datei, keine neuen Theme-/Config-Felder.
- `CLAUDE.md`, `memory/` nicht anfassen. Nicht committen.

## Tests
- Neu `Assets/Tests/EditMode/SeamlessTileTests.cs`: Crop liefert die richtigen Pixel + Exception außerhalb; Resample Größe + Ecken; MakeSeamless: Spalte 0 ≈ Spalte w−1 und Zeile 0 ≈ Zeile h−1 (|Δ| < 0,05 je Kanal, Testbild mit starkem Links-rechts- und Oben-unten-Gradient + Rauschen), Mitte (x=w/2,y=h/2 mit blend 0,25) = Original, Exception bei blend 0 / 0,5; ToDetail: Mittelwert 0,5 ± 0,02, konstantes Bild → überall 0,5, Werte in [0,1]; RenormalizeNormals: Länge 1 ± 1e-3, (0,5,0,5,0,5) → (0,5,0,5,1).
- `ProceduralCoralMathTests`: `Tangents` — Anzahl gleich, Länge 1 ± 1e-4, senkrecht zur Normale (|dot| < 1e-4), w = 1, auch für Normale (0,1,0) und (1,0,0).
- Alle bestehenden Wild-/Staghorn-/Bubble-/Table-/Math-Tests bleiben grün. Offline unter Unity-Mono ausführen.

## Fertig, wenn
- Offline-Compile (Core, Gameplay, Tests, Editor; Input/Infrastructure falls betroffen) fehlerfrei; die genannten Testklassen offline grün.
- Vorschau-PNGs im Scratchpad angesehen, finale Ausschnitte im Bericht.
- Bericht: Dateien, Abweichungen + Grund, Editor-Reihenfolge (**Setup Coral Surface Textures** → **Setup Coral Catalog** → Szene speichern; alternativ genügt erneutes Setup Staghorn/Wild Coral nach dem ersten Lauf), offene Play-Test-Punkte (Relief-Stärke nah/fern, Triplanar-Übergänge an schrägen Ästen, Kachelgröße, Polypen/Spitzen noch klar, Bleichen, Kosten von 6 zusätzlichen Samples).
