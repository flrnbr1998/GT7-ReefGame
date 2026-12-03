using System;
using UnityEngine;

// A glowing seed capsule next to a grown coral. Left click picks it up (through PickupInputHandler) — it is no
// trash: CoralEcologyDirector pays it out as one seedling of the coral's type. Built in code by Create.
public class SeedCapsule : MonoBehaviour, IPickupTarget
{
    private const float Radius = 0.18f;
    private static Material _sharedMaterial;

    private Action<SeedCapsule> _onPicked;
    private Vector3 _restPosition;
    private float _phase;
    private bool _picked;
    private float _shrink = -1f;

    public PlantedCoral Coral { get; private set; }
    public Vector3 SeedPosition { get; private set; }
    public bool CanBePickedUp => !_picked;

    public static SeedCapsule Create(PlantedCoral coral, Vector3 seedPosition, Color color, Action<SeedCapsule> onPicked)
    {
        GameObject capsuleObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        capsuleObject.name = $"SeedCapsule_{coral.Type}";
        capsuleObject.transform.position = seedPosition;
        capsuleObject.transform.localScale = new Vector3(Radius * 2f, Radius * 2.6f, Radius * 2f);

        // Kinematic: never sinks through the floor, and bodies with a rigidbody block neither player nor camera
        // (CameraObstacles).
        var body = capsuleObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        var renderer = capsuleObject.GetComponent<Renderer>();
        renderer.sharedMaterial = SharedMaterial();
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", color);
        block.SetColor("_EmissionColor", color * 1.6f);
        renderer.SetPropertyBlock(block);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var capsule = capsuleObject.AddComponent<SeedCapsule>();
        capsule.Coral = coral;
        capsule.SeedPosition = seedPosition;
        capsule._restPosition = seedPosition;
        capsule._onPicked = onPicked;
        capsule._phase = UnityEngine.Random.value * Mathf.PI * 2f;
        return capsule;
    }

    public void PickUp()
    {
        if (_picked) return;
        _picked = true;
        _onPicked?.Invoke(this);
        _shrink = 0f;
    }

    private void Update()
    {
        if (_shrink >= 0f)
        {
            _shrink += Time.deltaTime / 0.25f;
            transform.localScale *= Mathf.Max(0f, 1f - _shrink);
            if (_shrink >= 1f) Destroy(gameObject);
            return;
        }
        float t = Time.time + _phase;
        transform.position = _restPosition + Vector3.up * (0.06f * Mathf.Sin(t * 1.7f));
        transform.Rotate(0f, 25f * Time.deltaTime, 0f, Space.World);
    }

    private static Material SharedMaterial()
    {
        if (_sharedMaterial != null) return _sharedMaterial;
        Shader shader = Shader.Find("Standard");
        _sharedMaterial = new Material(shader) { name = "SeedCapsule (runtime)", hideFlags = HideFlags.DontSave };
        _sharedMaterial.EnableKeyword("_EMISSION");
        _sharedMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        _sharedMaterial.SetFloat("_Glossiness", 0.8f);
        return _sharedMaterial;
    }
}
