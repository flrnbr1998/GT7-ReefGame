using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// Riff → Setup Fonts: the "Stencil Noir" type of the whole UI (OFL fonts from Google Fonts, already in Assets/Fonts).
//   • Assets/Fonts/TMP/<font> SDF.asset per TTF: SDF, 1024² static atlas, padding 9, ASCII + FontCharset.Extra +
//     every non-ASCII character in a string literal of Assets/Scripts and Assets/Editor (if the TTF has it).
//     Existing assets are refilled in place (GUID and references stay).
//   • Archivo Narrow SemiBold is the base of the body: Bold (700) and SemiBold Italic are linked in its
//     fontWeightTable, so <b>/Bold and Italic pick the real faces.
//   • Big Shoulders Stencil Black (titles) leans ≈ 13.5° via italicStyle.
//   • LiberationSans SDF is the fallback of every asset; characters no font (with fallbacks) can show are listed.
//   • TMP Settings default font = Archivo Narrow SemiBold; InventoryTheme title/heading/body/caption get the fonts
//     (InventoryTheme.Upgrade moves untuned highlight colours to stencil yellow).
// The folder Assets/Fonts/Archivo_Narrow,Big_Shoulders_Stencil (the raw ZIP) is not used.
public static class FontSetup
{
    private const string OutputFolder = "Assets/Fonts/TMP";
    private const string StencilFolder = "Assets/Fonts/BigShouldersStencil/";
    private const string ArchivoFolder = "Assets/Fonts/ArchivoNarrow/";
    private const int AtlasSize = 1024;
    private const int Padding = 9;
    private const int SamplingPointSize = 64;
    // TMP shears italics by italicStyle / 100: 24 → atan(0.24) ≈ 13.5°.
    private const byte TitleItalicStyle = 24;

    private static readonly string[] LiteralRoots = { "Assets/Scripts", "Assets/Editor" };
    private static Shader _shader;

    private struct FontSpec
    {
        public string ttf;
        public string asset;
        public FontSpec(string ttf, string asset) { this.ttf = ttf; this.asset = asset; }
    }

    private static readonly FontSpec Title = new FontSpec(StencilFolder + "BigShouldersStencil_60pt-Black.ttf", "BigShouldersStencil-Black SDF");
    private static readonly FontSpec Heading = new FontSpec(StencilFolder + "BigShouldersStencil_36pt-ExtraBold.ttf", "BigShouldersStencil-ExtraBold SDF");
    private static readonly FontSpec SmallHeading = new FontSpec(StencilFolder + "BigShouldersStencil_24pt-Bold.ttf", "BigShouldersStencil-Bold SDF");
    private static readonly FontSpec Body = new FontSpec(ArchivoFolder + "ArchivoNarrow-SemiBold.ttf", "ArchivoNarrow-SemiBold SDF");
    private static readonly FontSpec BodyBold = new FontSpec(ArchivoFolder + "ArchivoNarrow-Bold.ttf", "ArchivoNarrow-Bold SDF");
    private static readonly FontSpec BodyItalic = new FontSpec(ArchivoFolder + "ArchivoNarrow-SemiBoldItalic.ttf", "ArchivoNarrow-SemiBoldItalic SDF");

    // Tried in this order; the first that compiled, is supported and has the underlay block (TextShadow) wins.
    private static readonly string[] ShaderCandidates = { "TextMeshPro/Distance Field", "TextMeshPro/Mobile/Distance Field" };

    [MenuItem("Riff/Setup Fonts")]
    public static void Setup()
    {
        var report = new List<string>();
        var warnings = new List<string>();

        // Checked before anything is written: a broken shader would turn every text magenta.
        Shader shader = PickShader(out string shaderReport);
        if (shader == null)
        {
            Debug.LogError($"[FontSetup] No usable TMP SDF shader — nothing changed (no font assets, no TMP Settings, " +
                           $"no theme).\n  {shaderReport}\n  Check Assets/TextMesh Pro/Shaders (TMPro_Properties.cginc etc.) " +
                           "and reimport the folder.");
            return;
        }
        report.Add($"shader: {shader.name}{(string.IsNullOrEmpty(shaderReport) ? string.Empty : $" ({shaderReport})")}");
        _shader = shader;
        EnsureFolder(OutputFolder);

        string literals = CollectLiteralCharacters();
        string baked = FontCharset.Union(FontCharset.Baked, literals);
        TMP_FontAsset fallback = FindLiberation(warnings);

        TMP_FontAsset title = Build(Title, baked, fallback, report, warnings);
        TMP_FontAsset heading = Build(Heading, baked, fallback, report, warnings);
        TMP_FontAsset smallHeading = Build(SmallHeading, baked, fallback, report, warnings);
        TMP_FontAsset body = Build(Body, baked, fallback, report, warnings);
        TMP_FontAsset bodyBold = Build(BodyBold, baked, fallback, report, warnings);
        TMP_FontAsset bodyItalic = Build(BodyItalic, baked, fallback, report, warnings);

        if (title != null)
        {
            title.italicStyle = TitleItalicStyle;
            EditorUtility.SetDirty(title);
        }
        if (body != null) LinkWeights(body, bodyBold, bodyItalic, report);

        if (body != null) SetDefaultFont(body, report, warnings);
        AssignTheme(title, heading, smallHeading, body, report, warnings);

        CheckCharacters(literals, new[] { title, heading, smallHeading, body, bodyBold, bodyItalic }, warnings);

        AssetDatabase.SaveAssets();
        Debug.Log($"[FontSetup]\n  {string.Join("\n  ", report)}\n  Next: Setup Inventory Panel → Setup Dialog UI → " +
                  "Setup Zone UI → Setup Reef Trade → Setup Main Menu → save the scene.");
        foreach (string warning in warnings) Debug.LogWarning($"[FontSetup] {warning}");
    }

    private static TMP_FontAsset Build(FontSpec spec, string characters, TMP_FontAsset fallback,
                                       List<string> report, List<string> warnings)
    {
        var source = AssetDatabase.LoadAssetAtPath<Font>(spec.ttf);
        if (source == null)
        {
            warnings.Add($"{spec.ttf} missing — {spec.asset} skipped");
            return null;
        }

        string path = $"{OutputFolder}/{spec.asset}.asset";
        var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        bool created = asset == null;
        if (created)
        {
            asset = TMP_FontAsset.CreateFontAsset(source, SamplingPointSize, Padding, GlyphRenderMode.SDFAA,
                                                  AtlasSize, AtlasSize, AtlasPopulationMode.Dynamic, false);
            if (asset == null)
            {
                warnings.Add($"{spec.ttf}: TMP could not load the font face (Include Font Data off?)");
                return null;
            }
            asset.name = spec.asset;
            // Persist first (like TMP's own Create menu), then the atlas fills the saved sub-assets.
            AssetDatabase.CreateAsset(asset, path);
            asset.atlasTexture.name = $"{spec.asset} Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTexture, asset);
            asset.material.name = $"{spec.asset} Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
        }
        else
        {
            // Dynamic restores the source font from the editor reference stored at creation.
            asset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            if (asset.sourceFontFile == null)
            {
                warnings.Add($"{path} has no source font — delete it and run the menu again");
                asset.atlasPopulationMode = AtlasPopulationMode.Static;
                return asset;
            }
            asset.ClearFontAssetData(true);
        }

        asset.TryAddCharacters(characters, out string missing);
        asset.atlasPopulationMode = AtlasPopulationMode.Static;

        if (asset.material != null) asset.material.shader = _shader;

        if (fallback != null)
        {
            asset.fallbackFontAssetTable ??= new List<TMP_FontAsset>();
            if (!asset.fallbackFontAssetTable.Contains(fallback)) asset.fallbackFontAssetTable.Add(fallback);
        }

        EditorUtility.SetDirty(asset);
        if (asset.atlasTexture != null) EditorUtility.SetDirty(asset.atlasTexture);
        if (asset.material != null) EditorUtility.SetDirty(asset.material);

        string missingVisible = FontCharset.Missing(missing, _ => false);
        report.Add($"{path} {(created ? "created" : "refilled")}: {asset.characterTable.Count} characters" +
                   (missingVisible.Length > 0 ? $", not added (not in the TTF or atlas full → fallback): {missingVisible}" : string.Empty));
        return asset;
    }

    private static Shader PickShader(out string report)
    {
        var problems = new List<string>();
        foreach (string name in ShaderCandidates)
        {
            Shader shader = Shader.Find(name);
            string problem = shader == null
                ? "not found"
                : TextShaderCheck.Problem(new TextShaderCheck.Info(true, shader.name, shader.isSupported,
                                                                   ShaderUtil.ShaderHasError(shader),
                                                                   shader.FindPropertyIndex(TextShaderCheck.UnderlayProperty) >= 0));
            if (problem == null)
            {
                report = string.Join("; ", problems);
                return shader;
            }
            problems.Add($"{name}: {problem}");
        }
        report = string.Join("; ", problems);
        return null;
    }

    // Index = weight / 100: 4 = the base weight of normal text, 7 = Bold.
    private static void LinkWeights(TMP_FontAsset body, TMP_FontAsset bold, TMP_FontAsset italic, List<string> report)
    {
        // The property has no setter; the array is the serialized table itself (always 10 entries).
        TMP_FontWeightPair[] table = body.fontWeightTable;
        if (table == null || table.Length < 10)
        {
            report.Add($"{body.name}: weight table missing — Bold/Italic stay synthetic");
            return;
        }
        table[4].italicTypeface = italic;
        table[7].regularTypeface = bold;
        table[7].italicTypeface = null;
        EditorUtility.SetDirty(body);
        report.Add($"{body.name}: Bold → {(bold != null ? bold.name : "synthetic")}, Italic → {(italic != null ? italic.name : "synthetic")}");
    }

    private static void SetDefaultFont(TMP_FontAsset body, List<string> report, List<string> warnings)
    {
        TMP_Settings settings = TMP_Settings.instance;
        if (settings == null)
        {
            warnings.Add("TMP Settings not found — default font unchanged");
            return;
        }
        var serialized = new SerializedObject(settings);
        SerializedProperty property = serialized.FindProperty("m_defaultFontAsset");
        if (property == null)
        {
            warnings.Add("TMP Settings has no m_defaultFontAsset — default font unchanged");
            return;
        }
        property.objectReferenceValue = body;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        report.Add($"TMP Settings default font → {body.name}");
    }

    private static void AssignTheme(TMP_FontAsset title, TMP_FontAsset heading, TMP_FontAsset smallHeading,
                                    TMP_FontAsset body, List<string> report, List<string> warnings)
    {
        var theme = AssetDatabase.LoadAssetAtPath<InventoryTheme>(InventoryUISprites.ThemePath);
        if (theme == null)
        {
            warnings.Add($"{InventoryUISprites.ThemePath} missing (Riff → Setup Inventory Panel creates it) — run Setup Fonts again afterwards");
            return;
        }

        foreach (string line in theme.Upgrade()) report.Add($"InventoryTheme: {line}");
        theme.Style(TextTier.Title).font = title;
        TextStyleSpec headingStyle = theme.Style(TextTier.Heading);
        headingStyle.font = heading;
        headingStyle.smallFont = smallHeading;
        theme.Style(TextTier.Body).font = body;
        // SemiBold + italic flag: the weight table picks SemiBold Italic, Bold stays reachable.
        theme.Style(TextTier.Caption).font = body;
        EditorUtility.SetDirty(theme);
        report.Add("InventoryTheme: title/heading/body/caption fonts assigned");
    }

    private static void CheckCharacters(string literals, IEnumerable<TMP_FontAsset> fonts, List<string> warnings)
    {
        string required = FontCharset.Union(FontCharset.Baked, literals);
        foreach (TMP_FontAsset font in fonts)
        {
            if (font == null) continue;
            string missing = FontCharset.Missing(required, c => font.HasCharacter(c, true, true));
            if (missing.Length > 0)
                warnings.Add($"{font.name} (with fallbacks) cannot show: {FontCharset.Describe(missing)}");
        }
    }

    private static string CollectLiteralCharacters()
    {
        string all = string.Empty;
        foreach (string root in LiteralRoots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories).OrderBy(f => f))
                all = FontCharset.Union(all, FontCharset.NonAsciiInLiterals(File.ReadAllText(file)));
        }
        return all;
    }

    private static TMP_FontAsset FindLiberation(List<string> warnings)
    {
        foreach (string guid in AssetDatabase.FindAssets("LiberationSans SDF t:TMP_FontAsset"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == "LiberationSans SDF")
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        }
        warnings.Add("LiberationSans SDF not found — no fallback font assigned");
        return null;
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
