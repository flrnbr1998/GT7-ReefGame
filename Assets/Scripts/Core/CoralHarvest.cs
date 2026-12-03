using System;
using System.Collections.Generic;
using System.Text;

public readonly struct HarvestedTrash
{
    public readonly string TrashId;
    public readonly int Amount;

    public HarvestedTrash(string trashId, int amount)
    {
        TrashId = trashId;
        Amount = amount;
    }
}

// What one harvest of a coral paid out (ICoralEcologyService.Harvest): the decomposed trash as stock and the seeds
// as seedlings of the coral's type.
public sealed class CoralHarvest
{
    public static readonly CoralHarvest Empty = new CoralHarvest(null, CoralType.BubbleCoral, Array.Empty<HarvestedTrash>(), 0);

    public PlantedCoral Coral { get; }
    public CoralType Type { get; }
    public IReadOnlyList<HarvestedTrash> Trash { get; }
    public int Seeds { get; }
    public int TrashTotal { get; }
    public bool IsEmpty => TrashTotal == 0 && Seeds == 0;

    public CoralHarvest(PlantedCoral coral, CoralType type, IReadOnlyList<HarvestedTrash> trash, int seeds)
    {
        Coral = coral;
        Type = type;
        Trash = trash ?? Array.Empty<HarvestedTrash>();
        Seeds = Math.Max(0, seeds);
        int total = 0;
        foreach (HarvestedTrash piece in Trash) total += Math.Max(0, piece.Amount);
        TrashTotal = total;
    }
}

// The one place for the harvest notification text: "Geerntet: 2× Strohhalm, 1× Blasenkoralle-Setzling".
public static class CoralHarvestText
{
    public static string Describe(CoralHarvest harvest, Func<string, string> trashName, string coralName)
    {
        if (harvest == null || harvest.IsEmpty) return string.Empty;
        var text = new StringBuilder("Geerntet: ");
        bool first = true;
        foreach (HarvestedTrash piece in harvest.Trash)
        {
            if (piece.Amount <= 0) continue;
            Append(text, ref first, $"{piece.Amount}× {Name(trashName, piece.TrashId)}");
        }
        if (harvest.Seeds > 0)
            Append(text, ref first, $"{harvest.Seeds}× {(string.IsNullOrEmpty(coralName) ? harvest.Type.ToString() : coralName)}-Setzling");
        return text.ToString();
    }

    private static string Name(Func<string, string> trashName, string trashId)
    {
        string name = trashName?.Invoke(trashId);
        return string.IsNullOrEmpty(name) ? trashId : name;
    }

    private static void Append(StringBuilder text, ref bool first, string part)
    {
        if (!first) text.Append(", ");
        text.Append(part);
        first = false;
    }
}
