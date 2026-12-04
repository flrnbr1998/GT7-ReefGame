// Habitat residents (Riff → Setup Habitat Animals). Standard lighting, but double-sided: several fish models have
// their fins as single planes, which the built-in Standard shader (always Cull Back) would hide from one side.
// Alpha test instead of blending: the underwater image effect runs after the opaque queue, transparent
// fish would get neither absorption nor grading and glow out of the fog.
// _EmissionColor is driven per resident (glowing firefly squid) through a MaterialPropertyBlock.
Shader "Riff/Habitat Animal"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo (RGB) Alpha (A)", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0,1)) = 0.5
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0,1)) = 0
        _Glossiness ("Smoothness", Range(0,1)) = 0.4
        _EmissionMap ("Emission", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission Color", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        LOD 300
        Cull Off

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow alphatest:_Cutoff
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _MetallicGlossMap;
        sampler2D _EmissionMap;
        fixed4 _Color;
        half _BumpScale;
        half _Metallic;
        half _Glossiness;
        half4 _EmissionColor;

        struct Input
        {
            float2 uv_MainTex;
            float facing : VFACE;
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 albedo = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            fixed4 metallicGloss = tex2D(_MetallicGlossMap, IN.uv_MainTex);
            half3 normal = UnpackNormal(tex2D(_BumpMap, IN.uv_MainTex));
            normal.xy *= _BumpScale;
            // Back faces of single-plane fins: flip the tangent-space normal so they are lit from their own side.
            normal.z *= IN.facing > 0 ? 1 : -1;

            o.Albedo = albedo.rgb;
            o.Alpha = albedo.a;
            o.Metallic = metallicGloss.r * _Metallic;
            o.Smoothness = metallicGloss.a * _Glossiness;
            o.Normal = normalize(normal);
            o.Emission = tex2D(_EmissionMap, IN.uv_MainTex).rgb * _EmissionColor.rgb;
        }
        ENDCG
    }
    FallBack "Legacy Shaders/Transparent/Cutout/Diffuse"
}
