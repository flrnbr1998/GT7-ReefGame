using System.Collections.Generic;
using System.Linq;

// One story quest as data. Riff → Create Example Dialogs turns missing ones into QuestDefinition assets;
// tests check the unlock distribution against this definition.
public sealed class StoryQuestSpec
{
    public string QuestId;
    public string AssetName;
    public string DisplayText;
    public QuestType Type;
    public int Target;
    public string TrashId = string.Empty;
    public bool AnyCoralType = true;
    public CoralType CoralType = CoralType.BubbleCoral;
    // Zone quests pick the largest baked zone of this geology; without a zone map they count everywhere.
    public ReefGeology? ZoneGeology;
    public float WellnessThreshold = 1.3f;
    public CoralType? Unlock;
    public CoralType SeedlingType = CoralType.BubbleCoral;
    public int SeedlingAmount;
    public string RewardText;
}

public sealed class StoryChainSpec
{
    public AnimalType Giver;
    public string GiverName;
    public string SpeakerName;
    public string DialogAssetName;
    public string GraphAssetName;
    public IReadOnlyList<StoryQuestSpec> Quests;
}

// The story chains are the thread through the endless game: every coral except the start coral is unlocked by
// exactly one story quest, and each unlock comes with seedlings so the new coral can be planted right away.
public static class StoryQuestContent
{
    public static readonly StoryChainSpec Crab = new StoryChainSpec
    {
        Giver = AnimalType.Crab,
        GiverName = "Krabbe",
        SpeakerName = "Krabbe Kalle",
        DialogAssetName = "CrabDialog",
        GraphAssetName = "CrabDialogGraph",
        Quests = new[]
        {
            new StoryQuestSpec
            {
                QuestId = "crab_01", AssetName = "Crab_01_Trash", DisplayText = "Sammle 3 Müllteile ein.",
                Type = QuestType.TrashZoneClear, Target = 3,
                Unlock = CoralType.RandomCoral, SeedlingType = CoralType.RandomCoral, SeedlingAmount = 3,
                RewardText = "Wildkoralle freigeschaltet + 3 Setzlinge",
            },
            new StoryQuestSpec
            {
                QuestId = "crab_02", AssetName = "Crab_02_Coral", DisplayText = "Pflanze 2 Korallen.",
                Type = QuestType.CoralPlant, Target = 2,
                SeedlingType = CoralType.BubbleCoral, SeedlingAmount = 3,
                RewardText = "3 Blasenkoralle-Setzlinge",
            },
            new StoryQuestSpec
            {
                QuestId = "crab_03", AssetName = "Crab_03_Wellness", DisplayText = "Halte Wellness über 1.05 für 10 Sekunden.",
                Type = QuestType.WellnessHold, Target = 10, WellnessThreshold = 1.05f,
                SeedlingType = CoralType.RandomCoral, SeedlingAmount = 2,
                RewardText = "2 Wildkoralle-Setzlinge",
            },
        },
    };

    public static readonly StoryChainSpec Turtle = new StoryChainSpec
    {
        Giver = AnimalType.Turtle,
        GiverName = "Schildkröte",
        SpeakerName = "Schildkröte Selma",
        DialogAssetName = "TurtleDialog",
        GraphAssetName = "TurtleDialogGraph",
        Quests = new[]
        {
            new StoryQuestSpec
            {
                QuestId = "turtle_01", AssetName = "Turtle_01_Straws",
                DisplayText = "Strohhalme verfangen sich im Seegras. Sammle 4 Strohhalme.",
                Type = QuestType.TrashTypeCollect, Target = 4, TrashId = "strohhalm",
                Unlock = CoralType.TreeCoral, SeedlingType = CoralType.TreeCoral, SeedlingAmount = 3,
                RewardText = "Baumkoralle freigeschaltet + 3 Setzlinge",
            },
            new StoryQuestSpec
            {
                QuestId = "turtle_02", AssetName = "Turtle_02_TreeCorals",
                DisplayText = "Pflanze 3 Baumkorallen – in ihren Ästen finden Jungfische Schutz.",
                Type = QuestType.CoralPlant, Target = 3, AnyCoralType = false, CoralType = CoralType.TreeCoral,
                SeedlingType = CoralType.BubbleCoral, SeedlingAmount = 4,
                RewardText = "4 Blasenkoralle-Setzlinge",
            },
            new StoryQuestSpec
            {
                QuestId = "turtle_03", AssetName = "Turtle_03_Fringe",
                DisplayText = "Der Riffsaum ist die Kinderstube des Riffs. Sammle dort 6 Müllteile.",
                Type = QuestType.TrashZoneClear, Target = 6, ZoneGeology = ReefGeology.ReefFringe,
                Unlock = CoralType.StaghornCoral, SeedlingType = CoralType.StaghornCoral, SeedlingAmount = 3,
                RewardText = "Geweihkoralle freigeschaltet + 3 Setzlinge",
            },
        },
    };

    public static readonly StoryChainSpec MantaRay = new StoryChainSpec
    {
        Giver = AnimalType.MantaRay,
        GiverName = "Mantarochen",
        SpeakerName = "Mantarochen Mira",
        DialogAssetName = "MantaDialog",
        GraphAssetName = "MantaDialogGraph",
        Quests = new[]
        {
            new StoryQuestSpec
            {
                QuestId = "manta_01", AssetName = "Manta_01_Hold",
                DisplayText = "Halte das Riff 60 Sekunden lang bei Wellness 1,65.",
                Type = QuestType.WellnessHold, Target = 60, WellnessThreshold = 1.65f,
                SeedlingType = CoralType.StaghornCoral, SeedlingAmount = 3,
                RewardText = "3 Geweihkoralle-Setzlinge",
            },
            new StoryQuestSpec
            {
                QuestId = "manta_02", AssetName = "Manta_02_Garden",
                DisplayText = "Pflanze 5 Korallen, gleich welcher Art.",
                Type = QuestType.CoralPlant, Target = 5,
                SeedlingType = CoralType.TreeCoral, SeedlingAmount = 3,
                RewardText = "3 Baumkoralle-Setzlinge",
            },
            new StoryQuestSpec
            {
                QuestId = "manta_03", AssetName = "Manta_03_Barrels",
                DisplayText = "Die schweren Fässer vergiften den Grund. Sammle 3 Fässer.",
                Type = QuestType.TrashTypeCollect, Target = 3, TrashId = "fass",
                Unlock = CoralType.RedCoral, SeedlingType = CoralType.RedCoral, SeedlingAmount = 2,
                RewardText = "Rote Koralle freigeschaltet + 2 Setzlinge",
            },
        },
    };

    public static readonly IReadOnlyList<StoryChainSpec> Chains = new[] { Crab, Turtle, MantaRay };

    public static IEnumerable<StoryQuestSpec> AllQuests => Chains.SelectMany(c => c.Quests);

    public static IEnumerable<StoryQuestSpec> QuestsUnlocking(CoralType type) =>
        AllQuests.Where(q => q.Unlock == type);

    public static StoryChainSpec ChainFor(AnimalType giver) => Chains.FirstOrDefault(c => c.Giver == giver);

    // Copies a spec into a quest asset. zoneId comes from the baked zone map (empty = everywhere).
    public static void Apply(StoryQuestSpec spec, QuestDefinition quest, string zoneId)
    {
        quest.questId = spec.QuestId;
        quest.displayText = spec.DisplayText;
        quest.questType = spec.Type;
        quest.origin = QuestOrigin.Story;
        quest.targetAmount = spec.Target;
        quest.trashTag = spec.TrashId ?? string.Empty;
        quest.anyCoralType = spec.AnyCoralType;
        quest.coralType = spec.CoralType;
        quest.zoneId = zoneId ?? string.Empty;
        quest.wellnessThreshold = spec.WellnessThreshold;
        quest.rewardUnlock = spec.Unlock ?? CoralType.BubbleCoral;
        quest.rewardSeedlingType = spec.SeedlingType;
        quest.rewardSeedlingAmount = spec.SeedlingAmount;
        quest.rewardText = spec.RewardText;
    }
}
