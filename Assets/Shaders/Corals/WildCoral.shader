// Wild coral (Riff -> Setup Wild Coral): pink-mauve finger coral covered in small turquoise polyps.
// The polyps are 3D cell noise on the object-space position, not UVs: the procedural branches taper and fork,
// UVs would stretch the dots along them, object space keeps them evenly sized on every branch.
// Relief and brightness pattern come from tiled textures, projected triplanar in object space because the branches
// have no UVs; the mesh tangents are only the frame the world-space relief is converted back to.
// Opaque on purpose: the underwater image effect only covers the opaque queue.
Shader "Riff/Wild Coral"
{
    Properties
    {
        _Color ("Body Color", Color) = (0.80, 0.38, 0.58, 1)
        _BaseDarken ("Base Darken", Range(0,1)) = 0.55
        _BaseDarkenHeight ("Base Darken Height (m)", Float) = 1.5
        _Mottle ("Mottle", Range(0,1)) = 0.15
        _MottleScale ("Mottle Scale", Float) = 1.4
        _PolypColor ("Polyp Color", Color) = (0.45, 0.95, 0.90, 1)
        _PolypCenterColor ("Polyp Center Color", Color) = (0.22, 0.10, 0.28, 1)
        _PolypSpacing ("Polyp Spacing (m)", Float) = 0.2
        _PolypSize ("Polyp Size", Range(0.05,0.8)) = 0.38
        _PolypEmission ("Polyp Emission", Range(0,3)) = 0.6
        _DetailTex ("Surface Detail (R)", 2D) = "grey" {}
        _DetailStrength ("Detail Strength", Range(0,1)) = 0.4
        _SurfaceNormal ("Surface Normal", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0,2)) = 0.8
        _TileSize ("Tile Size (m)", Float) = 0.5
        _TriplanarSharpness ("Triplanar Sharpness", Range(1,8)) = 4
        _Glossiness ("Smoothness", Range(0,1)) = 0.3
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
        half _BaseDarken, _BaseDarkenHeight, _Mottle, _MottleScale;
        fixed4 _PolypColor, _PolypCenterColor;
        half _PolypSpacing, _PolypSize, _PolypEmission, _Glossiness, _Metallic;

        sampler2D _DetailTex, _SurfaceNormal;
        half _DetailStrength, _NormalStrength, _TileSize, _TriplanarSharpness;

        struct Input
        {
            float3 objPos;
            float3 objN;
            float3 worldNormal;
            INTERNAL_DATA
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.objPos = v.vertex.xyz;
            o.objN = v.normal;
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

        // Triplanar weights w come from the object-space normal N; p is the position in tile units.
        float TriplanarDetail(float3 p, float3 w)
        {
            return tex2D(_DetailTex, p.zy).r * w.x + tex2D(_DetailTex, p.xz).r * w.y + tex2D(_DetailTex, p.xy).r * w.z;
        }

        void ApplyRelief(Input IN, float3 N, float3 p, float3 w, float s, inout SurfaceOutputStandard o)
        {
            float3 nX = UnpackScaleNormal(tex2D(_SurfaceNormal, p.zy), s);
            float3 nY = UnpackScaleNormal(tex2D(_SurfaceNormal, p.xz), s);
            float3 nZ = UnpackScaleNormal(tex2D(_SurfaceNormal, p.xy), s);
            nX = float3(nX.xy + N.zy, abs(nX.z) * N.x);
            nY = float3(nY.xy + N.xz, abs(nY.z) * N.y);
            nZ = float3(nZ.xy + N.xy, abs(nZ.z) * N.z);
            float3 objNormal = normalize(nX.zyx * w.x + nY.xzy * w.y + nZ.xyz * w.z);
            float3 wn = UnityObjectToWorldNormal(objNormal);
            // Unity's own tangent frame (INTERNAL_DATA): own wT/wB/wN interpolators exceeded the 10 of SM 3.0.
            float3 t = normalize(WorldNormalVector(IN, float3(1, 0, 0)));
            float3 b = normalize(WorldNormalVector(IN, float3(0, 1, 0)));
            float3 n = normalize(WorldNormalVector(IN, float3(0, 0, 1)));
            o.Normal = normalize(float3(dot(wn, t), dot(wn, b), dot(wn, n)));
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 body = _Color.rgb;
            float darken = lerp(_BaseDarken, 1.0, saturate(IN.objPos.y / max(_BaseDarkenHeight, 0.001)));
            body *= darken;
            body *= 1.0 + _Mottle * (valueNoise(IN.objPos * _MottleScale) * 2.0 - 1.0);

            float3 N = normalize(IN.objN);
            float3 p = IN.objPos / max(_TileSize, 0.01);
            float3 w = pow(abs(N), _TriplanarSharpness);
            w /= (w.x + w.y + w.z);
            float detail = TriplanarDetail(p, w);
            float fade = saturate(1.5 - 128.0 * length(fwidth(p)));
            body *= lerp(1.0, detail * 2.0, _DetailStrength);

            float d = cellDistance(IN.objPos / max(_PolypSpacing, 0.001));
            float ring = smoothstep(_PolypSize, _PolypSize * 0.6, d);
            float center = smoothstep(_PolypSize * 0.35, _PolypSize * 0.15, d);

            ApplyRelief(IN, N, p, w, _NormalStrength * fade * (1.0 - ring), o);

            float3 albedo = lerp(body, _PolypColor.rgb, ring);
            albedo = lerp(albedo, _PolypCenterColor.rgb, center);

            o.Albedo = albedo;
            o.Emission = _PolypColor.rgb * _PolypEmission * ring * (1.0 - center);
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
