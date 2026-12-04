using NUnit.Framework;
using UnityEngine;

public class TextShaderCheckTests
{
    private static TextShaderCheck.Info Good(string name = "TextMeshPro/Distance Field") =>
        new TextShaderCheck.Info(true, name, true, false, true);

    [Test]
    public void Problem_CompiledSupportedShaderWithUnderlay_IsUsable()
    {
        Assert.IsNull(TextShaderCheck.Problem(Good()));
        Assert.IsNull(TextShaderCheck.Problem(Good("TextMeshPro/Mobile/Distance Field")));
    }

    [Test]
    public void Problem_ShaderWithCompileErrors_IsRejected()
    {
        // TMP_SDF.shader without TMPro_Properties.cginc: found, but failed to compile → magenta.
        var info = new TextShaderCheck.Info(true, "TextMeshPro/Distance Field", true, true, true);
        StringAssert.Contains("compile errors", TextShaderCheck.Problem(info));
    }

    [Test]
    public void Problem_MissingMaterialShaderOrErrorShader_IsRejected()
    {
        Assert.IsNotNull(TextShaderCheck.Problem(new TextShaderCheck.Info(false, null, false, false, false)));
        Assert.IsNotNull(TextShaderCheck.Problem(new TextShaderCheck.Info(true, null, false, false, false)));
        Assert.IsNotNull(TextShaderCheck.Problem(new TextShaderCheck.Info(true, TextShaderCheck.ErrorShaderName, true, false, true)));
    }

    [Test]
    public void Problem_UnsupportedShader_IsRejected()
    {
        Assert.IsNotNull(TextShaderCheck.Problem(new TextShaderCheck.Info(true, "TextMeshPro/Distance Field", false, false, true)));
    }

    [Test]
    public void Problem_NoUnderlay_OnlyMattersWhenRequired()
    {
        var info = new TextShaderCheck.Info(true, "TextMeshPro/Bitmap", true, false, false);
        StringAssert.Contains("underlay", TextShaderCheck.Problem(info));
        Assert.IsNull(TextShaderCheck.Problem(info, requireUnderlay: false));
    }

    [Test]
    public void ThemeText_FontWithoutMaterial_IsNotApplied()
    {
        var theme = ScriptableObject.CreateInstance<InventoryTheme>();
        var broken = ScriptableObject.CreateInstance<TMPro.TMP_FontAsset>();
        broken.name = "Broken";
        var go = new GameObject("ThemeTextBrokenFont");
        try
        {
            var text = go.AddComponent<TMPro.TextMeshPro>();
            TMPro.TMP_FontAsset before = text.font;
            Assume.That(before != null && ThemeText.IsUsable(before), "TMP default font must draw");
            theme.body.font = broken;

            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Broken"));
            ThemeText.Apply(text, TextTier.Body, 20f, Color.white, TMPro.FontStyles.Bold, 3f, theme);

            Assert.AreSame(before, text.font, "keeps its previous font");
            Assert.AreEqual(20f, text.fontSize, 1e-4f, "and the look the view asked for");
            Assert.AreEqual(3f, text.characterSpacing, 1e-4f);
            Assert.IsFalse(ThemeText.IsUsable(broken));
        }
        finally
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(broken);
            Object.DestroyImmediate(theme);
        }
    }
}
