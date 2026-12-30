// How high the world stands, seen from straight above (ContactShade.cs, PLAN §12.210): drawn once into a small
// texture when a map is built, never in a frame. Each texel keeps the height of the highest surface over it, in
// sixteen bits across red and green (an ordinary colour texture, which every browser can draw into and read back;
// a float one it may not), and alpha says something was drawn there at all.
//
// It is in Resources so that a build keeps it: nothing else refers to it, and a shader nothing refers to is left out.
Shader "Hidden/LOV/HeightFromAbove"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "HeightFromAbove"
            ZWrite On
            ZTest LEqual
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // From above: world to the texture's clip space (ContactShade.TopDown, through GL.GetGPUProjectionMatrix,
            // so the depth runs the way this platform's does and the highest surface is the nearest).
            float4x4 _LovTopDownVP;
            // x: the lowest height kept, y: 1 / the heights' range, metres.
            float4 _LovTopDownHeight;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float y : TEXCOORD0; };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = mul(_LovTopDownVP, float4(w, 1));
                o.y = w.y;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float h = saturate((i.y - _LovTopDownHeight.x) * _LovTopDownHeight.y) * 255;
                float hi = floor(h);
                return float4(hi / 255, h - hi, 0, 1);
            }
            ENDHLSL
        }
    }
}
