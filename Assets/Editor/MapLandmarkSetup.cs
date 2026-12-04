using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Puts a MapLandmark on each coloured reef group in Riff.unity. Re-running only refreshes name and colour,
// so a hand-set outline radius survives. Bake the map afterwards to paint the washes.
public static class MapLandmarkSetup
{
    private static readonly (string objectName, string displayName, Color color)[] _reefs =
    {
        ("Riff_gelb",  "Gelbes Riff",    new Color32(0xB8, 0x90, 0x3F, 0xFF)), // ochre
        ("Riff_blau",  "Blaues Riff",    new Color32(0x6E, 0x8C, 0xA0, 0xFF)), // faded blue
        ("Riff_rosa",  "Rotes Riff",     new Color32(0xA4, 0x55, 0x3C, 0xFF)), // rust red
        ("Riff_lila",  "Violettes Riff", new Color32(0x8A, 0x6A, 0x87, 0xFF)), // mauve
    };

    [MenuItem("Riff/Setup Map Landmarks")]
    public static void Setup()
    {
        var report = new List<string>();
        int configured = 0;

        foreach ((string objectName, string displayName, Color color) in _reefs)
        {
            GameObject reef = GameObject.Find(objectName);
            if (reef == null)
            {
                report.Add($"'{objectName}' not found — add MapLandmark by hand if the group was renamed");
                continue;
            }

            MapLandmark landmark = reef.GetComponent<MapLandmark>();
            if (landmark == null) landmark = Undo.AddComponent<MapLandmark>(reef);

            var serialized = new SerializedObject(landmark);
            serialized.FindProperty("_displayName").stringValue = displayName;
            serialized.FindProperty("_mapColor").colorValue = color;
            serialized.ApplyModifiedProperties();

            report.Add($"{objectName} → '{displayName}' ({CountSilhouetteRenderers(reef, out int skipped)} renderers, {skipped} primitives/effects skipped)");
            configured++;
        }

        if (configured > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[MapLandmarkSetup] {configured}/{_reefs.Length} landmarks configured. " +
                  "Run Riff → Bake Reef Map to paint them, then Riff → Setup Inventory Panel.\n  " +
                  string.Join("\n  ", report));
    }

    private static int CountSilhouetteRenderers(GameObject root, out int skipped)
    {
        int used = 0;
        skipped = 0;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (MapLandmark.IsPartOfSilhouette(renderer)) used++;
            else skipped++;
        }
        return used;
    }
}
