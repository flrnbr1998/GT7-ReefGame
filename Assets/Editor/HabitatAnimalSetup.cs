using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Riff → Setup Habitat Animals: visual-only prefabs for the residents of decor habitats.
//   • Model import: Legacy animation (the glTF models from UniGLTF already bring a legacy Animation component, so every
//     resident animates the same way), one looping clip "Swim" from the swim take, no cameras/lights, no imported
//     materials (the prefabs get their own).
//   • Materials (shader "Riff/Habitat Animal": Standard lighting, double-sided, alpha test) under
//     Assets/Art/HabitatAnimals/<Species>/Materials/, generated textures (albedo + opacity, metallic + smoothness,
//     DirectX normal with flipped green) under …/Textures/.
//   • Prefab Assets/Art/HabitatAnimals/<Species>/<Species>.prefab: root (pivot = body centre) → Body (rotation so that
//     +Z is the head, scale to the catalog length) → Model (the model with its Animation, renderers only).
//     Layer "Ignore Raycast", no colliders, no scripts. The firefly squid also gets FireflySquidGlow.prefab.
//   • Icons → Assets/Sprites/HabitatIcons/<Species>.png, catalog → Assets/Settings/HabitatSpeciesCatalog.asset
//     → GameLifetimeScope._habitatSpeciesCatalog.
// Idempotent: import settings are applied every run; existing prefabs, materials, generated textures, icons and the
// tuning of existing catalog entries are kept. Delete a prefab (or material/texture) to have it rebuilt.
public static class HabitatAnimalSetup
{
    public const string CatalogPath = "Assets/Settings/HabitatSpeciesCatalog.asset";
    public const string SwimClipName = "Swim";
    public const string GlowSuffix = "Glow";
    private const string AnimalsFolder = "Assets/Art/Animals";
    private const string TargetFolder = "Assets/Art/HabitatAnimals";
    private const string IconFolder = "Assets/Sprites/HabitatIcons";
    private const string ShaderName = "Riff/Habitat Animal";
    private const string ScopeField = "_habitatSpeciesCatalog";
    private const int IconResolution = 256;
    private const int MaxGeneratedSize = 2048;
    // Residents shorter than this cast no shadows (schools of small fish).
    private const float ShadowMinLength = 1f;

    private static readonly Vector3 SideView = new Vector3(-1f, -0.25f, -0.3f);
    private static readonly Vector3 TopView = new Vector3(-0.35f, -1f, -0.45f);

    private enum AxisRule
    {
        // The body is the longest side of the bounds; the hint only decides which end is the head.
        Longest,
        // The axis from the bounds centre towards the hint (manta: the wings are longer than the body).
        Hint,
    }

    private sealed class Spec
    {
        public HabitatSpecies species;
        public string folder;
        public string model;
        // FBX take with the swim cycle, or the glTF clip name; null = no animation.
        public string take;
        // Transform marking one end of the body (bone or eye mesh).
        public string hint;
        // The hint marks the tail end: the head points away from it.
        public bool hintIsTail;
        public AxisRule axis;
        // Flat bodies: the darker side of the albedo is the back.
        public bool darkSideUp;

        // File name parts in <folder>/textures.
        public string albedo, opacity, metallic, roughness, packedMetallicRoughness, specular, normal, emission;
        public string emissionFolder;
        public bool normalIsDirectX;
        public float cutoff;
        public float smoothness = 0.4f;
        public Color tint = Color.white;
        public Vector3 iconView = SideView;
        public bool glowVariant;

        // Catalog defaults (only for new entries).
        public HabitatMovementStyle style;
        public int groupMin, groupMax;
        public float length, homeRadius, minHeight, maxHeight, speed, glow, alternateChance;
    }

    private static readonly Spec[] _specs =
    {
        new Spec
        {
            species = HabitatSpecies.Clownfish, folder = "lownfish", model = "source/anime1.fbx", take = "Take 001",
            hint = "joint1", axis = AxisRule.Hint,
            albedo = "Base_Color", opacity = "_Opacity", metallic = "_Metallic", normal = "Normal_OpenGL",
            cutoff = 0.5f, smoothness = 0.55f,
            style = HabitatMovementStyle.Family, groupMin = 3, groupMax = 4, length = 0.25f, homeRadius = 3f,
            minHeight = 0.3f, maxHeight = 1.5f, speed = 1.0f,
        },
        new Spec
        {
            species = HabitatSpecies.YellowTang, folder = "yellow-tang-fish", model = "source/Fish 3_2.fbx",
            take = "Armature.001|Swim", hint = "Bone.008", hintIsTail = true, axis = AxisRule.Longest,
            albedo = "Base_color", opacity = "_Alpha_", metallic = "_Metallic", roughness = "_Roughness", normal = "_Normal_",
            cutoff = 0.5f,
            style = HabitatMovementStyle.School, groupMin = 6, groupMax = 10, length = 0.35f, homeRadius = 8f,
            minHeight = 0.8f, maxHeight = 4f, speed = 1.4f,
        },
        new Spec
        {
            species = HabitatSpecies.Bluegill, folder = "model_70a_-_bluegill", model = "scene.gltf", take = "Swim Cycle",
            hint = "BG_eye", axis = AxisRule.Hint,
            albedo = "baseColor", packedMetallicRoughness = "metallicRoughness", normal = "_normal",
            // glTF baseColorFactor (linear) of the model's only material.
            tint = new Color(0.4515f, 0.5867f, 0.4554f).gamma, cutoff = 0.35f,
            style = HabitatMovementStyle.School, groupMin = 8, groupMax = 12, length = 0.3f, homeRadius = 7f,
            minHeight = 0.8f, maxHeight = 3.5f, speed = 1.3f,
        },
        new Spec
        {
            // Sveta.fbx (firefly-squid-glowing) is the same mesh with the same UVs (verified), only its animation is
            // longer; the glow variant uses Amime.fbx with the Emissive texture, so both looks share one model and clip.
            species = HabitatSpecies.FireflySquid, folder = "firefly-squid", model = "source/Amime.fbx", take = "Take 001",
            hint = "joint1", hintIsTail = true, axis = AxisRule.Hint,
            albedo = "Base_Color", opacity = "_Opacity", metallic = "_Metallic", normal = "Normal_OpenGL",
            emission = "Emissive", emissionFolder = "firefly-squid-glowing", cutoff = 0.5f, smoothness = 0.6f,
            glowVariant = true,
            style = HabitatMovementStyle.Drift, groupMin = 4, groupMax = 6, length = 0.2f, homeRadius = 6f,
            minHeight = 1f, maxHeight = 4f, speed = 0.5f, glow = 2f, alternateChance = 0.5f,
        },
        new Spec
        {
            species = HabitatSpecies.MantaRay, folder = "manta-ray-birostris-animated",
            model = "source/dd404dfababe4cadaeeacdbc3386386b.fbx.fbx", take = "Take 001",
            hint = "Bone001", axis = AxisRule.Hint, darkSideUp = true,
            albedo = "Diffuse", specular = "_Spec", normal = "_Normal", cutoff = 0f, iconView = TopView,
            style = HabitatMovementStyle.Glide, groupMin = 1, groupMax = 1, length = 4f, homeRadius = 14f,
            minHeight = 4f, maxHeight = 9f, speed = 2.0f,
        },
        new Spec
        {
            species = HabitatSpecies.Hammerhead, folder = "great-hammerhead", model = "source/molot_anima.fbx",
            take = "Take 001", hint = "joint1", axis = AxisRule.Hint,
            albedo = "Base_Color", metallic = "_Metallic", roughness = "_Roughness", normal = "Normal_DirectX",
            normalIsDirectX = true, cutoff = 0f,
            style = HabitatMovementStyle.Patrol, groupMin = 2, groupMax = 2, length = 3.5f, homeRadius = 22f,
            minHeight = 2f, maxHeight = 8f, speed = 2.5f,
        },
        new Spec
        {
            species = HabitatSpecies.Myllokunmingia, folder = "myllokunmingia-fengjiaoa",
            model = "source/myllokunmingia_anim.fbx", take = "Take 001", hint = "Head", axis = AxisRule.Hint,
            albedo = "diffuse", normal = "normal", cutoff = 0f, smoothness = 0.35f,
            style = HabitatMovementStyle.School, groupMin = 3, groupMax = 5, length = 0.3f, homeRadius = 6f,
            minHeight = 0.5f, maxHeight = 2.5f, speed = 0.9f,
        },
    };

    private sealed class Pixels
    {
        public Color32[] data;
        public int width, height;
        public bool HasAlpha => data.Any(c => c.a < 250);
        public Color32 At(int x, int y, int width, int height) =>
            data[Mathf.Min(y * this.height / height, this.height - 1) * this.width + Mathf.Min(x * this.width / width, this.width - 1)];
    }

    private sealed class MaterialMaps
    {
        public Texture albedo, metallicGloss, normal, emission;
    }

    [MenuItem("Riff/Setup Habitat Animals")]
    public static void Setup()
    {
        var report = new List<string>();
        EnsureFolder(TargetFolder);
        EnsureFolder(IconFolder);
        EnsureFolder(Path.GetDirectoryName(CatalogPath).Replace('\\', '/'));
        CheckMyllokunmingia(report);

        Shader shader = HabitatShader(report);
        var catalog = AssetDatabase.LoadAssetAtPath<HabitatSpeciesCatalog>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<HabitatSpeciesCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            report.Add($"{CatalogPath} created");
        }

        int ready = 0;
        foreach (Spec spec in _specs)
        {
            try
            {
                if (SetupSpecies(spec, shader, catalog, report)) ready++;
            }
            catch (Exception exception)
            {
                report.Add($"{spec.species}: FAILED — {exception.Message}");
                Debug.LogException(exception);
            }
        }
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        report.Add(AssignToScope(catalog));
        Debug.Log($"[HabitatAnimalSetup] {ready}/{_specs.Length} habitat species ready. Check the prefabs (head = +Z, " +
                  "upright, animation plays in Play Mode), then save the scene.\n  " + string.Join("\n  ", report));
    }

    private static bool SetupSpecies(Spec spec, Shader shader, HabitatSpeciesCatalog catalog, List<string> report)
    {
        string name = spec.species.ToString();
        string modelPath = $"{AnimalsFolder}/{spec.folder}/{spec.model}";
        if (AssetDatabase.LoadMainAssetAtPath(modelPath) == null)
        {
            report.Add($"{name}: model {modelPath} missing — skipped");
            return false;
        }

        string clipName = ConfigureModel(modelPath, spec, report);
        string folder = $"{TargetFolder}/{name}";
        EnsureFolder(folder);

        Material material = LoadOrBuildMaterial(spec, shader, $"{folder}/Materials/{name}.mat", false, report);
        Material glowMaterial = spec.glowVariant
            ? LoadOrBuildMaterial(spec, shader, $"{folder}/Materials/{name}{GlowSuffix}.mat", true, report)
            : null;

        string prefabPath = $"{folder}/{name}.prefab";
        string glowPath = $"{folder}/{name}{GlowSuffix}.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        var glowPrefab = spec.glowVariant ? AssetDatabase.LoadAssetAtPath<GameObject>(glowPath) : null;
        if (prefab == null || (spec.glowVariant && glowPrefab == null))
            BuildPrefabs(spec, modelPath, clipName, material, glowMaterial, prefabPath, glowPath, ref prefab, ref glowPrefab, report);
        if (prefab == null) return false;

        Sprite icon = LoadOrRenderIcon(spec, prefab, report);
        Upsert(catalog, spec, prefab, glowPrefab, icon, clipName, report);
        return true;
    }

    // ── Model import ──────────────────────────────────────────────────────────

    // Returns the name of the looping clip on the model ("" = none).
    private static string ConfigureModel(string modelPath, Spec spec, List<string> report)
    {
        string name = spec.species.ToString();
        if (!(AssetImporter.GetAtPath(modelPath) is ModelImporter importer))
        {
            // glTF (UniGLTF): its clips are legacy and already loop; the importer has nothing to set.
            string[] clips = Clips(modelPath).Select(c => c.name).ToArray();
            string chosen = clips.FirstOrDefault(c => c == spec.take) ?? clips.FirstOrDefault() ?? "";
            report.Add($"{name}: glTF clips [{string.Join(", ", clips)}] → \"{chosen}\"");
            return chosen;
        }

        bool dirty = false;
        bool animate = !string.IsNullOrEmpty(spec.take);
        if (importer.importCameras) { importer.importCameras = false; dirty = true; }
        if (importer.importLights) { importer.importLights = false; dirty = true; }
        if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
        {
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            dirty = true;
        }
        if (spec.darkSideUp && !importer.isReadable) { importer.isReadable = true; dirty = true; }
        if (importer.animationType != ModelImporterAnimationType.Legacy)
        {
            importer.animationType = ModelImporterAnimationType.Legacy;
            dirty = true;
        }
        if (importer.importAnimation != animate) { importer.importAnimation = animate; dirty = true; }

        string takes = string.Join(", ", importer.importedTakeInfos.Select(t => t.name));
        string clipName = "";
        if (animate)
        {
            ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
            ModelImporterClipAnimation source =
                defaults.FirstOrDefault(c => c.takeName == spec.take) ??
                defaults.FirstOrDefault(c => c.takeName.IndexOf(spec.take, StringComparison.OrdinalIgnoreCase) >= 0) ??
                defaults.FirstOrDefault();
            if (source == null)
            {
                report.Add($"{name}: no animation takes in {modelPath} — no swim clip");
            }
            else
            {
                ModelImporterClipAnimation[] current = importer.clipAnimations;
                bool matches = current.Length == 1 && current[0].name == SwimClipName &&
                               current[0].takeName == source.takeName && current[0].loopTime &&
                               current[0].wrapMode == WrapMode.Loop;
                if (!matches)
                {
                    source.name = SwimClipName;
                    source.loopTime = true;
                    source.wrapMode = WrapMode.Loop;
                    importer.clipAnimations = new[] { source };
                    dirty = true;
                }
                if (importer.animationWrapMode != WrapMode.Loop) { importer.animationWrapMode = WrapMode.Loop; dirty = true; }
                clipName = SwimClipName;
                report.Add($"{name}: takes [{takes}] → \"{source.takeName}\" as looping legacy clip \"{SwimClipName}\"");
            }
        }

        if (dirty)
        {
            importer.SaveAndReimport();
            report.Add($"{name}: import settings of {modelPath} updated (Legacy, no cameras/lights/materials)");
        }
        return clipName;
    }

    private static IEnumerable<AnimationClip> Clips(string modelPath) =>
        AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));

    // The zip itself is not unpacked here (System.IO.Compression is not referenced by the editor assembly); only the
    // model is needed, the zip's textures are byte-identical to the ones in ../textures.
    private static void CheckMyllokunmingia(List<string> report)
    {
        const string folder = AnimalsFolder + "/myllokunmingia-fengjiaoa/source";
        if (!File.Exists($"{folder}/myllokunmingia_anim.fbx") && File.Exists($"{folder}/myllokunmingia.zip"))
            report.Add($"Myllokunmingia: unpack myllokunmingia_anim.fbx from {folder}/myllokunmingia.zip into {folder}, then run again");
    }

    // ── Materials ─────────────────────────────────────────────────────────────

    private static Shader HabitatShader(List<string> report)
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader != null && !ShaderUtil.ShaderHasError(shader) && shader.isSupported) return shader;
        report.Add($"shader \"{ShaderName}\" missing or broken — falling back to Standard (fins single-sided)");
        return Shader.Find("Standard");
    }

    private static Material LoadOrBuildMaterial(Spec spec, Shader shader, string path, bool glow, List<string> report)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));

        MaterialMaps maps = BuildMaps(spec, report);
        var material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
        material.SetColor("_Color", spec.tint);
        if (maps.albedo != null) material.SetTexture("_MainTex", maps.albedo);
        material.SetFloat("_Cutoff", spec.cutoff);
        if (maps.normal != null) material.SetTexture("_BumpMap", maps.normal);
        material.SetFloat("_BumpScale", 1f);
        if (maps.metallicGloss != null)
        {
            material.SetTexture("_MetallicGlossMap", maps.metallicGloss);
            material.SetFloat("_Metallic", 1f);
            material.SetFloat("_Glossiness", 1f);
            material.SetFloat("_GlossMapScale", 1f);
        }
        else
        {
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Glossiness", spec.smoothness);
        }
        // The base squid carries the photophore map too, so a resident can pulse either look.
        if (maps.emission != null) material.SetTexture("_EmissionMap", maps.emission);
        Color emission = glow ? Color.white * Mathf.Max(spec.glow, 1f) : Color.black;
        material.SetColor("_EmissionColor", emission);

        if (shader.name == "Standard") ConfigureStandard(material, spec.cutoff > 0f, maps, glow);
        AssetDatabase.CreateAsset(material, path);
        report.Add($"{path} created ({Describe(maps)}{(glow ? $", emission ×{spec.glow}" : "")})");
        return material;
    }

    private static string Describe(MaterialMaps maps) =>
        $"albedo {(maps.albedo != null ? maps.albedo.name : "-")}, metal/smooth {(maps.metallicGloss != null ? maps.metallicGloss.name : "const")}, " +
        $"normal {(maps.normal != null ? maps.normal.name : "-")}{(maps.emission != null ? $", emission map {maps.emission.name}" : "")}";

    // The Standard shader only works with its keywords set the way its inspector would.
    private static void ConfigureStandard(Material material, bool cutout, MaterialMaps maps, bool glow)
    {
        material.SetFloat("_Mode", cutout ? 1f : 0f);
        material.SetInt("_SrcBlend", (int)BlendMode.One);
        material.SetInt("_DstBlend", (int)BlendMode.Zero);
        material.SetInt("_ZWrite", 1);
        if (cutout)
        {
            material.SetOverrideTag("RenderType", "TransparentCutout");
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
        }
        if (maps.normal != null) material.EnableKeyword("_NORMALMAP");
        if (maps.metallicGloss != null) material.EnableKeyword("_METALLICGLOSSMAP");
        if (glow)
        {
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
    }

    private static MaterialMaps BuildMaps(Spec spec, List<string> report)
    {
        string name = spec.species.ToString();
        string textureFolder = $"{TargetFolder}/{name}/Textures";
        var maps = new MaterialMaps();

        string albedoPath = FindTexture(spec.folder, spec.albedo);
        string opacityPath = FindTexture(spec.folder, spec.opacity);
        if (albedoPath != null && opacityPath != null)
        {
            maps.albedo = LoadOrGenerate($"{textureFolder}/{name}_Albedo.png", true, false, report,
                () => CombineAlbedo(albedoPath, opacityPath));
        }
        else if (albedoPath != null)
        {
            maps.albedo = AssetDatabase.LoadAssetAtPath<Texture>(albedoPath);
        }
        else
        {
            report.Add($"{name}: no albedo texture matching \"{spec.albedo}\"");
        }

        string metallicPath = FindTexture(spec.folder, spec.metallic);
        string roughnessPath = FindTexture(spec.folder, spec.roughness);
        string packedPath = FindTexture(spec.folder, spec.packedMetallicRoughness);
        string specularPath = FindTexture(spec.folder, spec.specular);
        if (metallicPath != null || roughnessPath != null || packedPath != null || specularPath != null)
        {
            maps.metallicGloss = LoadOrGenerate($"{textureFolder}/{name}_MetallicSmoothness.png", false, false, report,
                () => MetallicSmoothness(metallicPath, roughnessPath, packedPath, specularPath, spec.smoothness));
        }

        string normalPath = FindTexture(spec.folder, spec.normal);
        if (normalPath != null && spec.normalIsDirectX)
        {
            maps.normal = LoadOrGenerate($"{textureFolder}/{name}_Normal.png", false, true, report,
                () => FlipGreen(normalPath));
        }
        else if (normalPath != null)
        {
            ConfigureTexture(normalPath, TextureImporterType.NormalMap, false, false, report);
            maps.normal = AssetDatabase.LoadAssetAtPath<Texture>(normalPath);
        }

        string emissionPath = FindTexture(spec.emissionFolder ?? spec.folder, spec.emission);
        if (emissionPath != null) maps.emission = AssetDatabase.LoadAssetAtPath<Texture>(emissionPath);
        return maps;
    }

    // By file name part, not full name: the squid's opacity map has Cyrillic letters in its name.
    private static string FindTexture(string folder, string part)
    {
        if (string.IsNullOrEmpty(part)) return null;
        string directory = $"{AnimalsFolder}/{folder}/textures";
        if (!Directory.Exists(directory)) return null;
        return Directory.GetFiles(directory)
            .Where(f => !f.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
            .Where(f => Path.GetFileNameWithoutExtension(f).IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0)
            .Select(f => f.Replace('\\', '/'))
            .OrderBy(f => f, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    private static Texture LoadOrGenerate(string path, bool sRGB, bool normalMap, List<string> report, Func<Pixels> generate)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Texture>(path);
        if (existing != null) return existing;

        Pixels pixels = generate();
        if (pixels == null)
        {
            report.Add($"{path}: source could not be read — skipped");
            return null;
        }
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        var texture = new Texture2D(pixels.width, pixels.height, TextureFormat.RGBA32, false, true);
        try
        {
            texture.SetPixels32(pixels.data);
            texture.Apply(false);
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        ConfigureTexture(path, normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default, sRGB, sRGB, report);
        report.Add($"{path} generated ({pixels.width}²)");
        return AssetDatabase.LoadAssetAtPath<Texture>(path);
    }

    private static void ConfigureTexture(string path, TextureImporterType type, bool sRGB, bool alphaIsTransparency, List<string> report)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return;
        bool dirty = false;
        if (importer.textureType != type) { importer.textureType = type; dirty = true; }
        if (type != TextureImporterType.NormalMap && importer.sRGBTexture != sRGB) { importer.sRGBTexture = sRGB; dirty = true; }
        if (importer.alphaIsTransparency != alphaIsTransparency && type != TextureImporterType.NormalMap)
        {
            importer.alphaIsTransparency = alphaIsTransparency;
            dirty = true;
        }
        if (importer.maxTextureSize > MaxGeneratedSize) { importer.maxTextureSize = MaxGeneratedSize; dirty = true; }
        if (!dirty) return;
        importer.SaveAndReimport();
        report.Add($"{path}: import settings → {type}{(type == TextureImporterType.NormalMap ? "" : sRGB ? ", sRGB" : ", linear")}");
    }

    // Raw file bytes, not the imported texture: no Read/Write flag on the sources, no compression artefacts.
    private static Pixels Load(string path)
    {
        if (path == null || !File.Exists(path)) return null;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        try
        {
            if (!texture.LoadImage(File.ReadAllBytes(path))) return null;
            var pixels = new Pixels { data = texture.GetPixels32(), width = texture.width, height = texture.height };
            return Downsample(pixels);
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    // 4096² sources (bluegill, yellow tang) are box-filtered to 2048², small fish never need more.
    private static Pixels Downsample(Pixels source)
    {
        int factor = Mathf.CeilToInt(Mathf.Max(source.width, source.height) / (float)MaxGeneratedSize);
        if (factor <= 1) return source;
        int width = source.width / factor, height = source.height / factor;
        var data = new Color32[width * height];
        int count = factor * factor;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int r = 0, g = 0, b = 0, a = 0;
            for (int dy = 0; dy < factor; dy++)
            for (int dx = 0; dx < factor; dx++)
            {
                Color32 c = source.data[(y * factor + dy) * source.width + x * factor + dx];
                r += c.r; g += c.g; b += c.b; a += c.a;
            }
            data[y * width + x] = new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), (byte)(a / count));
        }
        return new Pixels { data = data, width = width, height = height };
    }

    // Opacity from the map's alpha if it has one, else from its grey value (the tang's "Alpha" map is an opaque
    // black/white RGBA image).
    private static Pixels CombineAlbedo(string albedoPath, string opacityPath)
    {
        Pixels albedo = Load(albedoPath);
        Pixels opacity = Load(opacityPath);
        if (albedo == null || opacity == null) return null;
        bool useAlpha = opacity.HasAlpha;
        var data = new Color32[albedo.data.Length];
        for (int y = 0; y < albedo.height; y++)
        for (int x = 0; x < albedo.width; x++)
        {
            Color32 color = albedo.data[y * albedo.width + x];
            Color32 mask = opacity.At(x, y, albedo.width, albedo.height);
            color.a = useAlpha ? mask.a : mask.r;
            data[y * albedo.width + x] = color;
        }
        return new Pixels { data = data, width = albedo.width, height = albedo.height };
    }

    // Unity's metallic map: metallic in R, smoothness in A.
    //   metallic + roughness (hammerhead, tang) → R = metallic, A = 1 − roughness
    //   metallic only (clownfish, squid)        → A = constant smoothness
    //   glTF metallicRoughness (bluegill)       → R = B (metallic), A = 1 − G (roughness); the glTF factor is 0
    //   specular (manta)                        → R = 0, A = 0.1 … 0.6 from the specular brightness
    private static Pixels MetallicSmoothness(string metallicPath, string roughnessPath, string packedPath, string specularPath,
                                             float smoothness)
    {
        Pixels packed = Load(packedPath);
        Pixels metallic = Load(metallicPath);
        Pixels roughness = Load(roughnessPath);
        Pixels specular = Load(specularPath);
        Pixels size = packed ?? metallic ?? roughness ?? specular;
        if (size == null) return null;

        var data = new Color32[size.width * size.height];
        byte constant = (byte)Mathf.RoundToInt(Mathf.Clamp01(smoothness) * 255f);
        for (int y = 0; y < size.height; y++)
        for (int x = 0; x < size.width; x++)
        {
            byte r = 0, a = constant;
            if (packed != null)
            {
                Color32 c = packed.At(x, y, size.width, size.height);
                r = 0;
                a = (byte)(255 - c.g);
            }
            else if (specular != null)
            {
                Color32 c = specular.At(x, y, size.width, size.height);
                float brightness = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                a = (byte)Mathf.RoundToInt(Mathf.Lerp(0.1f, 0.6f, brightness) * 255f);
            }
            else
            {
                if (metallic != null) r = metallic.At(x, y, size.width, size.height).r;
                if (roughness != null) a = (byte)(255 - roughness.At(x, y, size.width, size.height).r);
            }
            data[y * size.width + x] = new Color32(r, r, r, a);
        }
        return new Pixels { data = data, width = size.width, height = size.height };
    }

    // DirectX normal maps have green pointing down; Unity expects OpenGL (green up).
    private static Pixels FlipGreen(string normalPath)
    {
        Pixels normal = Load(normalPath);
        if (normal == null) return null;
        for (int i = 0; i < normal.data.Length; i++)
        {
            Color32 c = normal.data[i];
            normal.data[i] = new Color32(c.r, (byte)(255 - c.g), c.b, 255);
        }
        return normal;
    }

    // ── Prefabs ───────────────────────────────────────────────────────────────

    private static void BuildPrefabs(Spec spec, string modelPath, string clipName, Material material, Material glowMaterial,
                                     string prefabPath, string glowPath, ref GameObject prefab, ref GameObject glowPrefab,
                                     List<string> report)
    {
        string name = spec.species.ToString();
        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (modelAsset == null)
        {
            report.Add($"{name}: {modelPath} has no model — skipped");
            return;
        }

        var root = new GameObject(name);
        try
        {
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            GameObject model = Object.Instantiate(modelAsset, body.transform, false);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;

            StripToLook(model);
            AssignMaterial(model, material);
            SetupRenderers(model, spec.length >= ShadowMinLength);
            string animationInfo = SetupAnimation(model, modelPath, clipName);
            if (!Orient(root.transform, body.transform, model.transform, spec, out string orientation))
            {
                report.Add($"{name}: no visible mesh in {modelPath} — skipped");
                return;
            }
            SetLayer(root.transform, IgnoreRaycastLayer());

            if (prefab == null)
            {
                prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                report.Add($"{prefabPath} built: {orientation}; {animationInfo}");
            }
            if (spec.glowVariant && glowPrefab == null && glowMaterial != null)
            {
                root.name = name + GlowSuffix;
                AssignMaterial(model, glowMaterial);
                glowPrefab = PrefabUtility.SaveAsPrefabAsset(root, glowPath);
                report.Add($"{glowPath} built (glow material)");
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    // Pure look: only transforms, mesh renderers and the legacy Animation survive (no colliders, bodies, cameras,
    // lights or scripts). Scripts can require each other, so several passes.
    private static void StripToLook(GameObject model)
    {
        for (int pass = 0; pass < 4; pass++)
        {
            bool left = false;
            foreach (Component component in model.GetComponentsInChildren<Component>(true))
            {
                if (component == null || component is Transform || component is MeshFilter || component is MeshRenderer ||
                    component is SkinnedMeshRenderer || component is Animation) continue;
                Object.DestroyImmediate(component);
                left |= component != null;
            }
            if (!left) break;
        }
    }

    private static void AssignMaterial(GameObject model, Material material)
    {
        if (material == null) return;
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++) materials[i] = material;
            renderer.sharedMaterials = materials.Length > 0 ? materials : new[] { material };
        }
    }

    private static void SetupRenderers(GameObject model, bool castShadows)
    {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            if (renderer is SkinnedMeshRenderer skinned)
            {
                skinned.updateWhenOffscreen = false;
                skinned.skinnedMotionVectors = false;
            }
        }
    }

    private static string SetupAnimation(GameObject model, string modelPath, string clipName)
    {
        AnimationClip clip = string.IsNullOrEmpty(clipName) ? null : Clips(modelPath).FirstOrDefault(c => c.name == clipName);
        Animation animation = model.GetComponent<Animation>();
        if (clip == null)
        {
            if (animation != null) Object.DestroyImmediate(animation);
            return string.IsNullOrEmpty(clipName) ? "no animation" : $"clip \"{clipName}\" NOT found — no animation";
        }
        if (animation == null) animation = model.AddComponent<Animation>();
        if (animation.GetClip(clip.name) == null) animation.AddClip(clip, clip.name);
        animation.clip = clip;
        animation.playAutomatically = true;
        animation.wrapMode = WrapMode.Loop;
        animation.cullingType = AnimationCullingType.BasedOnRenderers;
        return clip.legacy
            ? $"legacy clip \"{clip.name}\" ({clip.length:0.##} s, loop)"
            : $"clip \"{clip.name}\" is NOT legacy — reimport the model (Legacy)";
    }

    // Body is rotated so that the head points to +Z and the back to +Y, scaled to the catalog length (along Z, nose to
    // tail) and moved so the bounds centre sits on the root's pivot. Works in the root's space, so the importer's
    // axis conversion (FBX mirrors X, UniGLTF flips Z) does not matter.
    private static bool Orient(Transform root, Transform body, Transform model, Spec spec, out string detail)
    {
        detail = "";
        body.localPosition = Vector3.zero;
        body.localRotation = Quaternion.identity;
        body.localScale = Vector3.one;
        if (!MeshBounds(root, out Bounds bounds) || bounds.size.sqrMagnitude < 1e-10f) return false;

        Transform hint = FindTransform(model, spec.hint);
        Vector3 toHint = hint != null ? HintPosition(root, hint) - bounds.center : Vector3.zero;
        int axis = spec.axis == AxisRule.Longest || hint == null ? LongestAxis(bounds.size) : DominantAxis(toHint);
        float sign = Mathf.Abs(toHint[axis]) > 1e-6f ? Mathf.Sign(toHint[axis]) : 1f;
        if (spec.hintIsTail) sign = -sign;
        Vector3 forward = AxisVector(axis) * sign;
        Vector3 up = axis != 1 ? Vector3.up : AxisVector(ThinnerOf(bounds.size, 0, 2));
        Quaternion rotation = Quaternion.Inverse(Quaternion.LookRotation(forward, up));

        bool flipped = false;
        if (spec.darkSideUp && IsBellyUp(root, rotation, Load(FindTexture(spec.folder, spec.albedo))))
        {
            rotation = Quaternion.AngleAxis(180f, Vector3.forward) * rotation;
            flipped = true;
        }
        body.localRotation = rotation;

        MeshBounds(root, out bounds);
        float scale = spec.length / Mathf.Max(bounds.size.z, 1e-5f);
        body.localScale = Vector3.one * scale;
        MeshBounds(root, out bounds);
        body.localPosition = -bounds.center;
        MeshBounds(root, out bounds);

        string hintText = hint == null
            ? $"hint \"{spec.hint}\" NOT found, longest axis, head guessed at +"
            : $"{(spec.hintIsTail ? "tail" : "head")} at \"{hint.name}\"";
        detail = $"head = {(sign > 0 ? "+" : "-")}{"XYZ"[axis]} of the model ({hintText}), rotation {rotation.eulerAngles}" +
                 $"{(flipped ? " (turned over: darker side up)" : "")}, scale ×{scale:0.####}, " +
                 $"size {bounds.size.x:0.##} × {bounds.size.y:0.##} × {bounds.size.z:0.##} m";
        return true;
    }

    private static bool MeshBounds(Transform root, out Bounds bounds) =>
        PlayerAvatarFactory.TryLocalMeshBounds(root, new[] { root }, false, out bounds);

    // An eye or other mesh marks its centre, a bone its position.
    private static Vector3 HintPosition(Transform root, Transform hint) =>
        PlayerAvatarFactory.TryLocalMeshBounds(root, new[] { hint }, false, out Bounds bounds)
            ? bounds.center
            : root.InverseTransformPoint(hint.position);

    // Exact name first ("joint1" must not find "joint10"), then prefix, then part.
    private static Transform FindTransform(Transform model, string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        Transform[] all = model.GetComponentsInChildren<Transform>(true);
        return all.FirstOrDefault(t => string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase)) ??
               all.FirstOrDefault(t => t.name.StartsWith(name, StringComparison.OrdinalIgnoreCase)) ??
               all.FirstOrDefault(t => t.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static int LongestAxis(Vector3 size) => size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;

    private static int DominantAxis(Vector3 v)
    {
        Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        return a.x >= a.y && a.x >= a.z ? 0 : a.y >= a.z ? 1 : 2;
    }

    private static int ThinnerOf(Vector3 size, int a, int b) => size[a] <= size[b] ? a : b;

    private static Vector3 AxisVector(int axis) => axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;

    // Manta: dark back, white belly. Compares the albedo brightness of the faces pointing up and down after `rotation`.
    private static bool IsBellyUp(Transform root, Quaternion rotation, Pixels albedo)
    {
        if (albedo == null) return false;
        float upSum = 0f, downSum = 0f;
        int upCount = 0, downCount = 0;
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = null;
            if (renderer is SkinnedMeshRenderer skinned) mesh = skinned.sharedMesh;
            else
            {
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter != null) mesh = filter.sharedMesh;
            }
            if (mesh == null || !mesh.isReadable) continue;
            Vector3[] normals = mesh.normals;
            Vector2[] uv = mesh.uv;
            if (normals.Length == 0 || uv.Length != normals.Length) continue;

            Matrix4x4 matrix = toRoot * renderer.transform.localToWorldMatrix;
            for (int i = 0; i < normals.Length; i++)
            {
                Vector3 normal = rotation * matrix.MultiplyVector(normals[i]).normalized;
                if (Mathf.Abs(normal.y) < 0.5f) continue;
                int x = Mathf.Clamp((int)(Mathf.Repeat(uv[i].x, 1f) * albedo.width), 0, albedo.width - 1);
                int y = Mathf.Clamp((int)(Mathf.Repeat(uv[i].y, 1f) * albedo.height), 0, albedo.height - 1);
                Color32 c = albedo.data[y * albedo.width + x];
                float brightness = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                if (normal.y > 0f) { upSum += brightness; upCount++; }
                else { downSum += brightness; downCount++; }
            }
        }
        return upCount > 0 && downCount > 0 && upSum / upCount > downSum / downCount + 0.02f;
    }

    private static int IgnoreRaycastLayer()
    {
        int layer = LayerMask.NameToLayer("Ignore Raycast");
        return layer >= 0 ? layer : 2;
    }

    private static void SetLayer(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        foreach (Transform child in root) SetLayer(child, layer);
    }

    // ── Icons + catalog ───────────────────────────────────────────────────────

    private static Sprite LoadOrRenderIcon(Spec spec, GameObject prefab, List<string> report)
    {
        string iconPath = $"{IconFolder}/{spec.species}.png";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
        bool broken = existing != null && IsBlankFile(iconPath);
        if (existing != null && !broken) return existing;
        Sprite icon = EditorIconRenderer.RenderToSprite(prefab, iconPath, IconResolution, spec.iconView);
        if (icon == null) report.Add($"{iconPath} could not be rendered");
        else if (IsBlankFile(iconPath)) report.Add($"Icon leer: {spec.species} ({iconPath}) — Rendering lieferte kein Bild");
        else report.Add($"{iconPath} rendered{(broken ? " (the old icon was fully transparent)" : "")}");
        return icon;
    }

    // Reads the PNG bytes, not the imported sprite, so no Read/Write flag is needed.
    private static bool IsBlankFile(string assetPath)
    {
        if (!File.Exists(assetPath)) return true;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            return !texture.LoadImage(File.ReadAllBytes(assetPath)) ||
                   IconFraming.IsBlank(texture.GetPixels32(), IconFraming.DefaultAlphaThreshold);
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    private static void Upsert(HabitatSpeciesCatalog catalog, Spec spec, GameObject prefab, GameObject glowPrefab, Sprite icon,
                               string clipName, List<string> report)
    {
        if (catalog.entries == null) catalog.entries = new List<HabitatSpeciesCatalog.Entry>();
        HabitatSpeciesCatalog.Entry entry = catalog.Find(spec.species);
        if (entry == null)
        {
            entry = new HabitatSpeciesCatalog.Entry
            {
                species = spec.species,
                displayName = HabitatSpeciesNames.DisplayName(spec.species),
                movementStyle = spec.style,
                groupSizeMin = spec.groupMin,
                groupSizeMax = spec.groupMax,
                targetLength = spec.length,
                sizeVariance = 0.1f,
                homeRadius = spec.homeRadius,
                minHeightAboveGround = spec.minHeight,
                maxHeightAboveGround = spec.maxHeight,
                swimSpeed = spec.speed,
                glowIntensity = spec.glow,
                alternatePrefabChance = spec.alternateChance,
                swimClip = clipName,
            };
            catalog.entries.Add(entry);
            report.Add($"catalog: {spec.species} added ({spec.style}, {spec.groupMin}–{spec.groupMax}, {spec.length} m)");
        }
        if (string.IsNullOrEmpty(entry.displayName)) entry.displayName = HabitatSpeciesNames.DisplayName(spec.species);
        if (string.IsNullOrEmpty(entry.swimClip)) entry.swimClip = clipName;
        entry.prefab = prefab;
        if (entry.alternatePrefab == null && glowPrefab != null) entry.alternatePrefab = glowPrefab;
        if (entry.icon == null) entry.icon = icon;
    }

    private static string AssignToScope(HabitatSpeciesCatalog catalog)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null) return "no GameLifetimeScope in the scene — catalog not assigned (open Riff.unity)";
        var serialized = new SerializedObject(scope);
        SerializedProperty property = serialized.FindProperty(ScopeField);
        if (property == null)
        {
            Debug.LogWarning($"[HabitatAnimalSetup] GameLifetimeScope has no field {ScopeField} yet — assign " +
                             $"{CatalogPath} by hand once it exists, or run this menu again.");
            return $"GameLifetimeScope.{ScopeField} missing — catalog NOT assigned";
        }
        property.objectReferenceValue = catalog;
        serialized.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scope.gameObject.scene);
        return $"catalog assigned to GameLifetimeScope.{ScopeField}";
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
