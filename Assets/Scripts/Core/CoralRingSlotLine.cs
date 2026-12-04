using System;
using System.Collections.Generic;
using UnityEngine;

// View-model of one tile of the coral ring.
public sealed class CoralRingSlotLine
{
    public CoralType Type;
    public string Name;
    public Sprite Icon;
    public int Count;
    public bool Selectable;
    public string DecomposeLine = string.Empty;
    public List<Sprite> DecomposeIcons = new List<Sprite>();
}

public static class CoralRingLines
{
    public static List<CoralRingSlotLine> Build(int count, Func<int, CoralType> typeAt, ICoralUnlockService unlocks,
        ICoralSeedlingService seedlings, CoralCatalog coralCatalog, CoralEcologySettings ecology, TrashCatalog trashCatalog)
    {
        var lines = new List<CoralRingSlotLine>(Mathf.Max(count, 0));
        for (int i = 0; i < count; i++)
        {
            CoralType type = typeAt(i);
            CoralDecomposeInfo info = CoralPlanningText.Describe(ecology, type, trashCatalog);
            lines.Add(new CoralRingSlotLine
            {
                Type = type,
                Name = CoralTypeNames.DisplayName(type, coralCatalog),
                Icon = coralCatalog != null ? coralCatalog.Find(type)?.icon : null,
                Count = seedlings != null ? seedlings.GetCount(type) : 0,
                Selectable = CoralPlantability.CanSelect(type, unlocks, seedlings),
                DecomposeLine = CoralPlanningText.Line(info),
                DecomposeIcons = info.IsEmpty ? new List<Sprite>() : info.Icons(trashCatalog),
            });
        }
        return lines;
    }
}
