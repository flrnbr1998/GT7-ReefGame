using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Riff → Create Example Dialogs: writes the crab's dialog graph (short and practical in tone) and hooks it into
// Assets/Quests/CrabDialog.asset, then creates the story chains of Selma (turtle, wise and calm) and Mira (manta ray,
// poetic) from StoryQuestContent: quest assets, dialog graph and QuestDialog, each only if missing — existing
// assets are never overwritten, deviations from the content definition are reported. Afterwards the QuestCatalog is
// rebuilt from all QuestDialog chains (SaveSystemSetup.BuildQuestCatalog). Changes assets only, never the scene;
// Riff → Setup Animal Quest Givers puts the chains on the animals. Quest texts come from the quest assets
// through the {quest} / {objective} / {reward} placeholders, so one graph serves the whole quest chain.
public static class DialogContentSetup
{
    private const string QuestFolder = "Assets/Quests";
    private const string ZoneMapPath = "Assets/Settings/ReefZoneMap.asset";
    private const string CrabDialogPath = "Assets/Quests/CrabDialog.asset";
    private const string CrabGraphPath = "Assets/Quests/CrabDialogGraph.asset";
    private const string CrabSpeakerName = "Krabbe Kalle";

    public static string DialogPath(StoryChainSpec chain) => $"{QuestFolder}/{chain.DialogAssetName}.asset";

    [MenuItem("Riff/Create Example Dialogs")]
    public static void CreateExampleDialogs()
    {
        CreateCrabDialog();
        var report = new List<string>();
        CreateStoryChain(StoryQuestContent.Turtle, FillTurtleGraph, report);
        CreateStoryChain(StoryQuestContent.MantaRay, FillMantaGraph, report);
        ReportDeviations(StoryQuestContent.Crab, report);
        AssetDatabase.SaveAssets();
        SaveSystemSetup.BuildQuestCatalog(report);
        AssetDatabase.SaveAssets();
        Debug.Log("[DialogContentSetup] Story chains\n  " + string.Join("\n  ", report) +
                  "\nNext: Riff → Setup Animal Quest Givers, then save the scene.");
    }

    private static void CreateCrabDialog()
    {
        var crabDialog = AssetDatabase.LoadAssetAtPath<QuestDialog>(CrabDialogPath);
        if (crabDialog == null)
        {
            Debug.LogError($"[DialogContentSetup] {CrabDialogPath} not found.");
            return;
        }

        var graph = AssetDatabase.LoadAssetAtPath<DialogGraph>(CrabGraphPath);
        if (graph != null && !EditorUtility.DisplayDialog("Create Example Dialogs",
                $"{CrabGraphPath} exists. Overwrite its nodes with the example dialog?", "Overwrite", "Keep"))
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

    private static void CreateStoryChain(StoryChainSpec chain, System.Action<DialogGraph> fill, List<string> report)
    {
        var zoneMap = AssetDatabase.LoadAssetAtPath<ReefZoneMap>(ZoneMapPath);
        var quests = new List<QuestDefinition>();
        foreach (StoryQuestSpec spec in chain.Quests)
        {
            string path = $"{QuestFolder}/{spec.AssetName}.asset";
            var quest = AssetDatabase.LoadAssetAtPath<QuestDefinition>(path);
            if (quest == null)
            {
                quest = ScriptableObject.CreateInstance<QuestDefinition>();
                string zoneId = ZoneFor(spec, zoneMap);
                StoryQuestContent.Apply(spec, quest, zoneId);
                AssetDatabase.CreateAsset(quest, path);
                string zoneNote = !spec.ZoneGeology.HasValue ? string.Empty
                    : string.IsNullOrEmpty(zoneId) ? " (no baked zone of that geology — counts everywhere)"
                    : $" (zone {zoneId})";
                report.Add($"{path} created{zoneNote}");
            }
            else
            {
                report.Add($"{path} kept");
                ReportDeviation(spec, quest, report);
            }
            quests.Add(quest);
        }

        string graphPath = $"{QuestFolder}/{chain.GraphAssetName}.asset";
        var graph = AssetDatabase.LoadAssetAtPath<DialogGraph>(graphPath);
        if (graph == null)
        {
            graph = ScriptableObject.CreateInstance<DialogGraph>();
            fill(graph);
            AssetDatabase.CreateAsset(graph, graphPath);
            report.Add($"{graphPath} created ({graph.nodes.Count} nodes)");
        }
        else report.Add($"{graphPath} kept");

        string dialogPath = DialogPath(chain);
        var dialog = AssetDatabase.LoadAssetAtPath<QuestDialog>(dialogPath);
        if (dialog == null)
        {
            dialog = ScriptableObject.CreateInstance<QuestDialog>();
            dialog.giverName = chain.GiverName;
            dialog.speakerName = chain.SpeakerName;
            dialog.dialogGraph = graph;
            dialog.greetingLines = new string[0];
            dialog.quests = quests.ToArray();
            AssetDatabase.CreateAsset(dialog, dialogPath);
            report.Add($"{dialogPath} created");
        }
        else report.Add($"{dialogPath} kept");
    }

    // Every zone of the geology counts (a single zone is too small to hold 6 pieces of trash); without a baked zone of
    // that geology the quest counts everywhere.
    private static string ZoneFor(StoryQuestSpec spec, ReefZoneMap map)
    {
        if (!spec.ZoneGeology.HasValue || map == null || map.zones == null) return string.Empty;
        foreach (ReefZoneDefinition zone in map.zones)
            if (zone.geology == spec.ZoneGeology.Value) return QuestZoneFilter.ForGeology(spec.ZoneGeology.Value);
        return string.Empty;
    }

    private static void ReportDeviations(StoryChainSpec chain, List<string> report)
    {
        foreach (StoryQuestSpec spec in chain.Quests)
        {
            var quest = AssetDatabase.LoadAssetAtPath<QuestDefinition>($"{QuestFolder}/{spec.AssetName}.asset");
            if (quest == null) report.Add($"{spec.AssetName}: missing");
            else ReportDeviation(spec, quest, report);
        }
    }

    private static void ReportDeviation(StoryQuestSpec spec, QuestDefinition quest, List<string> report)
    {
        CoralType unlock = spec.Unlock ?? CoralType.BubbleCoral;
        if (quest.questId == spec.QuestId && quest.rewardUnlock == unlock) return;
        report.Add($"  ! {quest.name}: questId \"{quest.questId}\" / unlock {quest.rewardUnlock} differ from the " +
                   $"content definition (\"{spec.QuestId}\" / {unlock}) — fix the asset by hand");
    }

    private static void FillTurtleGraph(DialogGraph graph)
    {
        graph.entryAvailable = DialogGraph.DefaultEntryAvailable;
        graph.entryActive = DialogGraph.DefaultEntryActive;
        graph.entryDone = DialogGraph.DefaultEntryDone;
        graph.nodes = new List<DialogNode>
        {
            // ── Quest available ──
            Npc(DialogGraph.DefaultEntryAvailable, DialogCameraShot.OverShoulder,
                "Ah … {player}, ein junger Schwimmer. Bleib einen Moment bei mir.", next: "hub"),
            Npc("hub", DialogCameraShot.NpcCloseUp, "Ich habe viele Gezeiten kommen und gehen sehen. Was führt dich her?",
                options: new[]
                {
                    Option("Wie war das Riff früher?", "info_past"),
                    Option("Kann ich dir helfen?", "offer", condition: DialogConditionType.QuestAvailable),
                    Option("Ich schwimme weiter.", "", DialogAction.EndDialog),
                }),
            Npc("info_past", DialogCameraShot.Wide,
                "Bunt war es. Die Korallen standen wie Wälder, und in jedem Ast wohnte jemand.", next: "info_past_2"),
            Npc("info_past_2", DialogCameraShot.NpcCloseUp,
                "Wälder wachsen langsam nach. Aber sie wachsen, wenn man sie lässt.", next: "hub"),
            Npc("offer", DialogCameraShot.NpcCloseUp,
                "Geduld ist meine Stärke, doch das Riff hat keine mehr. {quest}\nZiel: {objective}", options: new[]
                {
                    Option("Ich kümmere mich darum.", "accepted", DialogAction.StartCurrentQuest),
                    Option("Was bekomme ich dafür?", "reward"),
                    Option("Ein andermal.", "later"),
                }),
            Npc("reward", DialogCameraShot.NpcCloseUp, "Das Meer vergisst keine Hilfe. {reward}", options: new[]
            {
                Option("Ich kümmere mich darum.", "accepted", DialogAction.StartCurrentQuest),
                Option("Ein andermal.", "later"),
            }),
            Npc("accepted", DialogCameraShot.OverShoulder, "Gut. Lass dir Zeit – nur nicht zu viel."),
            Npc("later", DialogCameraShot.NpcCloseUp, "Die Strömung bringt dich schon zurück zu mir."),

            // ── Quest active ──
            Npc(DialogGraph.DefaultEntryActive, DialogCameraShot.OverShoulder,
                "Du bist zurück. Wie weit bist du? {objective}", options: new[]
                {
                    Option("Erinnere mich, worum es ging.", "recap"),
                    Option("Ich mache weiter.", "", DialogAction.EndDialog),
                }),
            Npc("recap", DialogCameraShot.NpcCloseUp, "{quest} Ein Schritt nach dem anderen."),

            // ── Chain done ──
            Npc(DialogGraph.DefaultEntryDone, DialogCameraShot.Wide,
                "Sieh nur, wie das Licht wieder durch die Äste fällt.", next: "done_player"),
            Player("done_player", DialogCameraShot.PlayerCloseUp, "Es ist schöner geworden.", next: "done_end"),
            Npc("done_end", DialogCameraShot.NpcCloseUp,
                "Weiter draußen zieht ein Mantarochen seine Kreise. Wenn das Riff aufblüht, wird sie dich finden."),
        };
    }

    private static void FillMantaGraph(DialogGraph graph)
    {
        graph.entryAvailable = DialogGraph.DefaultEntryAvailable;
        graph.entryActive = DialogGraph.DefaultEntryActive;
        graph.entryDone = DialogGraph.DefaultEntryDone;
        graph.nodes = new List<DialogNode>
        {
            // ── Quest available ──
            Npc(DialogGraph.DefaultEntryAvailable, DialogCameraShot.Wide,
                "{player} … ich habe dich schon von weitem gespürt – wie ein Lied im Wasser.", next: "hub"),
            Npc("hub", DialogCameraShot.NpcCloseUp, "Das Riff atmet wieder. Hörst du es?", options: new[]
            {
                Option("Woher kommst du?", "info_from"),
                Option("Was kann ich tun?", "offer", condition: DialogConditionType.QuestAvailable),
                Option("Leb wohl.", "", DialogAction.EndDialog),
            }),
            Npc("info_from", DialogCameraShot.Wide,
                "Aus dem offenen Blau. Ich komme nur dorthin, wo das Wasser klar genug ist, die Sonne zu tragen.",
                next: "hub"),
            Npc("offer", DialogCameraShot.NpcCloseUp,
                "Webe mit mir am Riff, Faden um Faden. {quest}\nZiel: {objective}", options: new[]
                {
                    Option("Ich webe mit.", "accepted", DialogAction.StartCurrentQuest),
                    Option("Und was schenkt mir das Meer?", "reward"),
                    Option("Noch nicht.", "later"),
                }),
            Npc("reward", DialogCameraShot.NpcCloseUp, "Etwas, das selten geworden ist. {reward}", options: new[]
            {
                Option("Ich webe mit.", "accepted", DialogAction.StartCurrentQuest),
                Option("Noch nicht.", "later"),
            }),
            Npc("accepted", DialogCameraShot.Wide, "Dann lass uns sehen, wie weit die Strömung uns trägt."),
            Npc("later", DialogCameraShot.NpcCloseUp, "Das Meer ist geduldig. Ich bin es auch."),

            // ── Quest active ──
            Npc(DialogGraph.DefaultEntryActive, DialogCameraShot.OverShoulder,
                "Ich sehe deine Spur im Sand. {objective}", options: new[]
                {
                    Option("Worum ging es noch gleich?", "recap"),
                    Option("Ich schwimme weiter.", "", DialogAction.EndDialog),
                }),
            Npc("recap", DialogCameraShot.NpcCloseUp, "{quest} Folge dem Licht."),

            // ── Chain done ──
            Npc(DialogGraph.DefaultEntryDone, DialogCameraShot.Wide,
                "Rot leuchtet es jetzt zwischen den Felsen – wie damals, als ich jung war.", next: "done_player"),
            Player("done_player", DialogCameraShot.PlayerCloseUp, "Wir haben es zusammen geschafft.", next: "done_end"),
            Npc("done_end", DialogCameraShot.NpcCloseUp,
                "Das Riff wird nie ganz fertig sein. Aber es wird nie wieder allein sein."),
        };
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
