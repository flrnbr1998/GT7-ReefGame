using System.Collections.Generic;
using UnityEngine;
using VContainer;

// Puts the save's player animal on the player: a stripped model as child (PlayerAvatarFactory), the player's own
// renderers hidden, the camera pulled back for large animals. Movement stays PlayerController. Added and injected
// by GameLifetimeScope at runtime, so the scene needs no setup step.
public class PlayerAvatar : MonoBehaviour
{
    [Inject] private IPlayerProfile _profile;
    [Inject] private IObjectResolver _resolver;

    private readonly List<Renderer> _hidden = new List<Renderer>();
    private GameObject _avatar;

    public PlayerAnimal Animal { get; private set; } = PlayerAnimal.Fish;

    private void Start()
    {
        if (_profile == null) return;
        PlayerAnimalCatalog catalog = null;
        _resolver?.TryResolve(out catalog);
        Apply(_profile.Animal, _profile.Look, catalog);
    }

    public void Apply(PlayerAnimal animal, PlayerLook look, PlayerAnimalCatalog catalog)
    {
        Animal = animal;
        PlayerAnimalCatalog.Entry entry = catalog != null ? catalog.Find(animal) : null;
        if (entry == null || entry.model == null || !entry.replacePlayerModel)
        {
            ApplyLookToOwnModel(look);
            return;
        }

        Camera ownCamera = GetComponentInChildren<Camera>(true);
        _avatar = PlayerAvatarFactory.BuildVisual(entry.model, transform, entry.size, entry.rotationOffset);
        if (_avatar == null) return;
        PlayerLookApplier.ApplyScale(_avatar.transform, _avatar.transform.localScale, look);
        PlayerLookApplier.ApplyTint(_avatar, look);

        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled || renderer.transform.IsChildOf(_avatar.transform)) continue;
            if (ownCamera != null && renderer.transform.IsChildOf(ownCamera.transform)) continue;
            renderer.enabled = false;
            _hidden.Add(renderer);
        }

        // Only the camera that follows the player as a child; the dialog camera director overrides it anyway.
        if (ownCamera != null && ownCamera.transform.parent == transform && !Mathf.Approximately(entry.cameraDistanceScale, 1f))
            ownCamera.transform.localPosition *= entry.cameraDistanceScale;
    }

    // The fish keeps its own model: size and tint go onto the player's visual children (never the camera).
    private void ApplyLookToOwnModel(PlayerLook look)
    {
        PlayerLook normalized = look.Normalized();
        if (Mathf.Approximately(normalized.scale, 1f) && !normalized.tinted) return;
        Camera ownCamera = GetComponentInChildren<Camera>(true);
        foreach (Transform child in transform)
        {
            if (ownCamera != null && ownCamera.transform.IsChildOf(child)) continue;
            if (child.GetComponentInChildren<Renderer>(true) == null) continue;
            PlayerLookApplier.ApplyScale(child, child.localScale, normalized);
            PlayerLookApplier.ApplyTint(child.gameObject, normalized);
        }
        foreach (Renderer renderer in GetComponents<Renderer>())
            if (normalized.tinted) PlayerLookApplier.ApplyTint(renderer.gameObject, normalized);
    }
}
