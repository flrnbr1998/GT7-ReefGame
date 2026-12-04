using System;
using System.Collections.Generic;
using UnityEngine;

// Left click on a grown coral harvests it (through PickupInputHandler, like trash). Put on every coral at runtime by
// TerrainSpawner (Attach), never on the prefabs. It only asks for the harvest (OnHarvestRequested) —
// CoralEcologyDirector harvests through ICoralEcologyService and gives the feedback, so this stays a dumb target.
//
// Collider: the coral's own root BoxCollider (every coral prefab has one, 3–4 m, solid). The pickup ray already hits
// it today and skips it while nothing is harvestable (CanBePickedUp false → PickupInputHandler looks further along
// the ray), so trash behind a coral stays reachable; planting raycasts to the terrain through every other hit.
// Only a coral without any collider gets a trigger box (a trigger is enough, the pickup ray collides with triggers;
// player, camera and animals ignore triggers).
public class CoralHarvestTarget : MonoBehaviour, IPickupTarget
{
    private static readonly Dictionary<PlantedCoral, CoralHarvestTarget> _byCoral = new Dictionary<PlantedCoral, CoralHarvestTarget>();

    public static event Action<CoralHarvestTarget> OnHarvestRequested;

    private const string HitboxName = "HarvestHitbox";

    private CoralHarvestGlowEffect _glow;

    public PlantedCoral Coral { get; private set; }
    public bool CanBePickedUp => Coral != null && Coral.IsGrown && Coral.HasHarvest;
    // Last level shown, so the director knows when a coral becomes harvestable.
    public float GlowLevel { get; private set; }

    public static CoralHarvestTarget Find(PlantedCoral coral) =>
        coral != null && _byCoral.TryGetValue(coral, out CoralHarvestTarget target) && target != null ? target : null;

    public static IEnumerable<CoralHarvestTarget> Active => _byCoral.Values;

    public static CoralHarvestTarget Attach(GameObject coralObject, PlantedCoral coral)
    {
        if (coralObject == null || coral == null) return null;
        var target = coralObject.GetComponent<CoralHarvestTarget>();
        if (target == null) target = coralObject.AddComponent<CoralHarvestTarget>();
        target.Bind(coral);
        if (coralObject.GetComponentInChildren<Collider>(true) == null)
        {
            var box = coralObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, 1.5f, 0f);
            box.size = new Vector3(3f, 3f, 3f);
        }

        var growth = coralObject.GetComponent<CoralGrowthBase>();
        if (growth == null || growth.IsGrown) target.FitHitbox();
        else growth.OnGrown += target.FitHitbox;
        return target;
    }

    // Trigger box around the grown shape (the root box is fixed and sits half in the ground for some prefabs). One
    // child per coral, reused on every call; triggers block neither player, camera nor animals.
    public void FitHitbox()
    {
        if (!PlayerAvatarFactory.TryLocalMeshBounds(transform, new[] { transform }, true, out Bounds mesh)) return;
        Bounds fit = CoralHitbox.Fit(mesh);

        Transform child = transform.Find(HitboxName);
        if (child == null)
        {
            child = new GameObject(HitboxName).transform;
            child.SetParent(transform, false);
        }
        child.gameObject.layer = gameObject.layer;
        var box = child.GetComponent<BoxCollider>();
        if (box == null) box = child.gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = fit.center;
        box.size = fit.size;
    }

    private void Bind(PlantedCoral coral)
    {
        if (Coral != null) _byCoral.Remove(Coral);
        Coral = coral;
        if (isActiveAndEnabled) _byCoral[coral] = this;
    }

    private void OnEnable()
    {
        if (Coral != null) _byCoral[Coral] = this;
    }

    private void OnDisable()
    {
        if (Coral != null && _byCoral.TryGetValue(Coral, out CoralHarvestTarget registered) && registered == this)
            _byCoral.Remove(Coral);
    }

    public void PickUp()
    {
        if (CanBePickedUp) OnHarvestRequested?.Invoke(this);
    }

    // level 0 = nothing to harvest: the glow stops emitting, the particles already out fade in place.
    public void ShowHarvest(float level, Color tint, CoralHarvestGlowSettings settings)
    {
        GlowLevel = Mathf.Clamp01(level);
        if (GlowLevel <= 0f)
        {
            if (_glow != null) _glow.SetLevel(0f, tint);
            return;
        }
        if (_glow == null) _glow = CoralHarvestGlowEffect.Attach(transform, settings);
        _glow.SetLevel(GlowLevel, tint);
    }
}
