// Table coral (Riff -> Setup Table Coral): Acropora hyacinthus-style plates. Vertex colors: r = body brightness (dark
// stalk and underside), g = 1 on the top surface and rim twigs, b = share of the pale growth rim. UV: u = arc length at
// the plate rim, v = distance from the plate centre in metres, so the branch streaks run radially; the stalk and the
// twigs have v = 0 and no streaks. The tip dots are 3D cell noise on the object-space position; streaks and dots fade
// out where they get smaller than a pixel.
// Opaque on purpose: the underwater image effect only covers the opaque queue.
Shader "Riff/Table Coral"
{
    Properties
    {
        _Color ("Body Color", Color) = (0.78, 0.66, 0.45, 1)
        _RimColor ("Rim Color", Color) = (0.97, 0.95, 0.88, 1)
        _RimGlow ("Rim Glow", Range(0,1)) = 0.12
        _TipSpacing ("Tip Spacing (m)", Float) = 0.07
        _TipSize ("Tip Size", Range(0.05,0.8)) = 0.3
        _TipStrength ("Tip Strength", Range(0,1)) = 0.45
        _StreakSpacing ("Streak Spacing (m)", Float) = 0.06
        _StreakStrength ("Streak Strength", Range(0,1)) = 0.35
        _Mottle ("Mottle", Range(0,1)) = 0.1
        _MottleScale ("Mottle Scale", Float) = 1.2
        _Glossiness ("Smoothness", Range(0,1)) = 0.15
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

        fixed4 _Color, _RimColor;
        half _RimGlow, _TipSpacing, _TipSize, _TipStrength, _StreakSpacing, _StreakStrength;
        half _Mottle, _MottleScale, _Glossiness, _Metallic;

        struct Input
        {
            float3 objPos;
            float2 plateUv;
            float4 color : COLOR;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objPos = v.vertex.xyz;
            o.plateUv = v.texcoord.xy;
        }

        float3 hash3(float3 p)
        {
            p = float3(dot(p, float3(127.1, 311.7, 74.7)),
                       dot(p, float3(269.5, 183.3, 246.1)),
                       dot(p, float3(113.5, 271.9, 124.6)));
            return frac(sin(p) * 43758.5453);
        }

        float valueNoise(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float n000 = hash3(i).x;
            float n100 = hash3(i + float3(1,0,0)).x;
            float n010 = hash3(i + float3(0,1,0)).x;
            float n110 = hash3(i + float3(1,1,0)).x;
            float n001 = hash3(i + float3(0,0,1)).x;
            float n101 = hash3(i + float3(1,0,1)).x;
            float n011 = hash3(i + float3(0,1,1)).x;
            float n111 = hash3(i + float3(1,1,1)).x;
            return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y),
                        lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
        }

        // Worley F1 in cell units.
        float cellDistance(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            float d = 8.0;
            for (int z = -1; z <= 1; z++)
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                float3 g = float3(x, y, z);
                float3 feature = g + hash3(i + g) - f;
                d = min(d, dot(feature, feature));
            }
            return sqrt(d);
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 body = _Color.rgb * IN.color.r;
            body *= 1.0 + _Mottle * (valueNoise(IN.objPos * _MottleScale) * 2.0 - 1.0);

            float streakCoord = IN.plateUv.x / max(_StreakSpacing, 0.001);
            float streak = 1.0 - smoothstep(0.0, 0.35, abs(frac(streakCoord) - 0.5) * 2.0);
            float streakWeight = lerp(1.0, 0.5, IN.color.g);
            float streakFade = saturate(1.5 - 2.0 * fwidth(streakCoord)) * step(0.01, IN.plateUv.y);

            float3 cellPos = IN.objPos / max(_TipSpacing, 0.001);
            float d = cellDistance(cellPos);
            float tip = smoothstep(_TipSize, _TipSize * 0.5, d) * IN.color.g;
            float tipFade = saturate(1.5 - 2.0 * length(fwidth(cellPos)));

            float3 albedo = body * (1.0 - _StreakStrength * streak * streakWeight * streakFade);
            albedo = lerp(albedo, albedo * 1.4, tip * _TipStrength * tipFade);
            albedo = lerp(albedo, _RimColor.rgb, IN.color.b);

            o.Albedo = albedo;
            o.Emission = _RimColor.rgb * _RimGlow * IN.color.b;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
