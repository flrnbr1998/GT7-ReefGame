using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class SeedlingRewardTier
{
    [Tooltip("Smallest quest target amount this tier applies to.")]
    public int minTarget;
    public int seedlings = 1;
}

[Serializable]
public class GeologyGiver
{
    public ReefGeology geology;
    public AnimalType giver;
}

// Rules, thresholds and reward tables for the quests generated from the reef state (ProceduralQuestGenerator,
// ProceduralQuestDirector). Created by Riff → Setup Procedural Quests; without an asset the defaults below apply.
[CreateAssetMenu(fileName = "ProceduralQuestConfig", menuName = "Riff/Procedural Quest Config")]
public class ProceduralQuestConfig : ScriptableObject
{
    [Header("Director")]
    [Tooltip("Seconds between two looks at the reef for a new offer.")]
    public float checkInterval = 10f;
    [Tooltip("Minimum seconds between two offers, whatever caused them.")]
    public float globalOfferSpacing = 30f;
    [Tooltip("An offer nobody accepts is withdrawn after this many seconds.")]
    public float offerLifetime = 180f;
    [Tooltip("The same zone / trash type is not offered again for this long after its offer ended.")]
    public float sourceCooldown = 120f;
    [Tooltip("Like sourceCooldown, after the player declined the offer.")]
    public float declineCooldown = 240f;

    [Header("Zone cleanup (TrashZoneClear)")]
    [Tooltip("At least this much trash must lie in the zone.")]
    public int zoneMinTrash = 4;
    [Tooltip("Only zones at or below this Cleanliness (ReefZoneCleanliness, 0..1) are candidates.")]
    [Range(0f, 1f)] public float zoneMaxCleanliness = 0.5f;
    [Tooltip("Target = this share of the trash lying in the zone, clamped to min/max and never above what lies there.")]
    [Range(0f, 1f)] public float zoneTargetFraction = 0.75f;
    public int zoneMinTarget = 3;
    public int zoneMaxTarget = 8;

    [Header("Trash flood (TrashTypeCollect)")]
    [Tooltip("At least this many pieces of the type must lie in the reef.")]
    public int floodMinCount = 4;
    [Tooltip("Flood when the type's share of all lying trash is at least this factor × the average share per type …")]
    public float floodShareFactor = 1.75f;
    [Tooltip("… or when at least this many pieces of it lie around, whatever the share.")]
    public int floodAbsoluteCount = 12;
    [Range(0f, 1f)] public float floodTargetFraction = 0.6f;
    public int floodMinTarget = 3;
    public int floodMaxTarget = 6;

    [Header("Rewards")]
    [Tooltip("Seedlings per quest by target amount; the tier with the largest minTarget ≤ target wins.")]
    public List<SeedlingRewardTier> rewardTiers = new List<SeedlingRewardTier>
    {
        new SeedlingRewardTier { minTarget = 0, seedlings = 1 },
        new SeedlingRewardTier { minTarget = 4, seedlings = 2 },
        new SeedlingRewardTier { minTarget = 6, seedlings = 3 },
        new SeedlingRewardTier { minTarget = 8, seedlings = 4 },
    };
    [Tooltip("Coral types a reward may be paid in; only those unlocked at offer time are used.")]
    public List<CoralType> rewardCoralTypes = new List<CoralType>
    {
        CoralType.BubbleCoral, CoralType.RandomCoral, CoralType.TreeCoral, CoralType.StaghornCoral, CoralType.RedCoral,
    };

    [Header("Preferred quest givers (the courier animal QuestCourierDispatch picks first)")]
    public List<GeologyGiver> zoneGivers = new List<GeologyGiver>
    {
        new GeologyGiver { geology = ReefGeology.Sandbank,    giver = AnimalType.Crab },
        new GeologyGiver { geology = ReefGeology.RubbleField, giver = AnimalType.Crab },
        new GeologyGiver { geology = ReefGeology.ReefFringe,  giver = AnimalType.Turtle },
        new GeologyGiver { geology = ReefGeology.SandPlain,   giver = AnimalType.MantaRay },
        new GeologyGiver { geology = ReefGeology.RockPlateau, giver = AnimalType.MantaRay },
        new GeologyGiver { geology = ReefGeology.Escarpment,  giver = AnimalType.Shark },
        new GeologyGiver { geology = ReefGeology.DeepChannel, giver = AnimalType.Shark },
    };
    public AnimalType defaultZoneGiver = AnimalType.Turtle;
    public AnimalType floodGiver = AnimalType.Turtle;

    public int SeedlingsFor(int targetAmount)
    {
        int seedlings = 0, bestMin = int.MinValue;
        if (rewardTiers == null) return 0;
        foreach (SeedlingRewardTier tier in rewardTiers)
            if (tier != null && tier.minTarget <= targetAmount && tier.minTarget >= bestMin)
            {
                bestMin = tier.minTarget;
                seedlings = Mathf.Max(0, tier.seedlings);
            }
        return seedlings;
    }

    public AnimalType GiverFor(ReefGeology geology)
    {
        if (zoneGivers != null)
            foreach (GeologyGiver entry in zoneGivers)
                if (entry != null && entry.geology == geology) return entry.giver;
        return defaultZoneGiver;
    }

    public static ProceduralQuestConfig OrDefault(ProceduralQuestConfig config) =>
        config != null ? config : CreateInstance<ProceduralQuestConfig>();
}
