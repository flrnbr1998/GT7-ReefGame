using System;
using System.Collections.Generic;
using UnityEngine;

// Shared fakes and builders for the procedural quest tests.
internal sealed class FakeReefZone : IReefZone
{
    public string ZoneId { get; set; } = "sandbank_n";
    public string DisplayName { get; set; } = "Nördliche Sandbank";
    public ReefGeology Geology { get; set; } = ReefGeology.Sandbank;
    public string GeologyName => ReefGeologyNames.DisplayName(Geology);
    public Vector3 Center => Vector3.zero;
    public Vector3 LabelPosition => Vector3.zero;
    public float Area { get; set; } = 10000f;
    public float AverageDepth { get; set; } = 8f;
    public Color MapColor => Color.white;
    public int TrashCount { get; set; }
    public float Cleanliness { get; set; } = 1f;
    public ReefZoneCleanlinessLevel CleanlinessLevel => ReefZoneCleanliness.Level(Cleanliness, TrashCount);
}

internal sealed class FakeReefConditionSource : IReefConditionSource
{
    public readonly List<FakeReefZone> Zones = new List<FakeReefZone>();
    public readonly List<LyingTrash> Trash = new List<LyingTrash>();
    public int Captures;

    public ReefConditionSnapshot Capture()
    {
        Captures++;
        return ReefConditionSnapshot.Capture(Zones, Trash, 1f);
    }

    public FakeReefZone AddZone(string zoneId, int trashCount, float cleanliness, ReefGeology geology = ReefGeology.Sandbank)
    {
        var zone = new FakeReefZone
        {
            ZoneId = zoneId, DisplayName = zoneId, Geology = geology, TrashCount = trashCount, Cleanliness = cleanliness,
        };
        Zones.Add(zone);
        return zone;
    }

    public void AddTrash(string trashId, int count, string zoneId = "")
    {
        for (int i = 0; i < count; i++) Trash.Add(new LyingTrash(trashId, zoneId));
    }

    public void RemoveTrash(string trashId, int count)
    {
        for (int i = Trash.Count - 1; i >= 0 && count > 0; i--)
            if (TrashId.Matches(Trash[i].TrashId, trashId)) { Trash.RemoveAt(i); count--; }
    }
}

internal sealed class ProceduralTestAssets : IDisposable
{
    private readonly List<ScriptableObject> _created = new List<ScriptableObject>();

    public QuestDefinition NewQuest()
    {
        var quest = ScriptableObject.CreateInstance<QuestDefinition>();
        _created.Add(quest);
        return quest;
    }

    public QuestDefinition Quest(string id, QuestType type, int target, QuestOrigin origin = QuestOrigin.Story,
        string trashTag = "", string zoneId = "")
    {
        QuestDefinition quest = NewQuest();
        quest.questId = id;
        quest.questType = type;
        quest.targetAmount = target;
        quest.origin = origin;
        quest.trashTag = trashTag;
        quest.zoneId = zoneId;
        return quest;
    }

    // Thresholds spelled out so the tests do not depend on the asset defaults.
    public ProceduralQuestConfig Config()
    {
        var config = ScriptableObject.CreateInstance<ProceduralQuestConfig>();
        config.checkInterval = 10f;
        config.globalOfferSpacing = 30f;
        config.offerLifetime = 180f;
        config.sourceCooldown = 120f;
        config.declineCooldown = 240f;
        config.zoneMinTrash = 4;
        config.zoneMaxCleanliness = 0.5f;
        config.zoneTargetFraction = 0.75f;
        config.zoneMinTarget = 3;
        config.zoneMaxTarget = 8;
        config.floodMinCount = 4;
        config.floodShareFactor = 1.75f;
        config.floodAbsoluteCount = 12;
        config.floodTargetFraction = 0.6f;
        config.floodMinTarget = 3;
        config.floodMaxTarget = 6;
        config.rewardTiers = new List<SeedlingRewardTier>
        {
            new SeedlingRewardTier { minTarget = 0, seedlings = 1 },
            new SeedlingRewardTier { minTarget = 4, seedlings = 2 },
            new SeedlingRewardTier { minTarget = 6, seedlings = 3 },
        };
        config.rewardCoralTypes = new List<CoralType> { CoralType.BubbleCoral, CoralType.TreeCoral, CoralType.RedCoral };
        config.zoneGivers = new List<GeologyGiver>
        {
            new GeologyGiver { geology = ReefGeology.Sandbank, giver = AnimalType.Crab },
            new GeologyGiver { geology = ReefGeology.ReefFringe, giver = AnimalType.Turtle },
        };
        config.defaultZoneGiver = AnimalType.MantaRay;
        config.floodGiver = AnimalType.Turtle;
        _created.Add(config);
        return config;
    }

    public void Dispose()
    {
        foreach (ScriptableObject asset in _created) UnityEngine.Object.DestroyImmediate(asset);
        _created.Clear();
    }
}
