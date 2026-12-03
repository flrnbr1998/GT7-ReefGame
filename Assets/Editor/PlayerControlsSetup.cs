using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Riff → Setup Player Controls: third-person swimming with mouse look (idempotent, run with Riff.unity open).
//   • Assets/Settings/PlayerControlConfig.asset (created once, never overwritten) → GameLifetimeScope._playerControlConfig
//   • MainCamera taken out of FishPlayer (world pose kept) + PlayerCameraRig (follow camera)
//   • the player's own model (turtle Variant instance) loses movement + quest giver scripts and its labels
//   • Crosshair (CrosshairView) in the centre of the HUD canvas — replaced on every run
//   • PlayerAnimalCatalog: the crab walks on the ground (grounded)
// Save the scene afterwards.
public static class PlayerControlsSetup
{
    private const string ConfigPath = "Assets/Settings/PlayerControlConfig.asset";
    private const string CrosshairName = "Crosshair";
    private const float CrosshairSize = 7f;

    [MenuItem("Riff/Setup Player Controls")]
    public static void Setup()
    {
        var report = new List<string>();
        PlayerControlConfig config = EnsureConfig(report);

        PlayerController player = Object.FindObjectOfType<PlayerController>(true);
        if (player == null)
        {
            Debug.LogError("[PlayerControlsSetup] No PlayerController in the open scene — open Riff.unity first.");
            return;
        }

        AssignConfig(config, report);
        SetupCamera(player, report);
        StripOwnModel(player, report);
        SetupCrosshair(report);
        MarkCrabGrounded(report);
        WarnFreeCam(report);

        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Debug.Log("[PlayerControlsSetup] Done — save the scene.\n  • " + string.Join("\n  • ", report));
    }

    private static PlayerControlConfig EnsureConfig(List<string> report)
    {
        var config = AssetDatabase.LoadAssetAtPath<PlayerControlConfig>(ConfigPath);
        if (config != null)
        {
            report.Add($"{ConfigPath} kept");
            return config;
        }
        config = ScriptableObject.CreateInstance<PlayerControlConfig>();
        AssetDatabase.CreateAsset(config, ConfigPath);
        AssetDatabase.SaveAssets();
        report.Add($"{ConfigPath} created");
        return config;
    }

    private static void AssignConfig(PlayerControlConfig config, List<string> report)
    {
        GameLifetimeScope scope = Object.FindObjectOfType<GameLifetimeScope>(true);
        if (scope == null)
        {
            report.Add("no GameLifetimeScope in the open scene — config NOT assigned");
            return;
        }
        var serialized = new SerializedObject(scope);
        SerializedProperty property = serialized.FindProperty("_playerControlConfig");
        if (property.objectReferenceValue == config)
        {
            report.Add("GameLifetimeScope already uses the config");
            return;
        }
        property.objectReferenceValue = config;
        serialized.ApplyModifiedProperties();
        report.Add("config assigned to the GameLifetimeScope");
    }

    private static void SetupCamera(PlayerController player, List<string> report)
    {
        Camera camera = Camera.main;
        if (camera == null) camera = player.GetComponentInChildren<Camera>(true);
        if (camera == null)
        {
            report.Add("no main camera found — PlayerCameraRig NOT added");
            return;
        }

        if (camera.transform.parent != null)
        {
            Undo.SetTransformParent(camera.transform, null, "Detach main camera");
            report.Add($"{camera.name} taken out of {player.name} (UnderwaterCameraEffect, MarineSnowRenderer and the AudioListener stay on it)");
        }

        PlayerCameraRig rig = camera.GetComponent<PlayerCameraRig>();
        if (rig == null)
        {
            rig = Undo.AddComponent<PlayerCameraRig>(camera.gameObject);
            report.Add($"PlayerCameraRig added to {camera.name}");
        }
        var serialized = new SerializedObject(rig);
        serialized.FindProperty("_player").objectReferenceValue = player;
        serialized.ApplyModifiedProperties();
    }

    // The fish's model is a turtle prefab instance: its TurtleMovement was removed by hand before, the quest giver
    // came later with Setup Animal Quest Givers. Removed here as instance overrides; labels are only switched off
    // (children of a prefab instance cannot be deleted). PlayerAvatar strips the same at runtime anyway.
    internal static void StripOwnModel(PlayerController player, List<string> report)
    {
        Camera camera = Camera.main;
        foreach (Transform part in player.transform)
        {
            if (camera != null && camera.transform.IsChildOf(part)) continue;
            int removed = 0;
            foreach (AnimalQuestGiver giver in part.GetComponentsInChildren<AnimalQuestGiver>(true)) { Undo.DestroyObjectImmediate(giver); removed++; }
            foreach (QuestNpcHandler npc in part.GetComponentsInChildren<QuestNpcHandler>(true)) { Undo.DestroyObjectImmediate(npc); removed++; }
            foreach (AnimalMovementBase movement in part.GetComponentsInChildren<AnimalMovementBase>(true)) { Undo.DestroyObjectImmediate(movement); removed++; }

            int hidden = 0;
            foreach (Transform child in part.GetComponentsInChildren<Transform>(true))
            {
                if (!IsRigChild(child.name) || !child.gameObject.activeSelf) continue;
                Undo.RecordObject(child.gameObject, "Hide quest rig");
                child.gameObject.SetActive(false);
                hidden++;
            }
            if (removed > 0 || hidden > 0)
                report.Add($"player model {part.name}: {removed} gameplay script(s) removed, {hidden} quest label(s) switched off");
        }
    }

    private static bool IsRigChild(string name) =>
        name == QuestGiverRig.LookTargetName || name == QuestGiverRig.LabelName ||
        name == QuestGiverRig.CourierLabelName || name == QuestGiverRig.AlertName;

    private static void SetupCrosshair(List<string> report)
    {
        HUDController hud = Object.FindObjectOfType<HUDController>(true);
        Canvas canvas = hud != null ? hud.GetComponentInParent<Canvas>() : null;
        if (canvas == null && hud != null) canvas = hud.GetComponentInChildren<Canvas>();
        if (canvas == null)
        {
            report.Add("no HUD canvas — crosshair NOT built");
            return;
        }

        var root = (RectTransform)canvas.rootCanvas.transform;
        Transform existing = root.Find(CrosshairName);
        if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);

        var go = new GameObject(CrosshairName, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(CrosshairView));
        Undo.RegisterCreatedObjectUndo(go, "Create crosshair");
        var rect = (RectTransform)go.transform;
        rect.SetParent(root, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(CrosshairSize, CrosshairSize);

        var image = go.GetComponent<Image>();
        image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        image.color = new Color(1f, 1f, 1f, 0.75f);
        image.raycastTarget = false;
        var outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0.08f, 0.12f, 0.55f);
        outline.effectDistance = new Vector2(1f, -1f);
        report.Add("crosshair built in the centre of the HUD canvas (behind every panel)");
    }

    private static void MarkCrabGrounded(List<string> report)
    {
        PlayerAnimalCatalog catalog = PlayerAnimalCatalog.Load();
        if (catalog == null)
        {
            report.Add("no PlayerAnimalCatalog in Resources — run Riff → Setup Save System; the crab swims until then");
            return;
        }
        bool changed = false;
        foreach (PlayerAnimalCatalog.Entry entry in catalog.entries)
        {
            if (entry == null) continue;
            bool grounded = entry.animal == PlayerAnimal.Crab;
            if (entry.grounded == grounded) continue;
            entry.grounded = grounded;
            changed = true;
        }
        if (!changed)
        {
            report.Add("PlayerAnimalCatalog: crab already grounded");
            return;
        }
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        report.Add("PlayerAnimalCatalog: crab walks on the ground, all others swim");
    }

    private static void WarnFreeCam(List<string> report)
    {
        foreach (FreeCam freeCam in Object.FindObjectsOfType<FreeCam>(true))
            report.Add($"WARNING: FreeCam on {freeCam.name} locks the cursor itself — disable it in this scene");
    }
}
