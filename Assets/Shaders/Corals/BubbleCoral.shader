// Bubble coral (Riff -> Setup Bubble Coral): glassy mint bubbles with a fine vein net on a dark dome.
// The look comes from vertex colors (r = crevice darkening, g = per-bubble shade, b = share of the bubble top) and
// the object-space position, not UVs: the procedural bubbles are plain ellipsoids without a UV layout, and object
// space keeps the veins evenly sized on every bubble.
// Opaque on purpose: the underwater image effect only covers the opaque queue, so the glass look is faked with
// a Fresnel rim and a little emission instead of alpha blending.
Shader "Riff/Bubble Coral"
{
    Properties
    {
        _Color ("Body Color", Color) = (0.55, 0.92, 0.62, 1)
        _TipLighten ("Tip Lighten", Range(0,1)) = 0.4
        _ShadeVariance ("Shade Variance", Range(0,0.5)) = 0.15
        _RimColor ("Rim Color", Color) = (0.85, 1, 0.9, 1)
        _RimPower ("Rim Power", Range(0.5,8)) = 2.5
        _RimStrength ("Rim Strength", Range(0,2)) = 0.5
        _Glow ("Glow", Range(0,1)) = 0.18
        _VeinSpacing ("Vein Spacing (m)", Float) = 0.07
        _VeinWidth ("Vein Width", Range(0.01,0.5)) = 0.06
        _VeinStrength ("Vein Strength", Range(0,1)) = 0.35
        _Glossiness ("Smoothness", Range(0,1)) = 0.55
        _Metallic ("Metallic", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        Cull Back

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
        #pragma target 3.0

        fixed4 _Color;
        fixed4 _RimColor;
        half _TipLighten, _ShadeVariance, _RimPower, _RimStrength, _Glow;
        half _VeinSpacing, _VeinWidth, _VeinStrength, _Glossiness, _Metallic;

        // viewDir would be tangent space and the procedural mesh has no tangents, so the rim uses world space.
        struct Input
        {
            float3 objPos;
            float3 worldPos;
            float3 worldNormal;
            float4 color : COLOR;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objPos = v.vertex.xyz;
        }

        float3 hash3(float3 p)
        {
            p = float3(dot(p, float3(127.1, 311.7, 74.7)),
                       dot(p, float3(269.5, 183.3, 246.1)),
                       dot(p, float3(113.5, 271.9, 124.6)));
            return frac(sin(p) * 43758.5453);
        }

        // Worley F1 and F2 in cell units.
        void cellDistances(float3 p, out float f1, out float f2)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            float d1 = 8.0;
            float d2 = 8.0;
            for (int z = -1; z <= 1; z++)
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                float3 g = float3(x, y, z);
                float3 feature = g + hash3(i + g) - f;
                float d = dot(feature, feature);
                if (d < d1) { d2 = d1; d1 = d; }
                else if (d < d2) { d2 = d; }
            }
            f1 = sqrt(d1);
            f2 = sqrt(d2);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 body = lerp(_Color.rgb, float3(1, 1, 1), _TipLighten * IN.color.b);
            body *= lerp(1.0 - _ShadeVariance, 1.0 + _ShadeVariance, IN.color.g);

            float3 p = IN.objPos / max(_VeinSpacing, 0.001);
            float f1, f2;
            cellDistances(p, f1, f2);
            float vein = 1.0 - smoothstep(0.0, _VeinWidth, f2 - f1);
            vein *= saturate(1.5 - 2.0 * length(fwidth(p)));

            float3 albedo = body * (1.0 - _VeinStrength * vein) * IN.color.r;

            float3 viewDir = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float rim = pow(1.0 - saturate(dot(viewDir, normalize(IN.worldNormal))), _RimPower);

            o.Albedo = albedo;
            o.Emission = (_Color.rgb * _Glow + _RimColor.rgb * rim * _RimStrength) * IN.color.r;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
