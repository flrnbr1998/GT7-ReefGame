// Staghorn coral (Riff -> Setup Staghorn Coral): Acropora-style antlers, pale glowing branch tips and a fine
// corallite pattern. Vertex colors: r = darkening towards the base, b = share of the pale tip.
// The corallites are 3D cell noise on the object-space position, not UVs: the procedural branches have no UV layout,
// object space keeps the dots evenly sized on every branch; they fade out where they get smaller than a pixel.
// Relief and brightness pattern come from tiled textures, projected triplanar in object space because the branches
// have no UVs; the mesh tangents are only the frame the world-space relief is converted back to.
// Opaque on purpose: the underwater image effect only covers the opaque queue.
Shader "Riff/Staghorn Coral"
{
    Properties
    {
        _Color ("Body Color", Color) = (0.80, 0.52, 0.26, 1)
        _TipColor ("Tip Color", Color) = (0.96, 0.93, 1.0, 1)
        _TipGlow ("Tip Glow", Range(0,1)) = 0.15
        _CoralliteSpacing ("Corallite Spacing (m)", Float) = 0.06
        _CoralliteSize ("Corallite Size", Range(0.05,0.8)) = 0.35
        _CoralliteStrength ("Corallite Strength", Range(0,1)) = 0.4
        _Mottle ("Mottle", Range(0,1)) = 0.12
        _MottleScale ("Mottle Scale", Float) = 2
        _DetailTex ("Surface Detail (R)", 2D) = "grey" {}
        _DetailStrength ("Detail Strength", Range(0,1)) = 0.5
        _SurfaceNormal ("Surface Normal", 2D) = "bump" {}
        _NormalStrength ("Normal Strength", Range(0,2)) = 0.8
        _TileSize ("Tile Size (m)", Float) = 0.6
        _TriplanarSharpness ("Triplanar Sharpness", Range(1,8)) = 4
        _Glossiness ("Smoothness", Range(0,1)) = 0.2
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

        fixed4 _Color, _TipColor;
        half _TipGlow, _CoralliteSpacing, _CoralliteSize, _CoralliteStrength;
        half _Mottle, _MottleScale, _Glossiness, _Metallic;

        sampler2D _DetailTex, _SurfaceNormal;
        half _DetailStrength, _NormalStrength, _TileSize, _TriplanarSharpness;

        struct Input
        {
            float3 objPos;
            float3 objN;
            float3 worldNormal;
            INTERNAL_DATA
            float4 color : COLOR;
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
            float3 body = _Color.rgb * IN.color.r;
            body *= 1.0 + _Mottle * (valueNoise(IN.objPos * _MottleScale) * 2.0 - 1.0);
            float3 N = normalize(IN.objN);
            float3 p = IN.objPos / max(_TileSize, 0.01);
            float3 w = pow(abs(N), _TriplanarSharpness);
            w /= (w.x + w.y + w.z);
            float detail = TriplanarDetail(p, w);
            float fade = saturate(1.5 - 128.0 * length(fwidth(p)));
            body *= lerp(1.0, detail * 2.0, _DetailStrength);

            float3 cellPos = IN.objPos / max(_CoralliteSpacing, 0.001);
            float d = cellDistance(cellPos);
            float ring = smoothstep(_CoralliteSize, _CoralliteSize * 0.6, d);
            float center = smoothstep(_CoralliteSize * 0.35, _CoralliteSize * 0.15, d);
            float strength = _CoralliteStrength * saturate(1.5 - 2.0 * length(fwidth(cellPos)));

            float3 albedo = lerp(body, body * 1.35, ring * strength);
            albedo *= 1.0 - 0.5 * center * strength;
            albedo = lerp(albedo, _TipColor.rgb, IN.color.b);

            ApplyRelief(IN, N, p, w, _NormalStrength * fade * (1.0 - IN.color.b), o);

            o.Albedo = albedo;
            o.Emission = _TipColor.rgb * _TipGlow * IN.color.b;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
