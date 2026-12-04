// Fullscreen underwater pass, run after opaque geometry (see UnderwaterCameraEffect).
// Reconstructs the world position from the depth texture and applies per-channel Beer-Lambert
// absorption plus in-scattering, and darkens lit geometry with its depth below the imagined surface.
// Open water depends on the view direction: a soft Snell's window with the refracted sun overhead,
// darker scattered blue towards the floor. There is no surface mesh: looking up, the view ray is cut with the
// plane y = _SurfaceHeight, bent by an analytic wave field (UnderwaterSurfaceMath mirrors it) and refracted into
// the sky or, beyond the critical angle, mirrors the deep water below.
// Caustics are projected onto the geometry from the reconstructed world position, then the image is
// graded and vignetted. With the distance blur on, grading and vignette move to the composite pass.
//
// Pass 0: water (absorption, caustics), optionally graded + vignetted
// Pass 1: 4-tap downsample blur
// Pass 2: distance-weighted mix of sharp and blurred image, graded + vignetted
// Pass 3: god rays — half-resolution raymarch (shaft light in r, eye depth in g), upsampled depth-aware in pass 0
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

    float  _SurfaceEnabled;
    float3 _SunDirAir;
    float3 _SurfaceSky;             // look sky colour × surface light colour
    float3 _SurfaceSun;             // surface light colour × look sun intensity
    float3 _ReflectionTint;
    float  _HighlightIntensity;
    float  _HighlightSharpness;
    float  _WaveStrength;
    float  _VisibleDepth;
    float  _WaveAmplitude;
    float  _WaveLength;
    float  _WaveSpeed;
    float2 _WaveDirection;          // cos, sin of the main swell's travel direction
    float  _CurvatureScale;         // 1 / summed curvature of all waves
    float  _SwellCurvatureScale;    // 1 / summed curvature of the swell alone (god rays)
    float  _EdgeSoftness;
    float  _SunCoreSharpness;
    float  _SunCoreIntensity;
    float  _SunGlowSharpness;
    float  _SunGlowIntensity;
    float  _SunStreakIntensity;
    float  _SunStreakCount;
    float  _PixelAngle;             // radians covered by one pixel vertically

    // UnderwaterSurfaceMath: four swell components and a fine octave, rotated against the main swell.
    static const int SurfaceWaveCount = 6;
    static const int SurfaceSwellCount = 4;
    static const float WavelengthRatio[6] = { 1, 0.61, 0.37, 0.23, 0.113, 0.071 };
    static const float AmplitudeRatio[6]  = { 1, 0.55, 0.32, 0.18, 0.07, 0.045 };
    static const float2 WaveRotation[6]   = { float2(1, 0), float2(0.78801, 0.61566), float2(0.68200, -0.73135),
                                              float2(-0.19081, 0.98163), float2(0.43837, 0.89879), float2(0.92050, -0.39073) };
    static const float WavePhase[6]       = { 0, 1.7, 4.1, 2.6, 5.3, 0.9 };
    static const float WaterIor = 1.333;
    static const float NormalReflectance = 0.0204;
    static const float WaveFilterStart = 0.2;
    static const float WaveFilterEnd = 0.5;
    static const float Gravity = 9.81;
    static const float MinUpward = 1e-3;
    static const float LogVisibilityAtDepth = -2.302585;   // ln(UnderwaterSurfaceMath.VisibilityAtVisibleDepth)
    // Focusing crests sit around a curvature of this share of the maximum; it maps them to 1.
    static const float HighlightGain = 2.5;
    static const float ShaftContrast = 1.5;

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

    float  _GodRaysEnabled;
    sampler2D _GodRaysTex;
    float4 _GodRaysTex_TexelSize;
    float3 _GodRayColor;            // surface light × intensity
    float  _GodRaySteps;
    float  _GodRayMaxDistance;
    float  _GodRayLength;           // metres along the sun until 1/e
    float  _GodRaySharpness;
    static const int MaxGodRaySteps = 16;   // MarineSnowMath.MaxGodRaySteps
    // Depth difference (metres) at which a low-resolution sample stops counting for a full-resolution pixel.
    static const float GodRayDepthTolerance = 0.5;
    static const float2 BilateralOffsets[4] = { float2(0, 0), float2(1, 0), float2(0, 1), float2(1, 1) };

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

    // Slope (dh/dx, dh/dz) in xy and Laplacian in z of the wave field at p. Waves smaller than the pixel
    // footprint fade out, so distant water is filtered instead of flickering. Longer waves travel faster.
    float3 SurfaceWaves(float2 p, float t, float footprint, int count)
    {
        float3 r = 0;
        [unroll]
        for (int i = 0; i < SurfaceWaveCount; i++)
        {
            if (i >= count) break;
            float len = _WaveLength * WavelengthRatio[i];
            float weight = 1 - smoothstep(WaveFilterStart, WaveFilterEnd, footprint / len);
            float k = 6.2831853 / len;
            float2 rot = WaveRotation[i];
            float2 d = float2(_WaveDirection.x * rot.x - _WaveDirection.y * rot.y,
                              _WaveDirection.x * rot.y + _WaveDirection.y * rot.x);
            float a = _WaveAmplitude * AmplitudeRatio[i] * weight;
            float s, c;
            sincos(k * dot(d, p) - sqrt(Gravity * k) * _WaveSpeed * t + WavePhase[i], s, c);
            r.xy += d * (a * k * c);
            r.z -= a * k * k * s;
        }
        return r;
    }

    // Faint radial rays around the refracted sun, in direction space so they do not swim when the camera turns.
    float SunStreaks(float3 dir)
    {
        if (_SunStreakIntensity <= 0) return 0;
        float3 b1 = normalize(cross(_SunDir, float3(0, 0, 1)));
        float3 b2 = cross(_SunDir, b1);
        float angle = atan2(dot(dir, b2), dot(dir, b1));
        float rays = pow(abs(cos(angle * _SunStreakCount * 0.5)), 8) * (0.65 + 0.35 * sin(angle * 7 + _Time.y * 0.15));
        return rays * pow(saturate(dot(dir, _SunDir)), 30) * _SunStreakIntensity;
    }

    // The surface `hitDist` metres along dir, over `background` (open water in that direction). Inside the
    // window: sky, sun and the streaks where waves focus the light; outside: the deep water mirrored. It fades
    // into the background with the path through the water, which leaves a darker band towards the horizon.
    float3 SurfaceFromBelow(float3 dir, float hitDist, float3 background)
    {
        float2 p = _WorldSpaceCameraPos.xz + dir.xz * hitDist;
        float footprint = hitDist * _PixelAngle / max(dir.y, 0.05);
        float3 w = SurfaceWaves(p, _Time.y, footprint, SurfaceWaveCount);
        float3 n = normalize(float3(-w.x * _WaveStrength, 1, -w.y * _WaveStrength));

        float cosI = dot(dir, n);
        float c = saturate(cosI);
        float sinAir2 = WaterIor * WaterIor * (1 - c * c);
        float cosAir = sqrt(max(0, 1 - sinAir2));
        float schlick = NormalReflectance + (1 - NormalReflectance) * pow(1 - cosAir, 5);
        float reflectance = cosI <= 0 ? 1 : lerp(schlick, 1, smoothstep(1 - _EdgeSoftness, 1, sinAir2));

        // Meaningless under total reflection, but weighted out by the reflectance there.
        float3 air = normalize(WaterIor * dir + (cosAir - WaterIor * cosI) * n);
        float sunDot = saturate(dot(air, _SunDirAir));
        float3 sky = _SurfaceSky * (0.55 + 0.45 * saturate(air.y));
        float sun = pow(sunDot, _SunCoreSharpness) * _SunCoreIntensity + pow(sunDot, _SunGlowSharpness) * _SunGlowIntensity;
        float focus = pow(saturate(-w.z * _WaveStrength * _CurvatureScale * HighlightGain), _HighlightSharpness);
        float highlight = focus * _HighlightIntensity * (0.3 + 0.7 * pow(sunDot, 8));
        float3 through = sky + _SurfaceSun * (sun + highlight + SunStreaks(dir));

        float3 mirrored = OpenWater(reflect(dir, n)) * _ReflectionTint;
        float3 surface = lerp(through, mirrored, reflectance);

        float x = hitDist / _VisibleDepth;
        return lerp(background, surface, exp(LogVisibilityAtDepth * x * x));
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

    // Shafts are where the surface focuses the light: the curvature of the same swell that draws the highlights
    // overhead, sampled where the refracted sun ray through p entered the water. The fine octave is left out —
    // it would only add noise at the few raymarch steps.
    float ShaftMask(float3 p, float t)
    {
        float up = max(_SunDir.y, 0.01);
        float2 entry = p.xz + _SunDir.xz / up * (_SurfaceHeight - p.y);
        float curvature = -SurfaceWaves(entry, t, 0, SurfaceSwellCount).z * _WaveStrength * _SwellCurvatureScale;
        return pow(saturate(curvature * ShaftContrast + 0.5), _GodRaySharpness);
    }

    // Interleaved gradient noise: offsets the first step per pixel so the few steps do not band.
    float StepJitter(float2 pixel)
    {
        return frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
    }

    float4 fragGodRays(v2f i) : SV_Target
    {
        float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uvDepth);
        float eyeDepth = LinearEyeDepth(rawDepth);
        float3 dir = normalize(i.ray);
        float hitDist = Linear01Depth(rawDepth) > BackgroundDepth01 ? _GodRayMaxDistance : length(i.ray * eyeDepth);
        float dist = min(hitDist, _GodRayMaxDistance);

        int steps = (int)_GodRaySteps;
        float stepLength = dist / max(_GodRaySteps, 1);
        float jitter = StepJitter(i.pos.xy);
        float t = _Time.y;
        float extinction = dot(_Extinction, 1.0 / 3.0);
        float up = max(_SunDir.y, 0.01);

        float light = 0;
        [loop]
        for (int s = 0; s < MaxGodRaySteps; s++)
        {
            if (s >= steps) break;
            float along = (s + jitter) * stepLength;
            float3 p = _WorldSpaceCameraPos + dir * along;
            float belowSurface = max(0, _SurfaceHeight - p.y) / up;
            float falloff = exp(-belowSurface / _GodRayLength);
            // Light scattered at p is absorbed on its way back to the eye and fades out towards the march end.
            float toEye = exp(-extinction * along) * (1 - along / _GodRayMaxDistance);
            light += ShaftMask(p, t) * falloff * toEye * stepLength;
        }

        // Forward scattering with a peak towards the sun, so the parallel shafts read as a fan out of the sun spot.
        float sunward = saturate(dot(dir, _SunDir));
        float phase = 0.3 + 0.7 * pow(dot(dir, _SunDir) * 0.5 + 0.5, 4) + 1.5 * pow(sunward, 16);
        return float4(light * phase / _GodRayMaxDistance, eyeDepth, 0, 1);
    }

    // Joint bilateral upsample: of the four nearest half-resolution samples, those whose depth is close to
    // this pixel's depth count, so shafts behind a silhouette do not smear onto it.
    float GodRaysAt(float2 uv, float eyeDepth)
    {
        if (_GodRaysEnabled < 0.5) return 0;
        float2 texel = _GodRaysTex_TexelSize.xy;
        float2 grid = uv / texel - 0.5;
        float2 base = floor(grid);
        float2 f = grid - base;
        float sum = 0, weights = 0;
        [unroll]
        for (int k = 0; k < 4; k++)
        {
            float2 o = BilateralOffsets[k];
            float2 s = tex2Dlod(_GodRaysTex, float4((base + o + 0.5) * texel, 0, 0)).rg;
            float2 b = lerp(1 - f, f, o);
            float w = b.x * b.y / (GodRayDepthTolerance + abs(s.y - eyeDepth));
            sum += s.x * w;
            weights += w;
        }
        return weights > 0 ? sum / weights : 0;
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

        float3 dir = normalize(i.ray);
        float3 water = OpenWater(dir);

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

        bool background = Linear01Depth(rawDepth) > BackgroundDepth01;
        color = background ? water : color;

        // Only where nothing drawn lies in front of the surface (geometry above the water counts as behind it).
        if (_SurfaceEnabled > 0.5 && dir.y > MinUpward && _WorldSpaceCameraPos.y < _SurfaceHeight)
        {
            float hitDist = (_SurfaceHeight - _WorldSpaceCameraPos.y) / dir.y;
            // Beyond 2.5 × the visible depth less than a millionth is left: skip the whole surface there.
            if ((background || hitDist < dist) && hitDist < _VisibleDepth * 2.5)
                color = SurfaceFromBelow(dir, hitDist, water);
        }
        color += _GodRayColor * GodRaysAt(i.uv, eyeDepth);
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
            #pragma target 3.0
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

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragGodRays
            #pragma target 3.0
            ENDCG
        }
    }

    Fallback Off
}
