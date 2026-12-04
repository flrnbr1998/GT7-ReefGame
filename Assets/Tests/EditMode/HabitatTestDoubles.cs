using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class HabitatFakeReefState : IReefStateService
{
    public ReefState CurrentState { get; private set; }
    public event Action<ReefState, ReefState> OnReefStateChanged;
    public event Action<AnimalType, bool> OnAnimalReturnChanged { add { } remove { } }

    public HabitatFakeReefState(ReefState state = ReefState.Degraded) => CurrentState = state;

    public bool IsAnimalReturned(AnimalType type) => false;

    public void Set(ReefState state)
    {
        ReefState previous = CurrentState;
        CurrentState = state;
        OnReefStateChanged?.Invoke(previous, state);
    }
}

// Decor ids and categories as Riff → Setup Decor Corals assigns them.
internal static class HabitatTestDecor
{
    private static readonly Dictionary<string, string> Categories = new Dictionary<string, string>
    {
        { "pilzkoralle", DecorCoralCatalog.StonyCorals },
        { "euphyllia_klein", DecorCoralCatalog.StonyCorals },
        { "euphyllia_spitze", DecorCoralCatalog.StonyCorals },
        { "gehirnkoralle", DecorCoralCatalog.StonyCorals },
        { "plattenkoralle", DecorCoralCatalog.StonyCorals },
        { "elfenbeinbusch", DecorCoralCatalog.StonyCorals },
        { "schwamm_lang", DecorCoralCatalog.SpongesAndFans },
        { "schwamm_kurz", DecorCoralCatalog.SpongesAndFans },
        { "seefaecher", DecorCoralCatalog.SpongesAndFans },
        { "weichkoralle_1", DecorCoralCatalog.SoftCorals },
        { "weichkoralle_2", DecorCoralCatalog.SoftCorals },
        { "weichkoralle_3", DecorCoralCatalog.SoftCorals },
        { "weichkoralle_4", DecorCoralCatalog.SoftCorals },
        { "weichkoralle_5", DecorCoralCatalog.SoftCorals },
        { "weichkoralle_6", DecorCoralCatalog.SoftCorals },
    };

    public static string CategoryOf(string id) =>
        Categories.TryGetValue(DecorId.Normalize(id), out string category) ? category : null;

    public static string DisplayName(string id) => id switch
    {
        "gehirnkoralle" => "Gehirnkoralle",
        "pilzkoralle" => "Pilzkoralle",
        _ => id,
    };

    public static DecorPlacement Place(DecorCoralService decor, string id, float x, float z)
    {
        decor.Add(id, 1);
        return decor.TryPlace(id, new Vector3(x, 0f, z), Quaternion.identity, 1f);
    }
}
