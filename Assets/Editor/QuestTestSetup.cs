using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class QuestTestSetup
{
    private const string QuestFolder = "Assets/Quests";
    private const string NpcName = "QuestNpc_Test";
    private const float NpcDistance = 4f;

    private static readonly List<string> _created = new List<string>();
    private static readonly List<string> _reused = new List<string>();

    [MenuItem("Riff/Create Test Quests")]
    public static void CreateTestQuests()
    {
        _created.Clear();
        _reused.Clear();

        if (!AssetDatabase.IsValidFolder(QuestFolder))
            AssetDatabase.CreateFolder("Assets", "Quests");

        QuestDefinition trashQuest = LoadOrCreate<QuestDefinition>("Crab_01_Trash");
        trashQuest.questId = "crab_01";
        trashQuest.questType = QuestType.TrashZoneClear;
        trashQuest.targetAmount = 3;
        trashQuest.displayText = "Sammle 3 Müllteile ein.";
        trashQuest.rewardUnlock = CoralType.BubbleCoral;
        trashQuest.rewardText = "Gut. Das Wasser wird klarer.";

        QuestDefinition coralQuest = LoadOrCreate<QuestDefinition>("Crab_02_Coral");
        coralQuest.questId = "crab_02";
        coralQuest.questType = QuestType.CoralPlant;
        coralQuest.targetAmount = 2;
        coralQuest.displayText = "Pflanze 2 Korallen.";
        coralQuest.rewardUnlock = CoralType.RandomCoral;
        coralQuest.rewardText = "RandomCoral freigeschaltet!";

        QuestDefinition wellnessQuest = LoadOrCreate<QuestDefinition>("Crab_03_Wellness");
        wellnessQuest.questId = "crab_03";
        wellnessQuest.questType = QuestType.WellnessHold;
        wellnessQuest.targetAmount = 10;
        wellnessQuest.wellnessThreshold = 1.05f;
        wellnessQuest.displayText = "Halte Wellness über 1.05 für 10 Sekunden.";
        wellnessQuest.rewardUnlock = CoralType.TreeCoral;
        wellnessQuest.rewardText = "TreeCoral freigeschaltet!";

        QuestDialog dialog = LoadOrCreate<QuestDialog>("CrabDialog");
        dialog.greetingLines = new[] { "Hey. Hier sieht's übel aus.", "Weiter so.", "Fast geschafft." };
        dialog.quests = new[] { trashQuest, coralQuest, wellnessQuest };

        foreach (Object asset in new Object[] { trashQuest, coralQuest, wellnessQuest, dialog })
            EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();

        SetupNpc(dialog);

        Debug.Log($"[QuestTestSetup] Created: {Describe(_created)} | Reused: {Describe(_reused)}. Save the scene with Ctrl+S.");
    }

    private static T LoadOrCreate<T>(string assetName) where T : ScriptableObject
    {
        string path = $"{QuestFolder}/{assetName}.asset";
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null)
        {
            _reused.Add(assetName);
            return asset;
        }

        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        _created.Add(assetName);
        return asset;
    }

    private static void SetupNpc(QuestDialog dialog)
    {
        GameObject npc = GameObject.Find(NpcName);
        if (npc == null)
        {
            npc = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            npc.name = NpcName;
            npc.transform.position = FindNpcPosition();
            Undo.RegisterCreatedObjectUndo(npc, "Create Test Quest NPC");
            _created.Add(NpcName);
        }
        else
        {
            _reused.Add(NpcName);
        }

        QuestNpcHandler handler = npc.GetComponent<QuestNpcHandler>();
        if (handler == null) handler = Undo.AddComponent<QuestNpcHandler>(npc);

        var serializedHandler = new SerializedObject(handler);
        serializedHandler.FindProperty("_dialog").objectReferenceValue = dialog;
        serializedHandler.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(npc.scene);
        Selection.activeGameObject = npc;
    }

    private static Vector3 FindNpcPosition()
    {
        GameObject player = GameObject.FindWithTag("Player");
        if (player == null)
        {
            Debug.LogWarning("[QuestTestSetup] No object tagged 'Player' found — NPC placed at origin.");
            return Vector3.zero;
        }

        Vector3 forward = player.transform.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;

        Vector3 position = player.transform.position + forward.normalized * NpcDistance;

        Terrain terrain = Terrain.activeTerrain;
        // Capsule pivot is at its center, so lift it by half its 2 m height.
        if (terrain != null)
            position.y = terrain.SampleHeight(position) + terrain.transform.position.y + 1f;

        return position;
    }

    private static string Describe(List<string> names) =>
        names.Count == 0 ? "nothing" : string.Join(", ", names);
}
