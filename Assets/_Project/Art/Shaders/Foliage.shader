// Plants: baked billboards (tools/blender/plant_bake.py), lit here by the
// game's own sun and sky.
//
// Each quad stands upright facing the camera, which never rotates, and shows
// a plant rendered from that same direction. The atlas holds what the surface
// is — albedo and coverage, the normal in the bake camera's frame, the plant's
// own occlusion of the sky — and one thing about the light: how much of the
// sun each leaf gets (cos x visibility, baked under the game's own sun, which
// never moves). A card cannot know that a crown shades its own inside; without
// it every leaf was lit like the crown's surface and the treeline came out
// flat and bright.
//
// So the light is put together here rather than by URP's PBR function:
//   sun      baked sunlit x the shadow map (what other things cast on it)
//   sky      the same spherical harmonics as the rest of the scene, at the
//            baked normal, x baked occlusion x screen-space AO
//   through  a leaf turned from the sun still passes some of it
//
// Burned (MatchOptions.Strike: the Americans' napalm on the forest, their last resort): under up to four
// stretches of the map (_LOV_Burns, set by CombatView.Forests) a plant burns, glowing from inside as the fire
// goes through it, and is left charred: what was leaf is gone (its green clipped away, the bark and the
// branches left), what is left black, for the rest of the match.
//
// Pressed (W3 C): the grasses, the rice and the herbs under a man lying in them, and under the dead, lie flat
// (_LOV_Press, set by ArmyView.Press), rather than stand up through his body.
//
// Vertex data (Plants.cs): uv0 the atlas texel; uv1.x height above the root
// as a fraction of the plant (for sway), uv1.y +1 or -1 (mirrored: the image
// is flipped, so the normal's x is too); uv2.x where across its card, uv2.y
// its height in metres if a body presses it flat (0 if not); colour rgb a
// per-plant tint, a its sway phase; uv3.x how far along its card from the root, metres.
//
// Turned (the soldier's view, PLAN §12.106): a camera over a man's shoulder looks along the line, where every card is
// edge on. While it is on, _LovCardTurn (radians, CameraRig) turns every card round its root to face it, and the
// frame its normals were baked in with it. 0 in every other view, which is the world as it was built: the branch is
// not taken. (A mesh without uv3, a prop of a theatre's, has 0 there and stays as it stands.)
Shader "LOV/Foliage"
{
    Properties
    {
        _Albedo ("Albedo (RGB) + coverage (A)", 2D) = "white" {}
        _Normal ("Normal xy (RG, bake frame), occlusion (B), sunlit (A)", 2D) = "gray" {}
        _Cutoff ("Coverage cutoff", Range(0.05, 0.95)) = 0.5
        _Pitch ("Bake pitch (degrees below horizontal)", Float) = 6
        _Translucency ("Light through thin leaves", Range(0, 1)) = 0.35
        _Wind ("Sway at the top (m)", Float) = 0.06
        _MipBias ("Mip bias near, far (m: from, to)", Vector) = (0.5, 1.75, 40, 90)
        _Dither ("Dithered coverage (0 off, 1 full)", Range(0, 1)) = 0
        _FieldOcclusion ("Shade from neighbours, at the root (0..1)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "LOVLit.hlsl"

        TEXTURE2D(_Albedo); SAMPLER(sampler_Albedo);
        TEXTURE2D(_Normal); SAMPLER(sampler_Normal);
        CBUFFER_START(UnityPerMaterial)
            float4 _Albedo_ST;
            half _Cutoff;
            float _Pitch;
            half _Translucency;
            float _Wind;
            float4 _MipBias;
            half _Dither;
            half _FieldOcclusion;
        CBUFFER_END

        // QUALITY LOW and AUTO's lower steps (GameSettings.Detail, PLAN §12.82): a share of the plants far off left out, for a
        // graphics chip that cannot fill them all. By depth from the camera, which every card faces, so a plant's four
        // corners agree; the share grows from nothing at _LovThinAt.x metres to all of _LovThin over _LovThinAt.y more; and
        // which plants go is each plant's own number (its vertex colour's alpha, its sway's phase), so there is no line
        // where they stop. A prop placed by name has the number 0 and always stays.
        float _LovThin;
        float4 _LovThinAt;
        // The soldier's view: every card turned round its root by this many radians about the vertical (0: as built).
        float _LovCardTurn;
        // The soldier's view, 0..1 (SoldierLook): the far blur below given up toward this share of itself. At a man's shoulder
        // the treeline is 100 to 300 m off and fills the middle of the picture: blurred for a canopy seen from above, it
        // was a smear (the owner, 2026-12-08: "distance rendering is also an issue, substancial loss of quality").
        float _LovSharp;
        // (The soldier's view, SoldierLook: how near the lens a plant is let in, metres; 0 everywhere else.)
        float _LovLensNear;
        float4 _LovClear;
        float _LovClearTan;
        float _LovCoverage;
        // How much of a plant is kept, 1 to 0: 1 where it is not thinned, 0 where it is gone, and between the two over a band
        // of the plants' numbers, so a plant the lens comes nearer to or goes further from dissolves in or out by the same
        // per-pixel noise as the cutoff (ThinClip) rather than coming or going whole in a frame (PLAN, "Flicker", 2026-12-25).
        // The share left out is as it was: the band is centred on the old cut.
        half ThinKeep(float3 p, half number)
        {
            if (_LovThin <= 0 || number <= 0) return 1;
            // (Depth along the way the cards face: the lens's z, or the soldier's view's turned one.)
            float depth = _LovCardTurn != 0 ? dot(p.xz - _WorldSpaceCameraPos.xz, float2(sin(_LovCardTurn), cos(_LovCardTurn)))
                                            : p.z - _WorldSpaceCameraPos.z;
            float limit = 1 - _LovThin * saturate((depth - _LovThinAt.x) / max(1, _LovThinAt.y));
            return saturate((limit - number) / 0.08 + 0.5);
        }
        void ThinClip(half keep, float4 positionCS)
        {
            if (keep >= 1) return;
            float n = frac(52.9829189 * frac(dot(positionCS.xy, float2(0.06711056, 0.00583715))));
            clip(keep - n);
        }

        // What of a burned plant is left: its leaves (the green of it, dark or light) gone with the fire, its bark and its
        // branches (brown and grey: as red as they are green) not.
        half Leafy(half3 albedo) { return saturate((albedo.g - 0.92 * albedo.r) * 14) * saturate((albedo.g - albedo.b) * 10); }

        // The leaves burning away: a pixel's own threshold (fixed noise by where it is in the atlas), so a plant thins and
        // goes bare as it chars, rather than all at once; at charred 1 every leaf is gone.
        // (And toward its card's edges it goes first: what was cut straight by the card's edge did not burn with the rest,
        // and stood as a straight-sided block of black. Grass, with no edges given, burns away whole.)
        void BurnClip(float2 uv, half3 albedo, half charred, half across, half height)
        {
            if (charred <= 0) return;
            float n = frac(sin(dot(floor(uv * 1024), float2(12.9898, 78.233))) * 43758.5453);
            half edge = 1 - smoothstep(0.0, 0.22, min(across, 1 - across));
            // (By where it is too: the crown, above the trunk, goes, but for what is as red as it is green, its limbs. By
            // colour alone the dark olive canopies counted a third leaf and stood whole and black.)
            half crown = smoothstep(0.22, 0.5, height) * (1 - saturate((albedo.r - albedo.g) * 12 + 0.15));
            clip(0.05 + 0.95 * n - (max(Leafy(albedo) * 1.25, crown * 1.1) + edge) * charred);
        }

        // The cutoff, dithered by pixel (interleaved gradient noise, fixed in
        // time): partial coverage becomes a pattern TAA averages into a soft
        // edge, where a hard cutoff flips thin blades on and off with its jitter.
        half Cutoff(float4 positionCS)
        {
            float n = frac(52.9829189 * frac(dot(positionCS.xy, float2(0.06711056, 0.00583715))));
            return lerp(_Cutoff, 0.05 + 0.9 * n, _Dither);
        }

        // Every map is read a little blurrier than the screen asks. A crown
        // baked at leaf scale has light and dark within a pixel or two, and
        // TAA's jitter resamples that differently every frame: the canopy
        // shimmered at 2.1 mean |dL*|, most of the frame's flicker.
        // The bias grows with distance: a plant at 30 m has leaves many pixels
        // across and keeps them sharp; the treeline at 90 m, where a leaf is a
        // pixel, becomes the soft mass a canopy is at that distance.
        float MipBias(float3 positionWS)
        {
            float d = length(positionWS - GetCameraPositionWS());
            float bias = lerp(_MipBias.x, _MipBias.y, saturate((d - _MipBias.z) / (_MipBias.w - _MipBias.z)));
            return bias * (1 - 0.85 * _LovSharp);
        }
        // Over a man's shoulder a plant at the lens filled the picture (the terrace tops on The Razorback, 2026-12-16): within
        // _LovLensNear of it a plant is taken out, dithered over its last 0.3 m by the same per-pixel noise as the cutoff, so a
        // merged bed of plants opens round the lens where taking out a whole renderer would empty a slope.
        // And in the views from above, zoomed in, a clump between the lens and the ground looked at filled the picture (PLAN
        // §12.176): what is within _LovClearTan of the line looked along (a share of its distance), nearer than _LovClear.w, is
        // left out, so a round gap opens through it. (_LovClear.xyz: the way the lens looks. Its shadow stays, as the lens's does.)
        void ClearLine(float3 positionWS, float4 positionCS)
        {
            if (_LovClearTan <= 0) return;
            float3 v = positionWS - GetCameraPositionWS();
            float along = dot(v, _LovClear.xyz);
            if (along <= 0 || along >= _LovClear.w) return;
            float off = length(v - along * _LovClear.xyz) / (along * _LovClearTan);
            float n = frac(52.9829189 * frac(dot(positionCS.xy, float2(0.06711056, 0.00583715))));
            clip(max(saturate((off - 0.9) * 10), saturate(1 - 2.5 * (_LovClear.w - along))) - n);
        }
        void LensFade(float3 positionWS, float4 positionCS)
        {
            ClearLine(positionWS, positionCS);
            if (_LovLensNear <= 0) return;
            float d = length(positionWS - GetCameraPositionWS());
            float n = frac(52.9829189 * frac(dot(positionCS.xy, float2(0.06711056, 0.00583715))));
            // (Gone to within 0.3 m of the reach, dithered over that last 0.3 m only. Over half the reach the dither was a
            // screen door across a bamboo at the lens, the game being drawn with SMAA, not TAA, so nothing averages it; and with
            // the camera 2.6 m behind a man in a cave's mouth the half-thinned grass between still hid him. PLAN §12.156.)
            float inner = max(0.5 * _LovLensNear, _LovLensNear - 0.3);
            clip(saturate((d - inner) / max(0.01, _LovLensNear - inner)) - n);
        }
        half4 AlbedoAt(float2 uv, float bias) { return SAMPLE_TEXTURE2D_BIAS(_Albedo, sampler_Albedo, uv, bias); }
        half4 SurfaceAt(float2 uv, float bias) { return SAMPLE_TEXTURE2D_BIAS(_Normal, sampler_Normal, uv, bias); }

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            float2 plant : TEXCOORD1;
            float2 across : TEXCOORD2;
            float2 card : TEXCOORD3;
            half4 color : COLOR;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half4 tint : TEXCOORD2;          // rgb tint, a mirror sign
            half fog : TEXCOORD3;
            half height : TEXCOORD4;         // 0 at the root, 1 at the top
            half across : TEXCOORD5;         // 0 at one edge of the card, 1 at the other (0 on a mesh without it)
            float2 foot : TEXCOORD7;         // a low plant's metres above its root (1 for one that stands), and along its card
            half keep : TEXCOORD6;           // how much of it the far plants' thinning keeps (ThinKeep)
        };

        // A low plant's foot, ragged. Its card went into the ground along one straight line, the clump cut off flat like a
        // brush, and over a man's shoulder that line is a hand's breadth from the lens (PLAN §12.211). So the foot is cut
        // in points, blade by blade, three to fourteen centimetres up from the root, and the ground shows between them.
        void FootClip(float2 foot)
        {
            if (foot.x >= 0.15) return;
            float x = foot.y * 22;
            float cell = floor(x);
            half tall = frac(sin(cell * 12.9898) * 43758.5453);
            half point_ = abs(frac(x) - 0.5) * 2;
            clip(foot.x - 0.03 - 0.11 * tall * point_);
        }

        Varyings Vert(Attributes i)
        {
            Varyings o;
            float3 p = TransformObjectToWorld(i.positionOS.xyz);
            // Turned to face the soldier's view: round the root, by the camera's turn from the lens. The card's right
            // (+x as built) goes to (cos, 0, -sin), as a turn about Unity's up turns it.
            float2 right = float2(1, 0);
            if (_LovCardTurn != 0)
            {
                float s, c;
                sincos(_LovCardTurn, s, c);
                right = float2(c, -s);
                p.xz += i.card.x * (right - float2(1, 0));
            }
            // Sway: the top moves, the root does not; two slow waves out of phase.
            float h = saturate(i.plant.x);
            // Pressed flat: a low plant (uv2.y its height, 0 for one that stands) under a man lying in it or a dead man
            // brought down to its root, so that it does not stand up through him (ArmyView.Press).
            half pressed = 0;
            if (i.across.y > 0) { pressed = LOV_Press(p); p.y -= pressed * 0.85 * h * i.across.y; }
            float phase = i.color.a * 6.2832;
            float t = _LovTime;
            // And the wind comes in gusts that cross the valley: every plant's sway swells and dies as one
            // passes it. (_Wind is by species: a culm of bamboo eight metres tall moves a hand's breadth
            // at 6 cm and half a metre in a breeze; the owner, playtest 6: "some trees could have some sway".)
            float gust = 0.55 + 0.45 * sin(t * 0.37 + p.x * 0.045 + p.z * 0.03);
            float sway = (sin(t * 1.1 + phase + p.x * 0.21) * 0.7 + sin(t * 2.6 + phase * 1.7) * 0.3) * _Wind * gust * h * h * (1 - pressed);
            // (Over a man's shoulder the far plants are drawn sharp (_LovSharp), and there a leaf's edge against the sky moved
            // by a fraction of a pixel in the wind went on and off from frame to frame. Past 40 m the sway is calmed, to a
            // fifth of itself at 140 m: a tree there moves less than a pixel anyway, and its edge stays put. PLAN, "Flicker".)
            sway *= 1 - 0.8 * _LovSharp * saturate((distance(p, _WorldSpaceCameraPos) - 40) / 100);
            p.xz += sway * right;
            o.positionWS = p;
            o.positionCS = TransformWorldToHClip(p);
            o.uv = i.uv;
            o.tint = half4(i.color.rgb, i.plant.y);
            o.height = h;
            o.across = i.across.x;
            // (Its height as it is, below nothing under the root, where the sway's is held at nothing.)
            o.foot = float2(i.across.y > 0 ? i.plant.x * i.across.y : 1, i.card.x);
            o.fog = ComputeFogFactor(o.positionCS.z);
            // (Left out: its triangles drawn to a point, which draws nothing.)
            o.keep = ThinKeep(p, i.color.a);
            if (o.keep <= 0) o.positionCS = float4(0, 0, 0, 1);
            return o;
        }

        // The bake camera's frame in the world: right, up, and toward the camera.
        void BakeFrame(out float3 R, out float3 U, out float3 B)
        {
            float s, c;
            sincos(radians(_Pitch), s, c);
            R = float3(1, 0, 0);
            U = float3(0, c, s);
            B = float3(0, s, -c);
            // (Turned with the card for the soldier's view.)
            if (_LovCardTurn != 0)
            {
                float ts, tc;
                sincos(_LovCardTurn, ts, tc);
                R = float3(tc, 0, -ts);
                U = float3(s * ts, c, s * tc);
                B = float3(-c * ts, s, -c * tc);
            }
        }

        float3 SurfaceNormal(Varyings i, half4 nt)
        {
            float3 R, U, B;
            BakeFrame(R, U, B);
            float2 xy = nt.rg * 2 - 1;
            xy.x *= i.tint.a;
            float z = sqrt(saturate(1 - dot(xy, xy)));
            return normalize(R * xy.x + U * xy.y + B * z);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            // With MSAA on (_LovCoverage 1) a leaf's edge is its alpha turned into the samples it covers, sharpened to a
            // pixel's width, so the edge is smoothed where SMAA only finds it; without MSAA the alpha out is 1 and the cut
            // is the hard one (PLAN §12.159).
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog

            half4 Frag(Varyings i) : SV_Target
            {
                float bias = MipBias(i.positionWS);
                half4 a = AlbedoAt(i.uv, bias);
                half cover = 1;
                if (_LovCoverage > 0.5)
                {
                    cover = saturate((a.a - _Cutoff) / max(fwidth(a.a), 0.0001) + 0.5);
                    clip(cover - 0.01);
                }
                else clip(a.a - Cutoff(i.positionCS));
                ThinClip(i.keep, i.positionCS);
                FootClip(i.foot);
                LensFade(i.positionWS, i.positionCS);
                half charred, burning;
                LOV_Burn(i.positionWS, charred, burning);
                // (Burned: the leaves gone, a little at a time and then all of them.)
                BurnClip(i.uv, a.rgb, charred, i.across, i.height);
                half4 nt = SurfaceAt(i.uv, bias);
                float3 n = SurfaceNormal(i, nt);
                half3 albedo = a.rgb * i.tint.rgb;
                // Charred: black, but still its own light and dark (one even colour showed where its card's edges cut it).
                half lum = dot(a.rgb, half3(0.3, 0.55, 0.15));
                albedo = lerp(albedo, half3(0.03, 0.027, 0.024) + lum * half3(0.16, 0.14, 0.12), charred);

                // The three-argument form applies the sun's cookie: the clouds' shadows (CloudShadows).
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS), i.positionWS, half4(1, 1, 1, 1));
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                AmbientOcclusionFactor ssao = GetScreenSpaceAmbientOcclusion(screenUV);

                // In a dense stand a plant's lower parts are shaded by its
                // neighbours, which its own bake cannot know: darker toward the
                // root, by how dense the species grows.
                half field = lerp(1 - _FieldOcclusion, 1, smoothstep(0, 0.85, i.height));
                half3 direct = sun.color * (nt.a * sun.shadowAttenuation * field) * ssao.directAmbientOcclusion;
                half3 sky = SampleSH(n) * (nt.b * ssao.indirectAmbientOcclusion * field);
                // Through the leaf: from the side away from the sun, as much as
                // its neighbours let the sun reach it (the occlusion stands in).
                half through = saturate(-dot(n, sun.direction)) * _Translucency * nt.b * sun.shadowAttenuation;
                half3 c = albedo * (direct + sky + sun.color * through);
                // Burning: the fire in it, from below, each plant flickering in its own time (by where it stands, in cells
                // two metres across: by the pixel's own place it drew stripes).
                float cell = frac(sin(dot(floor(i.positionWS.xz * 0.5), float2(12.9898, 78.233))) * 43758.5453);
                half flick = 0.65 + 0.35 * sin(_LovTime * (6 + 4 * cell) + cell * 6.2832);
                c += half3(0.75, 0.26, 0.05) * burning * flick * (1.0 - 0.75 * i.height) * (0.15 + 1.8 * lum * lum);
                c = MixFog(c, i.fog);
                c = LOV_Haze(c, i.positionWS);
                return half4(c, cover);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            Varyings ShadowVert(Attributes i)
            {
                Varyings o = Vert(i);
                // The card faces the camera, not the sun; pushing it along the
                // light keeps its own face from shadowing itself.
                float3 facing = float3(0, 0, -1);
                if (_LovCardTurn != 0) facing = float3(-sin(_LovCardTurn), 0, -cos(_LovCardTurn));
                o.positionCS = LOV_ShadowPositionCS(o.positionWS, facing);
                if (o.keep <= 0) o.positionCS = float4(0, 0, 0, 1);
                return o;
            }
            half4 ShadowFrag(Varyings i) : SV_Target
            {
                half4 a = AlbedoAt(i.uv, MipBias(i.positionWS));
                clip(a.a - _Cutoff);
                ThinClip(i.keep, i.positionCS);
                FootClip(i.foot);
                half charred, burning;
                LOV_Burn(i.positionWS, charred, burning);
                BurnClip(i.uv, a.rgb, charred, i.across, i.height);
                return 0;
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
            #pragma fragment DepthFrag
            half DepthFrag(Varyings i) : SV_Target
            {
                half4 a = AlbedoAt(i.uv, MipBias(i.positionWS));
                clip(a.a - Cutoff(i.positionCS));
                ThinClip(i.keep, i.positionCS);
                FootClip(i.foot);
                LensFade(i.positionWS, i.positionCS);
                half charred, burning;
                LOV_Burn(i.positionWS, charred, burning);
                BurnClip(i.uv, a.rgb, charred, i.across, i.height);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment NormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            half4 NormalsFrag(Varyings i) : SV_Target
            {
                float bias = MipBias(i.positionWS);
                half4 a = AlbedoAt(i.uv, bias);
                clip(a.a - Cutoff(i.positionCS));
                ThinClip(i.keep, i.positionCS);
                FootClip(i.foot);
                LensFade(i.positionWS, i.positionCS);
                half charred, burning;
                LOV_Burn(i.positionWS, charred, burning);
                BurnClip(i.uv, a.rgb, charred, i.across, i.height);
                return LOV_DepthNormalsOutput(SurfaceNormal(i, SurfaceAt(i.uv, bias)));
            }
            ENDHLSL
        }
    }
}
