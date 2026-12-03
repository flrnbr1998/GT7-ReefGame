// Whether a TMP font material can draw text. A shader that failed to compile renders magenta, so a theme font
// with such a material is never applied (ThemeText) and never created (Riff → Setup Fonts). Pure so both share
// the rule and it is testable without shaders.
public static class TextShaderCheck
{
    // TextShadow needs the underlay block of the TMP SDF shaders.
    public const string UnderlayProperty = "_UnderlayColor";
    public const string ErrorShaderName = "Hidden/InternalErrorShader";

    public readonly struct Info
    {
        public readonly bool HasMaterial;
        public readonly string ShaderName;
        public readonly bool IsSupported;
        public readonly bool HasErrors;
        public readonly bool HasUnderlay;

        public Info(bool hasMaterial, string shaderName, bool isSupported, bool hasErrors, bool hasUnderlay)
        {
            HasMaterial = hasMaterial;
            ShaderName = shaderName;
            IsSupported = isSupported;
            HasErrors = hasErrors;
            HasUnderlay = hasUnderlay;
        }
    }

    // null = usable; otherwise why not. requireUnderlay: only fonts that will get a TextShadow need it.
    public static string Problem(Info info, bool requireUnderlay = true)
    {
        if (!info.HasMaterial) return "no material";
        if (string.IsNullOrEmpty(info.ShaderName)) return "no shader";
        if (info.ShaderName == ErrorShaderName) return "shader is the error shader";
        if (info.HasErrors) return $"shader {info.ShaderName} has compile errors";
        if (!info.IsSupported) return $"shader {info.ShaderName} is not supported";
        if (requireUnderlay && !info.HasUnderlay) return $"shader {info.ShaderName} has no underlay ({UnderlayProperty})";
        return null;
    }
}
