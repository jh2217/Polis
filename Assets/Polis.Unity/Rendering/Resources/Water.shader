// Water surface for rivers, streams and lakes (WaterMeshBuilder, which documents what each UV channel holds).
//
// Where water is drawn at all comes from the exact depth above the drawn terrain (UV0.x): below 0 the water runs
// under the bank and is discarded. How the water looks comes from a smooth water field, blended across each tile from
// its four corners' water values with an S-curve, so it is smooth across tile edges and its shorelines curve instead
// of running straight within each triangle; a puddle around one wet vertex reads as a soft round pool, not a diamond.
// That field over how steeply the depth changes across the ground (UV0.y) is about the distance from the shoreline in
// tiles, which the foam and the shore's fade are measured in, so they are as wide on a steep bank as on a gentle one.
//
// Color and opacity go from shallow to deep with depth, on a curve that nears deep over a few metres, so a lake reads
// deep and a river lighter, and shallows let the ground show through; the sky tints the water where the camera sees it
// at a flatter angle. Foam rings the shore in a band that fades smoothly into the open water; water and foam both fade
// out over a stretch before the shoreline, so the shore blends into the ground; slowly drifting noise varies how far
// both reach, so neither edge runs straight. Both are measured from a little inside the smooth shoreline: blended with
// an S-curve, the field can cross 0 up to about a tenth of a tile beyond the exact shoreline, where the bank would cut
// the water off along a straight line, and the inset fades the water out before then. Zoomed out, the noise fades
// away with the ripples, since it would vary faster than the pixels; and every one of these transitions is kept at
// least _EdgeMinPixels wide on screen, so none can shrink below a pixel and alias. Zoomed out further still, where
// even an even band of foam is a pixel or two and reads as noise, the foam fades away too, leaving the water to fade
// softly into the ground. So by zoom: full detail close up; an even, pixel-safe foam band in the middle; no foam far
// out. Ripples tilt the surface, showing as faint light and shade. There is no
// specular glint: on a smooth procedural surface it draws thin bright curves rather than sparkles, which reads as oil
// rather than water. The ripples are two layers of gradient noise drifting different ways: noise has no straight
// crests, so unlike a sum of sine waves it never lines up into stripes or a grid, and it needs no textures. They fade
// out as the camera zooms out, where they would shrink to a few pixels and shimmer, leaving smooth water. World units
// are tiles (TerrainSpace).
//
// The same surface can be drawn with diagonal stripes, for the dam tool's flood preview (DamPlacer): water that is
// planned rather than there. The stripes are laid out in screen pixels, so they run diagonally however the camera is
// turned and stay as wide at every zoom; the foam, which outlines the area, stays solid. Off for water itself.
// Lives in a Resources folder so Shader.Find("Polis/Water") still works in builds.
Shader "Polis/Water"
{
    Properties
    {
        _ShallowColor ("Shallow color", Color) = (0.22, 0.62, 0.68, 1)
        _DeepColor ("Deep color", Color) = (0.04, 0.27, 0.52, 1)
        _DeepAt ("Two-thirds deep at (metres)", Float) = 2.5
        _ShallowOpacity ("Opacity where shallowest", Range(0, 1)) = 0.35
        _DeepOpacity ("Opacity where deep", Range(0, 1)) = 0.9
        _SkyColor ("Sky color", Color) = (0.62, 0.78, 0.92, 1)
        _SkyReflection ("Sky reflection at a flat view", Range(0, 1)) = 0.5
        _FoamColor ("Foam color (alpha: how opaque)", Color) = (0.92, 0.96, 1, 0.8)
        _FoamWidth ("Foam band (tiles from the shore)", Float) = 0.5
        _FoamBreakup ("Foam break-up", Range(0, 1)) = 0.6
        _ShoreSoftness ("Shore blend (tiles from the shore)", Float) = 0.3
        _ShoreInset ("Shore inset (tiles)", Float) = 0.12
        _EdgeMinPixels ("Softest shore and foam edge (pixels)", Float) = 1.5
        _FoamFadeOutPx ("Foam gone at or below (pixels per tile)", Float) = 3
        _FoamFadeInPx ("Foam full at or above (pixels per tile)", Float) = 6
        _RippleSize ("Ripple size (tiles)", Float) = 4
        _RippleSpeed ("Ripple drift (tiles per second)", Float) = 0.15
        _RippleStrength ("Ripple tilt", Range(0, 1)) = 0.3
        _RippleShading ("Ripple light and shade", Range(0, 1)) = 0.15
        _RippleFadeOutPx ("Ripples gone at or below (pixels per tile)", Float) = 6
        _RippleFadeInPx ("Ripples full at or above (pixels per tile)", Float) = 24
        _StripePixels ("Stripe repeat across (pixels, 0 for none)", Float) = 0
        _StripeGapOpacity ("Opacity between stripes (share of the stripes')", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            // Thin water (a stream a few centimetres deep) lies almost on the terrain; pull it toward the camera by the
            // smallest depth step so it does not flicker against the ground. Only the constant term: the slope-scaled
            // one grows with every screen pixel's footprint, lifting the water more the further the camera zooms out.
            Offset 0, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _DeepAt;
                half _ShallowOpacity;
                half _DeepOpacity;
                half4 _SkyColor;
                half _SkyReflection;
                half4 _FoamColor;
                float _FoamWidth;
                half _FoamBreakup;
                float _ShoreSoftness;
                float _ShoreInset;
                float _EdgeMinPixels;
                float _FoamFadeOutPx;
                float _FoamFadeInPx;
                float _RippleSize;
                float _RippleSpeed;
                half _RippleStrength;
                half _RippleShading;
                float _RippleFadeOutPx;
                float _RippleFadeInPx;
                float _StripePixels;
                half _StripeGapOpacity;
            CBUFFER_END

            // A pseudo-random unit-ish gradient for a lattice point.
            float2 LatticeGradient(float2 lattice)
            {
                lattice = float2(dot(lattice, float2(127.1, 311.7)), dot(lattice, float2(269.5, 183.3)));
                return -1.0 + 2.0 * frac(sin(lattice) * 43758.5453);
            }

            // Gradient noise: smooth bumps about one unit across, roughly -0.7 to 0.7, with no straight crests.
            float GradientNoise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float n00 = dot(LatticeGradient(cell), f);
                float n10 = dot(LatticeGradient(cell + float2(1, 0)), f - float2(1, 0));
                float n01 = dot(LatticeGradient(cell + float2(0, 1)), f - float2(0, 1));
                float n11 = dot(LatticeGradient(cell + float2(1, 1)), f - float2(1, 1));
                return lerp(lerp(n00, n10, u.x), lerp(n01, n11, u.x), u.y);
            }

            // The ripples' height at a point on the water, in units of _RippleSize: a coarse layer and a finer one,
            // drifting in different directions at different speeds, so the pattern changes shape as it moves.
            float RippleHeight(float2 position, float time)
            {
                float2 p = position / max(_RippleSize, 0.001);
                float drift = time * _RippleSpeed / max(_RippleSize, 0.001);
                return GradientNoise(p + drift * float2(0.8, 0.6))
                     + 0.5 * GradientNoise(p * 2.3 + drift * float2(-0.9, 1.4) + 17.0);
            }

            // How the ripples slope the surface at a point, from the change in their height across a short step either
            // way; about 1 at the steepest, before _RippleStrength scales it to a tilt.
            float2 RippleSlope(float2 position, float time)
            {
                const float offset = 0.05;
                float dx = RippleHeight(position + float2(offset, 0), time) - RippleHeight(position - float2(offset, 0), time);
                float dz = RippleHeight(position + float2(0, offset), time) - RippleHeight(position - float2(0, offset), time);
                return float2(dx, dz) * (max(_RippleSize, 0.001) / (2.0 * offset));
            }

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 cornersLow : TEXCOORD1;
                float2 cornersHigh : TEXCOORD2;
                float2 inTile : TEXCOORD3;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float depth : TEXCOORD1;
                float depthSlope : TEXCOORD2;
                float2 cornersLow : TEXCOORD3;
                float2 cornersHigh : TEXCOORD4;
                float2 inTile : TEXCOORD5;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.depth = input.uv.x;
                output.depthSlope = input.uv.y;
                output.cornersLow = input.cornersLow;
                output.cornersHigh = input.cornersHigh;
                output.inTile = input.inTile;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // Water under the bank is not drawn.
                clip(input.depth);

                // The smooth water field: the tile's corner values blended with an S-curve each way, which leaves no
                // crease along tile edges or triangle diagonals. Where it falls to 0 or below, the water fades out,
                // even if a sliver of the exact depth is left there.
                float2 blend = smoothstep(0.0, 1.0, input.inTile);
                float field = lerp(lerp(input.cornersLow.x, input.cornersLow.y, blend.x),
                                   lerp(input.cornersHigh.x, input.cornersHigh.y, blend.x), blend.y);
                float depth = max(field, 0.0);
                // Light passing through water fades exponentially with depth, so the color and opacity do too: two
                // thirds of the way to deep at _DeepAt, nearly all the way at three times it.
                half deepness = 1.0 - exp(-depth / max(_DeepAt, 0.001));
                half3 color = lerp(_ShallowColor.rgb, _DeepColor.rgb, deepness);
                half opacity = lerp(_ShallowOpacity, _DeepOpacity, deepness);

                // How many screen pixels a tile spans here, from how far the position moves between neighbouring
                // pixels: the same in an orthographic or a perspective view.
                float2 tilesPerPixel = fwidth(input.positionWS.xz);
                float pixelsPerTile = 1.0 / max(max(tilesPerPixel.x, tilesPerPixel.y), 1e-6);
                half rippleFade = saturate((pixelsPerTile - _RippleFadeOutPx) / max(_RippleFadeInPx - _RippleFadeOutPx, 0.001));

                float2 slope = RippleSlope(input.positionWS.xz, _Time.y) * (_RippleStrength * rippleFade);
                float3 normal = normalize(float3(-slope.x, 1.0, -slope.y));

                // Ripples show only as faint light and shade: brighter where they face the light, darker away. The
                // light's color is left out: tinting blue by a warm sun greys it toward purple.
                Light light = GetMainLight();
                half lit = 1.0 - _RippleShading + _RippleShading * saturate(dot(normal, light.direction) * 1.5);
                color *= lit;

                // Water reflects more of the sky the flatter it is seen (a Fresnel effect), and the ripples vary it.
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half grazing = pow(1.0 - saturate(dot(normal, view)), 2.0);
                color = lerp(color, _SkyColor.rgb, grazing * _SkyReflection);

                // About how far this point lies from the shoreline, in tiles, by the smooth field and by the exact
                // depth. Water standing level over level ground (a stream on a flat) has no shoreline in reach; the
                // floor on the slope keeps it far.
                // Both are capped at FarFromShore tiles: over a lake's flat bottom the depth barely changes, so depth
                // over its change runs to hundreds of tiles and jumps from pixel to pixel, which would blow up the
                // pixel-safe edge widths below. Nothing here reaches that far from the shore, so beyond it is just far.
                const float FarFromShore = 4.0;
                float slopeFloor = max(input.depthSlope, 0.02);
                // Measured from _ShoreInset inside the smooth shoreline (see the header).
                float shoreDistance = min(depth / slopeFloor, FarFromShore) - _ShoreInset;
                float exactShoreDistance = min(input.depth / slopeFloor, FarFromShore);

                // The least width, in the distance's own units, that a transition may have here: _EdgeMinPixels of
                // however much the distance changes from one pixel to the next.
                float minEdge = _EdgeMinPixels * fwidth(shoreDistance);
                float minExactEdge = _EdgeMinPixels * fwidth(exactShoreDistance);

                // Foam in a band along the shore, fading smoothly into the open water. Drifting noise stretches and
                // shrinks how far it reaches (from about a fifth to nearly twice _FoamWidth at full break-up), so its
                // inner edge wanders instead of following the mesh's straight triangle edges. The noise fades out with
                // the ripples as the camera zooms out, where it would vary faster than the pixels and flicker.
                float foamNoise = GradientNoise(input.positionWS.xz * 1.7 + _Time.y * float2(0.04, 0.03)) * rippleFade;
                float foamReach = _FoamWidth * (1.0 + _FoamBreakup * 1.2 * foamNoise);
                half foam = 1.0 - smoothstep(0.0, max(foamReach, minEdge), shoreDistance);
                // Far out, the foam fades away altogether (see the header).
                foam *= saturate((pixelsPerTile - _FoamFadeOutPx) / max(_FoamFadeInPx - _FoamFadeOutPx, 0.001));
                color = lerp(color, _FoamColor.rgb, foam * _FoamColor.a);
                opacity = max(opacity, foam * _FoamColor.a);

                // Water and foam alike fade out over a stretch before the shoreline, into the ground beneath; the same
                // noise widens and narrows the stretch, so the edge against the land is soft and does not run straight.
                float shoreReach = _ShoreSoftness * (1.0 + _FoamBreakup * 0.8 * foamNoise);
                opacity *= smoothstep(0.0, max(shoreReach, minEdge), shoreDistance);
                // Where the smooth shore lies beyond the exact one, the bank cuts the water off; fade it over a short
                // stretch there too, so that cut is never a hard line.
                opacity *= smoothstep(0.0, max(shoreReach * 0.4, minExactEdge), exactShoreDistance);

                if (_StripePixels > 0.0)
                {
                    // Pixels from the middle of the nearest stripe, measured across the stripes; a stripe and a gap
                    // are half the repeat each, with a pixel of blend between them.
                    float across = (input.positionCS.x + input.positionCS.y) * 0.7071068;
                    float fromMiddle = abs(frac(across / _StripePixels) - 0.5) * _StripePixels;
                    half stripe = saturate(_StripePixels * 0.25 - fromMiddle + 0.5);
                    opacity *= lerp(_StripeGapOpacity, 1.0, max(stripe, foam));
                }

                return half4(color, opacity);
            }
            ENDHLSL
        }
    }
}
