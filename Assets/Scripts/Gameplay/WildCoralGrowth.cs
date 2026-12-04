using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Wild coral (CoralType.RandomCoral): a finger coral grown as one procedural mesh, see WildCoralSkeleton/WildCoralMesh.
public class WildCoralGrowth : ProceduralCoralGrowth
{
    private static readonly int PolypColorId = Shader.PropertyToID("_PolypColor");
    private static readonly int PolypEmissionId = Shader.PropertyToID("_PolypEmission");
    private const float BleachSeconds = 1f;
    private const float BleachedEmission = 0.05f;
    private static readonly Color BleachedPolyp = new Color(0.92f, 0.92f, 0.92f);

    [SerializeField] private WildCoralShape _shape = new WildCoralShape();

    private List<CoralBranch> _skeleton;
    private Material _material;
    private Color _polypColor;
    private float _polypEmission;
    private Coroutine _polypFade;

    public WildCoralShape Shape => _shape;

    public WildCoralGrowth()
    {
        SetRGBArray(new[] { 0.80f, 0.38f, 0.58f, 1f }, new[] { 0.95f, 0.42f, 0.30f, 1f }, new[] { 0.62f, 0.32f, 0.88f, 1f });
        rgbArray = GetRGBArray();
    }

    protected override void Prepare(int seed) => _skeleton = WildCoralSkeleton.Generate(_shape, seed);

    protected override void BuildMesh(float growth, List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t)
    {
        c.Clear();
        WildCoralMesh.Build(_skeleton, _shape, growth, v, n, t);
    }

    protected override void OnStarted(Material material)
    {
        _material = material;
        if (_material == null) return;
        if (_material.HasProperty(PolypColorId)) _polypColor = _material.GetColor(PolypColorId);
        if (_material.HasProperty(PolypEmissionId)) _polypEmission = _material.GetFloat(PolypEmissionId);
    }

    public override void Bleach()
    {
        base.Bleach();
        FadePolyps(BleachedPolyp, BleachedEmission);
    }

    public override void Recolor()
    {
        base.Recolor();
        FadePolyps(_polypColor, _polypEmission);
    }

    private void FadePolyps(Color color, float emission)
    {
        if (_material == null) return;
        if (_polypFade != null) StopCoroutine(_polypFade);
        _polypFade = StartCoroutine(FadePolypsRoutine(color, emission));
    }

    private IEnumerator FadePolypsRoutine(Color targetColor, float targetEmission)
    {
        Color fromColor = _material.GetColor(PolypColorId);
        float fromEmission = _material.GetFloat(PolypEmissionId);
        float elapsed = 0f;
        while (elapsed < BleachSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / BleachSeconds);
            _material.SetColor(PolypColorId, Color.Lerp(fromColor, targetColor, t));
            _material.SetFloat(PolypEmissionId, Mathf.Lerp(fromEmission, targetEmission, t));
            yield return null;
        }
        _polypFade = null;
    }
}
