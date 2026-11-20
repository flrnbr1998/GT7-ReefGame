using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Riff → Create Example Dialogs: writes the crab's dialog graph (short and practical in tone) and hooks it into
// Assets/Quests/CrabDialog.asset. Changes assets only, never the scene. Quest texts come from the quest assets
// through the {quest} / {objective} / {reward} placeholders, so the graph serves the whole quest chain.
public static class DialogContentSetup
{
    private const string CrabDialogPath = "Assets/Quests/CrabDialog.asset";
    private const string CrabGraphPath = "Assets/Quests/CrabDialogGraph.asset";
    private const string CrabSpeakerName = "Krabbe Kalle";

    [MenuItem("Riff/Create Example Dialogs")]
    public static void CreateExampleDialogs()
    {
        var crabDialog = AssetDatabase.LoadAssetAtPath<QuestDialog>(CrabDialogPath);
        if (crabDialog == null)
        {
            Debug.LogError($"[DialogContentSetup] {CrabDialogPath} not found.");
            return;
        }

        var graph = AssetDatabase.LoadAssetAtPath<DialogGraph>(CrabGraphPath);
        if (graph != null && !EditorUtility.DisplayDialog("Create Example Dialogs",
                $"{CrabGraphPath} exists. Overwrite its nodes with the example dialog?", "Overwrite", "Cancel"))
            return;

        if (graph == null)
        {
            graph = ScriptableObject.CreateInstance<DialogGraph>();
            AssetDatabase.CreateAsset(graph, CrabGraphPath);
        }

        Undo.RecordObject(graph, "Create Example Dialogs");
        FillCrabGraph(graph);
        EditorUtility.SetDirty(graph);

        Undo.RecordObject(crabDialog, "Create Example Dialogs");
        crabDialog.dialogGraph = graph;
        if (string.IsNullOrEmpty(crabDialog.speakerName)) crabDialog.speakerName = CrabSpeakerName;
        EditorUtility.SetDirty(crabDialog);

        AssetDatabase.SaveAssets();
        Selection.activeObject = graph;
        Debug.Log($"[DialogContentSetup] {graph.nodes.Count} nodes written to {CrabGraphPath} and assigned to {CrabDialogPath}." +
                  (Object.FindObjectOfType<DialogController>() == null
                      ? " The open scene has no dialog UI yet — run Riff → Setup Dialog UI, until then the crab keeps the old quest label."
                      : string.Empty));
    }

    private static void FillCrabGraph(DialogGraph graph)
    {
        graph.entryAvailable = DialogGraph.DefaultEntryAvailable;
        graph.entryActive = DialogGraph.DefaultEntryActive;
        graph.entryDone = DialogGraph.DefaultEntryDone;
        graph.nodes = new List<DialogNode>
        {
            // ── Quest available ──
            Npc(DialogGraph.DefaultEntryAvailable, DialogCameraShot.OverShoulder,
                "He, du da! Pass auf, wo du hinschwimmst.", next: "hub"),
            Npc("hub", DialogCameraShot.NpcCloseUp, "Also? Was willst du?", options: new[]
            {
                Option("Was ist hier passiert?", "info_what"),
                Option("Kann ich helfen?", "offer", condition: DialogConditionType.QuestAvailable),
                Option("Mach's gut.", "", DialogAction.EndDialog),
            }),
            Npc("info_what", DialogCameraShot.NpcCloseUp,
                "Müll. Becher, Strohhalme, ganze Fässer. Die Korallen bleichen aus, die Fische hauen ab.",
                next: "info_what_2"),
            Npc("info_what_2", DialogCameraShot.Wide,
                "Wenn keiner aufräumt, ist hier bald nur noch Sand.", next: "hub"),
            Npc("offer", DialogCameraShot.NpcCloseUp,
                "Du willst anpacken? Gut. {quest}\nZiel: {objective}", options: new[]
                {
                    Option("Ich mach's.", "accepted", DialogAction.StartCurrentQuest),
                    Option("Später vielleicht.", "later"),
                }),
            Npc("accepted", DialogCameraShot.OverShoulder, "Na also. Ich zähl mit. Danach: {reward}"),
            Npc("later", DialogCameraShot.NpcCloseUp, "Hm. Der Müll wartet nicht auf dich."),

            // ── Quest active ──
            Npc(DialogGraph.DefaultEntryActive, DialogCameraShot.OverShoulder,
                "Und? Stand: {objective}.", options: new[]
                {
                    Option("Was war nochmal zu tun?", "recap"),
                    Option("Bin dran.", "", DialogAction.EndDialog),
                }),
            Npc("recap", DialogCameraShot.NpcCloseUp, "{quest} Nicht trödeln."),

            // ── Chain done ──
            Npc(DialogGraph.DefaultEntryDone, DialogCameraShot.Wide,
                "Sieh dir das an. Sauber. Hätte ich nicht gedacht.", next: "done_player"),
            Player("done_player", DialogCameraShot.PlayerCloseUp, "War doch selbstverständlich.", next: "done_end"),
            Npc("done_end", DialogCameraShot.NpcCloseUp, "Pass trotzdem auf, wo du hinschwimmst."),
        };
    }

    private static DialogNode Npc(string id, DialogCameraShot shot, string text, string next = "",
                                  DialogOption[] options = null) =>
        Node(id, DialogSpeaker.Npc, shot, text, next, options);

    private static DialogNode Player(string id, DialogCameraShot shot, string text, string next = "") =>
        Node(id, DialogSpeaker.Player, shot, text, next, null);

    private static DialogNode Node(string id, DialogSpeaker speaker, DialogCameraShot shot, string text,
                                   string next, DialogOption[] options) => new DialogNode
    {
        id = id,
        speaker = speaker,
        cameraShot = shot,
        text = text,
        next = next,
        allowCancel = true,
        options = options != null ? new List<DialogOption>(options) : new List<DialogOption>(),
    };

    private static DialogOption Option(string text, string target, DialogAction action = DialogAction.None,
                                       DialogConditionType condition = DialogConditionType.Always) => new DialogOption
    {
        text = text,
        targetNodeId = target,
        action = action,
        condition = new DialogCondition { type = condition },
    };
}
