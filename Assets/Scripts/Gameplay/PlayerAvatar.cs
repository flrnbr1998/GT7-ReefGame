using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

// Puts the save's player animal on the player: a stripped model as child (PlayerAvatarFactory), the player's own
// renderers hidden. Afterwards the visible model is aligned so its underside sits on the pivot and its centre
// above it, and its bounds in the player's local space are reported (LocalBounds) — PlayerController keeps them
// above the ground, PlayerCameraRig frames them. Movement stays PlayerController. Added and injected by
// GameLifetimeScope at runtime, so the scene needs no setup step.
public class PlayerAvatar : MonoBehaviour
{
    private static readonly Bounds DefaultBounds = new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one);

    [Inject] private IPlayerProfile _profile;
    [Inject] private IObjectResolver _resolver;

    private readonly List<Renderer> _hidden = new List<Renderer>();
    private readonly List<Renderer> _shown = new List<Renderer>();
    private GameObject _avatar;
    private bool _hiddenForCamera;

    public PlayerAnimal Animal { get; private set; } = PlayerAnimal.Fish;
    // Walks on the ground (PlayerAnimalCatalog.Entry.grounded); look pitch then only turns the camera.
    public bool Grounded { get; private set; }
    public float CameraDistanceScale { get; private set; } = 1f;
    // Visible model in the player's local space, underside at y = 0 once aligned.
    public Bounds LocalBounds { get; private set; } = DefaultBounds;
    public float Radius => LocalBounds.extents.magnitude;
    public event Action BoundsChanged;

    private void Start()
    {
        PlayerAnimalCatalog catalog = null;
        _resolver?.TryResolve(out catalog);
        if (_profile == null) Apply(PlayerAnimal.Fish, PlayerLook.Default, catalog);
        else Apply(_profile.Animal, _profile.Look, catalog);
    }

    public void Apply(PlayerAnimal animal, PlayerLook look, PlayerAnimalCatalog catalog)
    {
        Animal = animal;
        PlayerAnimalCatalog.Entry entry = catalog != null ? catalog.Find(animal) : null;
        Grounded = entry != null && entry.grounded;
        CameraDistanceScale = entry != null ? entry.cameraDistanceScale : 1f;

        if (entry == null || entry.model == null || !entry.replacePlayerModel)
        {
            ApplyLookToOwnModel(look);
            Align(OwnModelParts());
            return;
        }

        Camera ownCamera = GetComponentInChildren<Camera>(true);
        _avatar = PlayerAvatarFactory.BuildVisual(entry.model, transform, entry.size, entry.rotationOffset);
        if (_avatar == null)
        {
            Align(OwnModelParts());
            return;
        }
        PlayerLookApplier.ApplyScale(_avatar.transform, _avatar.transform.localScale, look);
        PlayerLookApplier.ApplyTint(_avatar, look);

        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled || renderer.transform.IsChildOf(_avatar.transform)) continue;
            if (ownCamera != null && renderer.transform.IsChildOf(ownCamera.transform)) continue;
            renderer.enabled = false;
            _hidden.Add(renderer);
        }
        Align(new[] { _avatar.transform });
    }

    // The follow camera hides the model when it is pulled closer than the body; the shadow stays.
    public void SetHiddenForCamera(bool hidden)
    {
        if (_hiddenForCamera == hidden) return;
        _hiddenForCamera = hidden;
        var mode = hidden ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        foreach (Renderer renderer in _shown)
            if (renderer != null) renderer.shadowCastingMode = mode;
    }

    // The player's own model may be a prefab instance of a quest animal (the turtle under FishPlayer): its movement,
    // quest giver and labels must not run on the player. Called by GameLifetimeScope before scene animals are
    // injected, so it never registers as courier or NPC.
    public static void StripGameplayFromOwnModel(Transform player)
    {
        if (player == null) return;
        foreach (Transform part in ModelParts(player))
        {
            foreach (AnimalQuestGiver giver in part.GetComponentsInChildren<AnimalQuestGiver>(true)) DestroyImmediate(giver);
            foreach (QuestNpcHandler npc in part.GetComponentsInChildren<QuestNpcHandler>(true)) DestroyImmediate(npc);
            foreach (AnimalMovementBase movement in part.GetComponentsInChildren<AnimalMovementBase>(true)) DestroyImmediate(movement);
            PlayerAvatarFactory.StripQuestRig(part);
        }
    }

    // The fish keeps its own model: size and tint go onto the player's visual children (never the camera).
    private void ApplyLookToOwnModel(PlayerLook look)
    {
        PlayerLook normalized = look.Normalized();
        if (Mathf.Approximately(normalized.scale, 1f) && !normalized.tinted) return;
        foreach (Transform child in OwnModelParts())
        {
            PlayerLookApplier.ApplyScale(child, child.localScale, normalized);
            PlayerLookApplier.ApplyTint(child.gameObject, normalized);
        }
        foreach (Renderer renderer in GetComponents<Renderer>())
            if (normalized.tinted) PlayerLookApplier.ApplyTint(renderer.gameObject, normalized);
    }

    private List<Transform> OwnModelParts() => ModelParts(transform);

    private static List<Transform> ModelParts(Transform player)
    {
        var parts = new List<Transform>();
        Camera ownCamera = player.GetComponentInChildren<Camera>(true);
        foreach (Transform child in player)
        {
            if (ownCamera != null && ownCamera.transform.IsChildOf(child)) continue;
            if (child.GetComponentInChildren<Renderer>(true) == null) continue;
            parts.Add(child);
        }
        return parts;
    }

    // Shifts the visible parts so the model's underside sits on the pivot and its centre above it. Triggers on the
    // player (the quest NPC trigger box) move along, so they keep surrounding the model.
    private void Align(IReadOnlyList<Transform> parts)
    {
        _shown.Clear();
        if (!PlayerAvatarFactory.TryLocalMeshBounds(transform, parts, true, out Bounds bounds))
        {
            LocalBounds = DefaultBounds;
            BoundsChanged?.Invoke();
            return;
        }

        var shift = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
        if (shift.sqrMagnitude > 1e-6f)
        {
            foreach (Transform part in parts) part.localPosition += shift;
            foreach (BoxCollider box in GetComponents<BoxCollider>())
                if (box.isTrigger) box.center += shift;
            foreach (SphereCollider sphere in GetComponents<SphereCollider>())
                if (sphere.isTrigger) sphere.center += shift;
            bounds.center += shift;
        }

        LocalBounds = bounds;
        foreach (Transform part in parts)
        foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>(true))
            if (renderer.enabled && !(renderer is ParticleSystemRenderer) && !(renderer is TrailRenderer)) _shown.Add(renderer);
        BoundsChanged?.Invoke();
    }
}
