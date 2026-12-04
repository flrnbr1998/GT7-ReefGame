// Suspended particles (marine snow + larger flakes) drawn by MarineSnowRenderer as one static mesh of quads.
// Each quad carries a fixed seed position in [0,1)^3; the vertex shader adds the time-based drift and takes
// the result modulo the volume around the camera (see MarineSnowMath.WrapAroundCamera), so particles live
// in world space and the volume follows the camera without anything moving along with it.
//
// The underwater image effect runs before transparents and never reaches these quads, so they bring the
// water themselves: the same Beer-Lambert extinction and in-scatter colour as the geometry, plus depth
// darkening below the imagined surface and forward scattering towards the refracted sun.
Shader "Riff/MarineSnow"
{
    Properties
    {
        _Volume ("Volume", Vector) = (30, 20, 30, 0)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        // Premultiplied alpha: far particles fade into the water behind them without darkening it.
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float3 _Volume;
            float  _NearFadeStart;
            float  _NearFadeEnd;
            float  _SinkSpeed;
            float3 _Current;
            float  _Wander;

            float  _SnowDensity;
            float  _SnowSize;
            float  _FlakeDensity;
            float  _FlakeSize;
            float3 _ParticleColor;     // colour × brightness
            float  _Sparkle;

            float3 _Extinction;
            float3 _ScatterColor;
            float3 _DepthAttenuation;
            float  _DepthDarkening;
            float  _SurfaceHeight;
            float3 _SunDir;
            float  _SunGlow;
            float  _SunGlowSharpness;

            // Must match MarineSnowMath.
            static const float DensityFadeWidth = 0.05;
            static const float EdgeFadeWidth = 0.2;

            struct appdata
            {
                float4 vertex : POSITION;   // xyz = seed in [0,1)
                float4 corner : TEXCOORD0;  // xy = quad corner in [-1,1], z = rotation phase, w = spin speed
                float4 data   : TEXCOORD1;  // x = rank, y = 0 snow / 1 flake, z = size jitter, w = twinkle phase
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                float2 uv    : TEXCOORD0;
                float3 color : TEXCOORD1;
                float  alpha : TEXCOORD2;
                float  soft  : TEXCOORD3;
            };

            float3 Wrap(float3 offset)
            {
                return (frac(offset / _Volume + 0.5) - 0.5) * _Volume;
            }

            float3 LightAtHeight(float y)
            {
                return exp(-_DepthAttenuation * max(0, _SurfaceHeight - y));
            }

            v2f vert(appdata v)
            {
                v2f o;
                float t = _Time.y;
                float3 seed = v.vertex.xyz;
                bool flake = v.data.y > 0.5;
                float phase = v.data.w * 6.2831;

                // Straight current + sinking (each particle at its own speed) + a slow swirl around it.
                float sink = _SinkSpeed * (0.6 + 0.8 * v.data.z) * (flake ? 1.4 : 1.0);
                float3 basePos = seed * _Volume;
                float3 swirl = _Wander * float3(
                    sin(t * 0.13 + basePos.y * 0.21 + phase),
                    0.5 * sin(t * 0.09 + basePos.x * 0.17 + phase * 1.3),
                    sin(t * 0.11 + basePos.z * 0.19 + phase * 0.7));
                float3 world = basePos + (_Current - float3(0, sink, 0)) * t + swirl;

                float3 offset = Wrap(world - _WorldSpaceCameraPos);
                world = _WorldSpaceCameraPos + offset;
                float dist = length(offset);

                float density = flake ? _FlakeDensity : _SnowDensity;
                float drawn = saturate((density - v.data.x) / DensityFadeWidth);
                float3 edge = abs(offset) / (_Volume * 0.5);
                float edgeFade = saturate((1 - max(edge.x, max(edge.y, edge.z))) / EdgeFadeWidth);
                float nearFade = saturate((dist - _NearFadeStart) / max(_NearFadeEnd - _NearFadeStart, 0.001));
                float alpha = drawn * edgeFade * nearFade;

                // Slow tumble: rotate the quad around the view axis.
                float angle = v.corner.z * 6.2831 + t * v.corner.w;
                float s = sin(angle), c = cos(angle);
                float2 corner = float2(v.corner.x * c - v.corner.y * s, v.corner.x * s + v.corner.y * c);
                float size = (flake ? _FlakeSize : _SnowSize) * (0.6 + 0.8 * v.data.z) * 0.5;
                // Collapsed quads cost nothing in the rasteriser.
                size *= alpha > 0 ? 1 : 0;
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                world += (right * corner.x + up * corner.y) * size;
                o.pos = UnityWorldToClipPos(float4(world, 1));
                o.uv = v.corner.xy;

                float3 view = offset / max(dist, 0.001);
                float forward = pow(saturate(dot(view, _SunDir)), _SunGlowSharpness) * _SunGlow;
                float twinkle = pow(saturate(sin(t * 1.7 + phase * 3.0)), 12) * _Sparkle * (flake ? 0.3 : 1.0);
                float3 lit = _ParticleColor * lerp(1, LightAtHeight(world.y), _DepthDarkening) * (1 + forward + twinkle);

                float3 water = _ScatterColor * LightAtHeight(_WorldSpaceCameraPos.y);
                float3 transmittance = exp(-_Extinction * dist);
                o.color = lit * transmittance + water * (1 - transmittance);
                // The particle's own coverage fades with the water, so the far ones dissolve into it.
                o.alpha = alpha * dot(transmittance, 1.0 / 3.0);
                o.soft = flake ? 1.5 : 2.5;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                // Soft round falloff, no sprite texture and no hard edge.
                float r = saturate(1 - dot(i.uv, i.uv));
                float a = pow(r, i.soft) * i.alpha;
                return float4(i.color * a, a);
            }
            ENDCG
        }
    }

    Fallback Off
}
