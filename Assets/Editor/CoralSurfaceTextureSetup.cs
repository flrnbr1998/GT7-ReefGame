using System.IO;
using UnityEditor;
using UnityEngine;

// Cuts clean shell areas out of the baked atlases of the custom coral models and turns them into tileable
// relief (normal map) and brightness-pattern textures for the Staghorn and Wild coral shaders.
internal static class CoralSurfaceTextureSetup
{
    internal sealed class Entry
    {
        public readonly string Name, Albedo, Normal;
        public readonly int X, Y, Width, Height;

        public Entry(string name, string albedo, string normal, int x, int y, int width, int height)
        {
            Name = name; Albedo = albedo; Normal = normal; X = x; Y = y; Width = width; Height = height;
        }
    }

    private const string OutputFolder = "Assets/Art/Corals/SurfaceTextures";
    private const int TileSize = 512;
    private const float SeamBlend = 0.25f;
    private const int AtlasSize = 1024;

    private const string ClosedFolder = "Assets/Art/CustomModels/Korallen_Element_closed/Textur/";
    private const string HohlFolder = "Assets/Art/CustomModels/Korallen_Element_hohl/Korallen_element_hohl_textur/";

    internal static readonly Entry[] Entries =
    {
        new Entry("Staghorn",
            ClosedFolder + "Korallen_Element_closed_Korallen_Element_closed_AlbedoTransparency.png",
            ClosedFolder + "Korallen_Element_closed_Korallen_Element_closed_Normal.png",
            556, 400, 180, 580),
        new Entry("Wild",
            HohlFolder + "Korallen_Element_hohl_korallen element_hohl_AlbedoTransparency.png",
            HohlFolder + "Korallen_Element_hohl_korallen element_hohl_Normal.png",
            418, 520, 148, 490),
    };

    [MenuItem("Riff/Setup Coral Surface Textures")]
    public static void Setup()
    {
        Directory.CreateDirectory(OutputFolder);
        foreach (Entry entry in Entries)
        {
            if (!TryRead(entry.Albedo, out Color[] albedo, out int aw, out int ah) ||
                !TryRead(entry.Normal, out Color[] normal, out int nw, out int nh))
            {
                Debug.LogError($"[CoralSurfaceTextureSetup] Quelle für {entry.Name} fehlt oder ist kein {AtlasSize}²-Bild. Übersprungen.");
                continue;
            }

            Color[] detail = SeamlessTile.ToDetail(Tile(albedo, aw, ah, entry));
            Color[] relief = SeamlessTile.RenormalizeNormals(Tile(normal, nw, nh, entry));

            WriteTexture(DetailPath(entry.Name), detail, linear: true);
            WriteTexture(NormalPath(entry.Name), relief, linear: true);
            ConfigureDetail(DetailPath(entry.Name));
            ConfigureNormal(NormalPath(entry.Name));
        }

        AssetDatabase.SaveAssets();
        ApplyToMaterial("Assets/Art/Corals/Stackhorn/StaghornCoral.mat", "Staghorn", "Setup Staghorn Coral");
        ApplyToMaterial("Assets/Art/Corals/RandomCoral/WildCoral.mat", "Wild", "Setup Wild Coral");
        AssetDatabase.SaveAssets();
        Debug.Log("[CoralSurfaceTextureSetup] Fertig. Danach Riff → Setup Coral Catalog (Icons) und Szene speichern.");
    }

    internal static void ApplyTo(Material material, string name)
    {
        var detail = AssetDatabase.LoadAssetAtPath<Texture2D>(DetailPath(name));
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(NormalPath(name));
        if (material == null || detail == null || normal == null) return;

        material.SetTexture("_DetailTex", detail);
        material.SetTexture("_SurfaceNormal", normal);
        EditorUtility.SetDirty(material);
    }

    private static void ApplyToMaterial(string path, string name, string setupMenu)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Debug.LogWarning($"[CoralSurfaceTextureSetup] {path} fehlt — erst Riff → {setupMenu} ausführen.");
            return;
        }
        ApplyTo(material, name);
    }

    private static string DetailPath(string name) => $"{OutputFolder}/{name}_Detail.png";

    private static string NormalPath(string name) => $"{OutputFolder}/{name}_Normal.png";

    private static Color[] Tile(Color[] px, int w, int h, Entry entry)
    {
        // Entry coordinates are image pixels from the top left, GetPixels counts from the bottom.
        Color[] crop = SeamlessTile.Crop(px, w, h, entry.X, h - entry.Y - entry.Height, entry.Width, entry.Height);
        Color[] square = SeamlessTile.Resample(crop, entry.Width, entry.Height, TileSize, TileSize);
        return SeamlessTile.MakeSeamless(square, TileSize, TileSize, SeamBlend);
    }

    private static bool TryRead(string path, out Color[] pixels, out int width, out int height)
    {
        pixels = null; width = 0; height = 0;
        if (!File.Exists(path)) return false;

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        try
        {
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false)) return false;
            width = texture.width;
            height = texture.height;
            if (width != AtlasSize || height != AtlasSize) return false;
            pixels = texture.GetPixels();
            return true;
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    private static void WriteTexture(string path, Color[] pixels, bool linear)
    {
        var texture = new Texture2D(TileSize, TileSize, TextureFormat.RGBA32, false, linear);
        try
        {
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    private static void ConfigureDetail(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.SingleChannel;
        importer.textureShape = TextureImporterShape.Texture2D;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
        importer.SetTextureSettings(settings);
        importer.sRGBTexture = false;
        Common(importer);
        importer.SaveAndReimport();
    }

    private static void ConfigureNormal(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.NormalMap;
        Common(importer);
        importer.SaveAndReimport();
    }

    private static void Common(TextureImporter importer)
    {
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 8;
        importer.maxTextureSize = TileSize;
    }
}
