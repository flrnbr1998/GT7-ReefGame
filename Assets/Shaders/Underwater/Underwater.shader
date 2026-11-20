// Fullscreen underwater pass, run after opaque geometry (see UnderwaterCameraEffect).
// Reconstructs the world position from the depth texture and applies per-channel Beer-Lambert
// absorption plus in-scattering, and darkens lit geometry with its depth below the imagined surface.
// Open water depends on the view direction: a soft Snell's window with the refracted sun overhead,
// darker scattered blue towards the floor. There is no surface mesh; the surface exists only here.
// Caustics are projected onto the geometry from the reconstructed world position, then the image is
// graded and vignetted. With the distance blur on, grading and vignette move to the composite pass.
//
// Pass 0: water (absorption, caustics), optionally graded + vignetted
// Pass 1: 4-tap downsample blur
// Pass 2: distance-weighted mix of sharp and blurred image, graded + vignetted
Shader "Hidden/Riff/Underwater"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

    // World-space rays to the far-plane corners, scaled so their view-space z is 1.
    // Rows: bottom-left, bottom-right, top-left, top-right.
    float4x4 _FrustumRays;

    float3 _Extinction;
    float3 _ScatterColor;
    float3 _DepthAttenuation;
    float  _DepthDarkening;
    float  _SurfaceHeight;
    float  _FarFadeStart;
    // Passed explicitly: Blit's own ortho setup must not leak into the fade distance.
    float  _CameraFar;

    float  _LookUpEnabled;
    float3 _SunDir;
    float3 _SurfaceLight;
    float2 _WindowCosRange;
    float  _HaloSharpness;
    float  _HaloIntensity;
    float  _NadirBrightness;
    float  _RippleStrength;
    float  _RippleScale;
    float  _RippleSpeed;

    sampler2D _CausticsTex;
    float  _CausticsEnabled;
    float3 _CausticsColor;          // colour × intensity
    float  _CausticsTileSize;       // metres per texture tile
    float  _CausticsEdgeRange;      // cell widths that map to 1 in the texture
    float  _CausticsLineWidth;      // cell widths
    float  _CausticsSharpness;
    float  _CausticsDistortion;     // metres
    float  _CausticsDistortionFrequency;
    float  _CausticsSpeed;          // metres per second
    float  _CausticsLayerScale;
    float  _CausticsSplit;
    float  _CausticsNormalBias;
    float  _CausticsAdditive;
    float  _CausticsDepthFade;
    float  _CausticsFadeStart;
    float  _CausticsFadeEnd;

    float  _FinishInPass;
    float3 _GradingGain;
    float  _GradingContrast;
    float  _GradingPivot;
    float  _GradingSaturation;
    float3 _GradingGamma;
    float3 _GradingLift;
    float  _VignetteIntensity;
    float  _VignetteRadius;
    float  _VignetteSoftness;
    float3 _VignetteColor;

    // Composite pass: _MainTex is still the camera source there, only so vert() sees the same UV flip as
    // in the water pass; the sharp image comes from _SharpTex.
    sampler2D _SharpTex;
    sampler2D _BlurTex;
    float  _BlurRadius;
    float  _BlurStart;
    float  _BlurEnd;
    float  _BlurStrength;

    // Depth values this close to the far plane mean nothing was drawn: open water.
    static const float BackgroundDepth01 = 0.9999;

    // Drift directions of the two caustics layers (unit length, roughly perpendicular) and the tile offset
    // of the second, so their webs never start out aligned.
    static const float2 LayerADrift  = float2(0.8, 0.6);
    static const float2 LayerBDrift  = float2(-0.6, 0.8);
    static const float2 LayerBOffset = float2(0.37, 0.71);
    // Ratio between the two warp axes; irrational so the warp has no visible period.
    static const float  WarpAxisRatio = 1.618;

    // Normalised screen distance: 0 in the centre, 1 at the middle of each edge. Not aspect-corrected,
    // which is what makes the vignette oval.
    static const float2 ScreenCentre = float2(0.5, 0.5);
    static const float  ScreenEdge = 0.5;

    struct v2f
    {
        float4 pos     : SV_POSITION;
        float2 uv      : TEXCOORD0;
        float2 uvDepth : TEXCOORD1;
        float3 ray     : TEXCOORD2;
    };

    v2f vert(appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        o.uvDepth = v.texcoord;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0) o.uvDepth.y = 1 - o.uvDepth.y;
        #endif
        // Blit draws a quad whose vertices sit exactly on the screen corners.
        int corner = (o.uvDepth.x > 0.5 ? 1 : 0) + (o.uvDepth.y > 0.5 ? 2 : 0);
        o.ray = _FrustumRays[corner].xyz;
        return o;
    }

    float3 LightAtHeight(float y)
    {
        return exp(-_DepthAttenuation * max(0, _SurfaceHeight - y));
    }

    // Interfering sines on the imagined surface plane; roughly in [-1, 1].
    float Ripple(float2 p, float t)
    {
        return (sin(p.x + t * 1.3)
              + sin(p.y * 1.3 - t * 1.1)
              + sin((p.x + p.y) * 0.7 + t * 0.9)
              + 0.5 * sin((p.x - p.y) * 1.7 - t * 1.6)) / 3.5;
    }

    // Colour of open water in a view direction. Also used as the in-scattering colour for geometry,
    // so silhouettes fade into exactly the water behind them.
    float3 OpenWater(float3 dir)
    {
        float3 scattered = _ScatterColor * LightAtHeight(_WorldSpaceCameraPos.y);
        if (_LookUpEnabled < 0.5) return scattered;

        float3 water = scattered * lerp(_NadirBrightness, 1, saturate(dir.y * 0.5 + 0.5));

        float up = max(dir.y, 0.02);
        float ripple = Ripple(dir.xz / up * _RippleScale, _Time.y * _RippleSpeed);
        float wobble = ripple * _RippleStrength;

        float window = smoothstep(_WindowCosRange.x, _WindowCosRange.y, dir.y + wobble * 0.05);
        float halo = pow(saturate(dot(dir, _SunDir) + wobble * 0.02), _HaloSharpness) * _HaloIntensity;

        // Skylight is absorbed along the slanted path up through the water column.
        float pathToSurface = max(0, _SurfaceHeight - _WorldSpaceCameraPos.y) / up;
        float3 throughWater = exp(-_Extinction * pathToSurface);

        return water + _SurfaceLight * (window * (1 + wobble) + halo) * throughWater;
    }

    // Reconstructed from the depth buffer, so no material needs a normal pass. Facing the camera by
    // construction; at silhouettes it tilts sideways, which keeps caustics off depth edges.
    float3 SurfaceNormal(float3 worldPos, float3 viewOffset)
    {
        float3 n = normalize(cross(ddy(worldPos), ddx(worldPos)));
        return dot(n, viewOffset) > 0 ? -n : n;
    }

    // The texture holds the distance to the nearest cell border; the glow around it is drawn here so
    // width and sharpness stay tunable and bilinear filtering keeps the lines smooth at any size.
    float WebGlow(float2 uv)
    {
        float edge = tex2D(_CausticsTex, uv).r * _CausticsEdgeRange;
        return 1 - smoothstep(0, _CausticsLineWidth, edge);
    }

    float3 Web(float2 uv)
    {
        float2 split = float2(_CausticsSplit, _CausticsSplit * 0.5);
        return float3(WebGlow(uv + split), WebGlow(uv), WebGlow(uv - split));
    }

    // Slow sinusoidal domain warp in metres: the web bends and breathes instead of only sliding.
    float2 Warp(float2 p, float t)
    {
        float2 q = p * _CausticsDistortionFrequency;
        return _CausticsDistortion * float2(sin(q.y + t), sin(q.x * WarpAxisRatio - t * WarpAxisRatio));
    }

    // Two drifting, warped webs combined with min(): light focuses only where both glows overlap, so the
    // lines thin, split and merge as the layers move. pow() then sharpens the result into hard lines.
    float3 Caustics(float3 worldPos, float3 normal, float dist)
    {
        if (_CausticsEnabled < 0.5) return 0;

        // Projected along the refracted sun, so the pattern slides over slopes like real light would.
        float2 p = worldPos.xz - _SunDir.xz / _SunDir.y * worldPos.y;
        float drift = _Time.y * _CausticsSpeed;
        float warpTime = drift * _CausticsDistortionFrequency;

        float2 pa = p + Warp(p, warpTime) + LayerADrift * drift;
        float2 pb = (p + Warp(p.yx, -warpTime)) * _CausticsLayerScale + LayerBDrift * drift;
        float3 a = Web(pa / _CausticsTileSize);
        float3 b = Web(pb / _CausticsTileSize + LayerBOffset);
        float3 web = pow(min(a, b), _CausticsSharpness);

        // Biased Lambert: surfaces turned away from the sun (plant leaves, rock flanks) still catch some.
        float facing = saturate(dot(normal, _SunDir) * (1 - _CausticsNormalBias) + _CausticsNormalBias);
        float depth = exp(-_CausticsDepthFade * max(0, _SurfaceHeight - worldPos.y));
        float nearby = 1 - smoothstep(_CausticsFadeStart, _CausticsFadeEnd, dist);
        return web * _CausticsColor * facing * depth * nearby;
    }

    float3 Grade(float3 c)
    {
        c *= _GradingGain;
        // Photographic contrast: a power curve through the pivot never pushes shadows below zero.
        c = _GradingPivot * pow(max(c, 0) / _GradingPivot, _GradingContrast);
        c = max(0, lerp(Luminance(c).xxx, c, _GradingSaturation));
        c = pow(c, 1 / _GradingGamma);
        c += _GradingLift * (1 - saturate(c));
        return c;
    }

    float3 Vignette(float3 c, float2 uv)
    {
        float d = length(uv - ScreenCentre) / ScreenEdge;
        float v = smoothstep(_VignetteRadius, _VignetteRadius + _VignetteSoftness, d) * _VignetteIntensity;
        return lerp(c, _VignetteColor, v);
    }

    float3 Finish(float3 c, float2 uv)
    {
        return Vignette(Grade(c), uv);
    }

    float4 fragWater(v2f i) : SV_Target
    {
        float3 scene = tex2D(_MainTex, i.uv).rgb;
        float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uvDepth);
        float eyeDepth = LinearEyeDepth(rawDepth);

        float3 water = OpenWater(normalize(i.ray));

        float3 offset = i.ray * eyeDepth;
        float3 worldPos = _WorldSpaceCameraPos + offset;
        float dist = length(offset);

        // Screen-space derivatives must run before any per-pixel branch.
        float3 normal = SurfaceNormal(worldPos, offset);
        float3 lit = scene * lerp(1, LightAtHeight(worldPos.y), _DepthDarkening);
        // Multiplicative keeps the surface colour; the additive share keeps lines bright on dark surfaces.
        float3 caustics = Caustics(worldPos, normal, dist);
        lit += lit * caustics + caustics * _CausticsAdditive;

        float3 transmittance = exp(-_Extinction * dist);
        transmittance *= 1 - smoothstep(_FarFadeStart * _CameraFar, _CameraFar, eyeDepth);
        float3 color = lit * transmittance + water * (1 - transmittance);

        color = Linear01Depth(rawDepth) > BackgroundDepth01 ? water : color;
        if (_FinishInPass > 0.5) color = Finish(color, i.uv);
        return float4(color, 1);
    }

    // Four bilinear taps on the diagonals: a cheap tent blur while downsampling.
    float4 fragBlur(v2f_img i) : SV_Target
    {
        float2 o = _MainTex_TexelSize.xy * _BlurRadius;
        float3 c = tex2D(_MainTex, i.uv + float2( o.x,  o.y)).rgb
                 + tex2D(_MainTex, i.uv + float2(-o.x,  o.y)).rgb
                 + tex2D(_MainTex, i.uv + float2( o.x, -o.y)).rgb
                 + tex2D(_MainTex, i.uv + float2(-o.x, -o.y)).rgb;
        return float4(c * 0.25, 1);
    }

    float4 fragComposite(v2f i) : SV_Target
    {
        float3 sharp = tex2D(_SharpTex, i.uv).rgb;
        float3 blurred = tex2D(_BlurTex, i.uv).rgb;
        float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uvDepth);
        float dist = length(i.ray * LinearEyeDepth(rawDepth));
        float amount = smoothstep(_BlurStart, _BlurEnd, dist) * _BlurStrength;
        return float4(Finish(lerp(sharp, blurred, amount), i.uv), 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragWater
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment fragBlur
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragComposite
            ENDCG
        }
    }

    Fallback Off
}
