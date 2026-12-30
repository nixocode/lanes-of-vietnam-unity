// The ground. Vertex colour carries the terrain's own masks, computed from the
// same features as its heights (GroundView.Masks): r track, g disturbed earth,
// b wet ruts. The dirt is where the track is because both come from one
// function — the three.js build kept a second copy of the track's curve in a
// shader and the two drifted apart.
//
// Five scanned layers (tools/art/terrain_pack.py; sources in ASSETS.md), an
// albedo (+ height) and a normal each: 0 grass floor, 1 verge, 2 track,
// 3 disturbed earth, 4 dry grass (the field's rough meadow, laid over the
// grass floor in broad patches by noise, PLAN §12.108). Separate textures rather than arrays, because only 2D
// textures can be crunched for the download. The masks
// say how much of each; each layer's height says which wins where they meet, so
// dirt shows first in the low gaps of the grass rather than in a smooth fade.
//
// Tiling is the enemy at a lens this long: a camera looking along 100 m of
// ground sees hundreds of repeats. Three things break it up:
//   - the scans were flattened at low frequency when packed, so no single
//     tile has a patch that repeats;
//   - large-scale variation comes back as noise in world space (it never
//     repeats), in brightness and in where the verge breaks into the grass;
//   - each albedo has a second read, rotated 37 degrees and at 0.8 of the
//     frequency. Near the camera, world-space noise picks one or the other in
//     ~5 m patches, so neighbouring stretches never repeat; far off the two
//     are averaged, which dissolves the grid a single period would draw.
//
// And the ground close to (PLAN §12.127): within _Near.y metres of the camera, which only the soldier's view comes (the
// battle view's nearest ground is 23 m off), four more scans as a detail over whatever layer the ground is there: leaf
// litter under the grass, mud and leaves on the verge, a muddy track, forest mud on the dug earth. One texture, a channel
// each, the scan's brightness over its own average; its slopes are the light across it. Past _Near.y it is not read.
Shader "LOV/Ground"
{
    Properties
    {
        _Albedo0 ("Grass floor: albedo (RGB) + height (A)", 2D) = "grey" {}
        _Normal0 ("Grass floor: normal", 2D) = "bump" {}
        _Albedo1 ("Verge: albedo + height", 2D) = "grey" {}
        _Normal1 ("Verge: normal", 2D) = "bump" {}
        _Albedo2 ("Track: albedo + height", 2D) = "grey" {}
        _Normal2 ("Track: normal", 2D) = "bump" {}
        _Albedo3 ("Disturbed earth: albedo + height", 2D) = "grey" {}
        _Normal3 ("Disturbed earth: normal", 2D) = "bump" {}
        _Albedo4 ("Dry grass: albedo + height", 2D) = "grey" {}
        _Normal4 ("Dry grass: normal", 2D) = "bump" {}
        _Tile4 ("Dry grass: metres per repeat", Float) = 2.6
        _Field ("Field: dry patch scale (1/m), most of the floor dry, clump strength, clump scale (1/m)", Vector) = (0.045, 0.75, 0.32, 0.55)
        _DryTint ("Dry grass: tint", Color) = (0.8, 0.86, 0.82, 1)
        _Tile ("Metres per repeat, per layer", Vector) = (1.6, 3.0, 2.2, 1.5)
        _Smooth ("Smoothness, per layer", Vector) = (0.08, 0.1, 0.14, 0.1)
        _NormalScale ("Normal strength", Float) = 1
        _BlendDepth ("Height-blend depth", Range(0.02, 1)) = 0.2
        _Macro ("Macro variation: scale (1/m), brightness, verge patches, far averaging", Vector) = (0.035, 0.22, 0.55, 0.45)
        _Cavity ("Cavity occlusion at height 0", Range(0, 1)) = 0.3
        _GradScale ("Texture gradient scale (1 = no mip bias)", Range(1, 3)) = 2
        _NearDetail ("Near detail: R litter, G verge, B track, A earth (brightness over average, 0.5 = 1)", 2D) = "grey" {}
        _Near ("Near detail: full within (m), gone at (m), metres per repeat, texels across", Vector) = (9, 15, 2, 1024)
        _NearStrength ("Near detail: brightness, relief (m of height for the full range)", Vector) = (1, 0.02, 0, 0)
        [Enum(Off,0,Albedo,1,Normal,2,Layers,3,Lit flat normal,4,Grey card,5,Contact shade,6)] _DebugView ("Debug view", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "LOVLit.hlsl"

        TEXTURE2D(_Albedo0); SAMPLER(sampler_Albedo0);
        TEXTURE2D(_Albedo1); TEXTURE2D(_Albedo2); TEXTURE2D(_Albedo3); TEXTURE2D(_Albedo4);
        TEXTURE2D(_Normal0); SAMPLER(sampler_Normal0);
        TEXTURE2D(_Normal1); TEXTURE2D(_Normal2); TEXTURE2D(_Normal3); TEXTURE2D(_Normal4);
        TEXTURE2D(_NearDetail);

        // Where things meet the ground (ContactShade.cs, PLAN §12.210): the share of the sky the ground sees, baked from
        // above when a map is built, a byte a texel over a rectangle of the world. Globals, set by ContactShade, so outside
        // the material's buffer: x and z of the rectangle's corner and 1 / its size along each; the strength (0 with
        // nothing baked, and so nothing done) and how much of it the sun's light takes too.
        TEXTURE2D(_LovContact); SAMPLER(sampler_LovContact);
        float4 _LovContactRect;
        half4 _LovContactOn;

        // Read at the ground's vertices, not its pixels. A pixel of the ground already reads fifteen textures with the
        // sun's shadow, the clouds' cookie and the sky's reflection, and a browser promises a shader sixteen (WebGL 2's
        // least); the vertices have sixteen of their own. Over the field they are 0.4 m apart (GroundView's first band),
        // close enough for a shade that changes over half a metre and more, and down a trench's wall it runs from the lip
        // to the floor as the wall does.
        half LOV_ContactAt(float3 positionWS)
        {
            float2 uv = (positionWS.xz - _LovContactRect.xy) * _LovContactRect.zw;
            half seen = SAMPLE_TEXTURE2D_LOD(_LovContact, sampler_LovContact, saturate(uv), 0).r;
            return all(uv == saturate(uv)) ? seen : 1;
        }

        CBUFFER_START(UnityPerMaterial)
            float4 _Tile;
            half4 _Smooth;
            half _NormalScale;
            half _BlendDepth;
            float4 _Macro;
            half _Cavity;
            half _DebugView;
            float _GradScale;
            float _Tile4;
            float4 _Field;
            half4 _DryTint;
            float4 _Near;
            half4 _NearStrength;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            half4 color : TEXCOORD2;
            half fog : TEXCOORD3;
            half contact : TEXCOORD4;   // the share of the sky seen (ContactShade), 1 where nothing is baked
        };

        Varyings Vert(Attributes i)
        {
            Varyings o;
            o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS);
            o.color = i.color;
            o.fog = ComputeFogFactor(o.positionCS.z);
            o.contact = LOV_ContactAt(o.positionWS);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            // Value noise on a hashed lattice, smooth-stepped: cheap, no texture,
            // and it never repeats over the map.
            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }
            float ValueNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 w = i.positionWS.xz;
                float3 N = normalize(i.normalWS);
                float dist = length(i.positionWS - GetCameraPositionWS());
                // Where the textures are read: across the ground from above, but on a wall (a trench's cut, a terrace's
                // bank) from the side it faces, so a wall has earth on it and not the ground's texels drawn out into streaks
                // down it, which over a man's shoulder were the sharpest, noisiest thing in the picture next to soft logs
                // (2026-12-21, PLAN §12.157). Where the layers lie (w) is still read from above.
                bool wall = abs(N.y) < 0.5;
                bool alongX = abs(N.x) > abs(N.z);
                float2 r = wall ? (alongX ? i.positionWS.zy : i.positionWS.xy) : w;

                // --- where each layer is ---------------------------------------
                float macro = ValueNoise(w * _Macro.x) * 0.6 + ValueNoise(w * _Macro.x * 3.7 + 17.3) * 0.4;
                float fine = ValueNoise(w * 0.9 + 5.1);
                half track = i.color.r, earth = i.color.g, wet = i.color.b;
                // The track's edge wanders: noise moves where the verge starts.
                float t = track + (macro - 0.5) * 0.3 + (fine - 0.5) * 0.12;
                // Thresholds keep the grey-box's visible dirt (mask > ~0.36, about
                // +-3.7 m): the track's centre is behind the berm from this
                // camera, so what reads as "the track" is mostly its edge.
                float wTrack = smoothstep(0.28, 0.52, t);
                float wVerge = smoothstep(0.06, 0.3, t) * (1 - wTrack);
                // Worn patches out in the grass, where the noise is high.
                wVerge = max(wVerge, smoothstep(0.58, 0.8, macro) * _Macro.z * (1 - wTrack));
                float4 wt = float4(1, wVerge, wTrack, 0);
                wt.x = saturate(1 - wVerge - wTrack);
                wt = lerp(wt, float4(0, 0, 0, 1), earth);
                // The field is not a lawn: much of the grass floor is a rough meadow, sparse green through straw, in
                // patches tens of metres across that never repeat. (Its own noise, not the brightness's, so a dry patch
                // is not always a bright one.)
                float dryN = ValueNoise(w * _Field.x + 41.7) * 0.65 + ValueNoise(w * _Field.x * 2.9 + 7.9) * 0.35;
                float wt4 = wt.x * smoothstep(0.38, 0.68, dryN + (fine - 0.5) * 0.15) * _Field.y;
                wt.x -= wt4;

                // --- the layers ------------------------------------------------
                float4 invTile = 1 / _Tile;
                float2 dx = ddx(r) * _GradScale, dy = ddy(r) * _GradScale;
                // The second read: rotated about 37 degrees, at 0.8 of the
                // frequency, so its repeats land nowhere near the first's.
                const float2x2 rot = float2x2(0.7986, -0.6018, 0.6018, 0.7986);
                float2 wf = mul(rot, r) * 0.8 + 0.37;
                float2 dxf = mul(rot, dx) * 0.8, dyf = mul(rot, dy) * 0.8;
                half pick = smoothstep(0.3, 0.7, ValueNoise(w * 0.19 + 3.7));
                half far = lerp(pick, 0.5, saturate((dist - 25) / 45) * _Macro.w * 2);

                // One layer: the near read, the far read blended in with
                // distance, and the normal. Every map shares its sampler state.
                //
                // Only where the layer is. Most of the ground is one layer, the
                // grass floor, and all four were read everywhere: twelve reads a
                // pixel, each of them anisotropic at this camera's few degrees to
                // the ground, to throw nine of them away. It was most of the frame
                // (6.2 ms of 10.7 at 2592 x 1370, measured by switching the ground
                // off). A layer with no weight has none in the blend below either
                // (the same 0.001), so the picture is the same picture. The reads
                // take their gradients as arguments, so they may sit in a branch.
                #define LOV_LAYER(k, A, NM) \
                    UNITY_BRANCH if (wt[k] >= 0.001) \
                    { \
                        a[k] = lerp(SAMPLE_TEXTURE2D_GRAD(A, sampler_Albedo0, r * invTile[k], dx * invTile[k], dy * invTile[k]), \
                                    SAMPLE_TEXTURE2D_GRAD(A, sampler_Albedo0, wf * invTile[k], dxf * invTile[k], dyf * invTile[k]), far); \
                        nt[k] = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(NM, sampler_Normal0, r * invTile[k], dx * invTile[k], dy * invTile[k]), _NormalScale); \
                    } \
                    else { a[k] = 0; nt[k] = half3(0, 0, 1); }
                half4 a[4];
                half3 nt[4];
                LOV_LAYER(0, _Albedo0, _Normal0)
                LOV_LAYER(1, _Albedo1, _Normal1)
                LOV_LAYER(2, _Albedo2, _Normal2)
                LOV_LAYER(3, _Albedo3, _Normal3)
                #undef LOV_LAYER
                half4 a4 = 0; half3 nt4 = half3(0, 0, 1);
                UNITY_BRANCH if (wt4 >= 0.001)
                {
                    float it4 = 1 / _Tile4;
                    a4 = lerp(SAMPLE_TEXTURE2D_GRAD(_Albedo4, sampler_Albedo0, r * it4, dx * it4, dy * it4),
                              SAMPLE_TEXTURE2D_GRAD(_Albedo4, sampler_Albedo0, wf * it4, dxf * it4, dyf * it4), far);
                    a4.rgb *= _DryTint.rgb;
                    nt4 = UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(_Normal4, sampler_Normal0, r * it4, dx * it4, dy * it4), _NormalScale);
                }

                // Height blend: each layer's height plus its mask weight; whatever
                // stands within _BlendDepth of the highest shares the pixel.
                float4 hw = float4(a[0].a, a[1].a, a[2].a, a[3].a) * 0.5 + wt;
                hw *= step(0.001, wt);
                float hw4 = (a4.a * 0.5 + wt4) * step(0.001, wt4);
                float top = max(max(max(hw.x, hw.y), max(hw.z, hw.w)), hw4);
                float4 b = max(hw - (top - _BlendDepth), 0);
                float b4 = max(hw4 - (top - _BlendDepth), 0);
                float bsum = max(dot(b, 1) + b4, 1e-4);
                b /= bsum; b4 /= bsum;

                half3 albedo = a[0].rgb * b.x + a[1].rgb * b.y + a[2].rgb * b.z + a[3].rgb * b.w + a4.rgb * b4;
                half height = a[0].a * b.x + a[1].a * b.y + a[2].a * b.z + a[3].a * b.w + a4.a * b4;
                half3 n = normalize(nt[0] * b.x + nt[1] * b.y + nt[2] * b.z + nt[3] * b.w + nt4 * b4);

                // The ground close to: read only within _Near.y of the camera, so the battle view draws what it drew.
                half nearW = saturate((_Near.y - dist) / max(_Near.y - _Near.x, 0.01));
                UNITY_BRANCH if (nearW > 0.001)
                {
                    float invN = 1 / _Near.z;
                    float2 un = r * invN, dxn = ddx(r) * invN, dyn = ddy(r) * invN;
                    // The slope taken across a step of a texel, or of the footprint where a texel is under a pixel.
                    float e = max(1 / _Near.w, max(length(dxn), length(dyn)));
                    half4 d0 = SAMPLE_TEXTURE2D_GRAD(_NearDetail, sampler_Albedo0, un, dxn, dyn);
                    half4 d1 = SAMPLE_TEXTURE2D_GRAD(_NearDetail, sampler_Albedo0, un + float2(e, 0), dxn, dyn);
                    half4 d2 = SAMPLE_TEXTURE2D_GRAD(_NearDetail, sampler_Albedo0, un + float2(0, e), dxn, dyn);
                    // Which scan where: the litter under both grasses, then the verge, the track, the earth.
                    half4 wn = half4(b.x + b4, b.y, b.z, b.w);
                    half dv = dot(d0, wn), dvx = dot(d1, wn), dvy = dot(d2, wn);
                    albedo *= lerp(1, dv * 2, nearW * _NearStrength.x);
                    // Its height (_NearStrength.y metres from 0 to 1) over the step's metres: the slope, into the normal.
                    float2 slope = float2(dvx - dv, dvy - dv) * (_NearStrength.y / (e * _Near.z));
                    n = normalize(half3(n.xy - slope * nearW, n.z));
                    height = lerp(height, saturate(height + (dv - 0.5) * 0.6), nearW);
                }
                half smooth = dot(_Smooth, b) + 0.08 * b4;

                // Large-scale brightness, so a field is not one flat tone.
                albedo *= 1 + (macro - 0.5) * 2 * _Macro.y;
                // And grass grows in clumps a stride or two across, with darker gaps between: what a mown lawn lacks.
                // Faded out far off, where a clump is under a pixel and would only shimmer.
                float clump = ValueNoise(w * _Field.w + 2.3) * 0.6 + ValueNoise(w * _Field.w * 2.3 + 9.1) * 0.4;
                half clumps = _Field.z * (b.x + b4 + b.y * 0.5) * saturate(1 - (dist - 40) / 50);
                albedo *= lerp(1, lerp(0.74, 1.16, clump), clumps);
                // A steep face (a trench's cut, a crater's lip): the textures are laid flat across the ground and run in
                // streaks down a wall, so a wall is darker, as a cut in the earth is in its own shade.
                half steep = saturate((0.8 - N.y) * 3.0);
                albedo *= lerp(1, 0.58, steep);

                // Wet ruts: water settles in the low texels first; wet earth is
                // darker and glossier.
                half puddle = saturate(wet * 1.6 - height * 0.8);
                albedo *= lerp(1, 0.55, puddle);
                // Standing water where it is deepest: darker still and a mirror, the sky and the trees in it.
                half pool = saturate(puddle * 2.2 - 1.2);
                albedo *= lerp(1, 0.45, pool);
                smooth = lerp(smooth, lerp(0.62, 0.94, pool), puddle);

                // Burned (napalm on the forest, LOVLit's LOV_Burn): the forest floor black with ash, a little of the
                // earth's own light and dark through it.
                half charred, burning;
                LOV_Burn(i.positionWS, charred, burning);
                albedo = lerp(albedo, half3(0.03, 0.027, 0.024) + albedo * 0.15, charred * 0.92);
                smooth = lerp(smooth, 0.04, charred);

                // Normal map on the heightfield: uv is world xz, so the tangent
                // frame follows from the geometric normal alone.
                float3 T = normalize(float3(N.y, -N.x, 0));
                float3 B = normalize(float3(0, -N.z, N.y));
                // (On a wall, the frame of the side its textures are read from: along the wall and up it.)
                if (wall)
                {
                    float3 du = alongX ? float3(0, 0, 1) : float3(1, 0, 0), dv = float3(0, 1, 0);
                    T = normalize(du - N * dot(N, du));
                    B = normalize(dv - N * dot(N, dv));
                }
                float3 nWS = normalize(T * n.x + B * n.y + N * n.z);

                half occlusion = lerp(1 - _Cavity, 1, height);
                // And the shade where things meet the ground (ContactShade): the sky's light by the share of it seen, and
                // a little of the sun's, as URP's own screen-space occlusion takes at its defaults.
                half contact = lerp(1, i.contact, _LovContactOn.x);
                occlusion *= contact;
                half3 lit = albedo * lerp(1, contact, _LovContactOn.y);
                // Debug views, for tuning by capture (nopost=1): what the
                // surface is, without the light.
                if (_DebugView > 0.5)
                {
                    // 6: the contact shade alone.
                    if (_DebugView > 5.5) return half4(contact.xxx, 1);
                    if (_DebugView < 1.5) return half4(albedo, 1);
                    if (_DebugView < 2.5) return half4(nWS * 0.5 + 0.5, 1);
                    if (_DebugView < 3.5) return half4(b.y + b.w + b4, b.x + b.w, b.z + b4, 1);
                    if (_DebugView < 4.5) return LOV_Shade(i.positionWS, N, i.positionCS, i.fog, albedo, smooth, 1, 0);
                    // An 18% grey card lying on the ground: its colour is the light.
                    return LOV_Shade(i.positionWS, N, i.positionCS, 0, 0.18, 0, 1, 0);
                }
                return LOV_Shade(i.positionWS, nWS, i.positionCS, i.fog, lit, smooth, occlusion, 0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half Frag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 Frag(Varyings i) : SV_Target { return LOV_DepthNormalsOutput(i.normalWS); }
            ENDHLSL
        }
    }
}
