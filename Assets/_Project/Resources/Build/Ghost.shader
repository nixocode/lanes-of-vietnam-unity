// What would be built, before it is (View.BuildMode, PLAN 12.181): a see-through model of it in one colour, and the ground of
// the lanes marked where it can go and where it cannot. Drawn where it can be seen, and fainter through what is in front.
//
//   _Shape 0   the model: lit by its own shape, bright round its edges, with bands of light going up it
//   _Shape 1   a lane's ground: vertex colour r 1 where it can go (a clear fill and rails), 0 where it cannot (hatched);
//              uv.x metres along the lane, uv.y 0..1 across it
//   _Shape 2   the ground the thing itself would take: uv 0..1 both ways, a bright frame with its corners
Shader "LOV/Ghost"
{
    Properties
    {
        _Color ("Colour and strength", Color) = (0.5, 1, 0.45, 1)
        _Bad ("Colour where it cannot go", Color) = (1, 0.27, 0.16, 1)
        _Shape ("0 model, 1 lane, 2 footprint", Float) = 0
        _Focus ("World x the pointer is at", Float) = 0
        _Size ("Footprint, metres", Vector) = (6, 3, 0, 0)
        _Occluded ("Strength behind something", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+6" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            half4 _Bad;
            float4 _Size;
            float _Shape;
            float _Focus;
            half _Occluded;
        CBUFFER_END
        float _LovTime;

        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
        struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; half3 normal : TEXCOORD1; float2 uv : TEXCOORD2; half can : TEXCOORD3; };

        Varyings Vert(Attributes i)
        {
            Varyings o;
            o.world = TransformObjectToWorld(i.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.world);
            o.normal = TransformObjectToWorldNormal(i.normalOS);
            o.uv = i.uv;
            o.can = i.color.r;
            return o;
        }

        half4 Model(Varyings i)
        {
            half3 n = normalize(i.normal);
            half3 v = normalize(GetWorldSpaceViewDir(i.world));
            half rim = pow(1 - abs(dot(n, v)), 2);
            half form = 0.55 + 0.45 * saturate(n.y * 0.7 + n.z * -0.4 + 0.3);
            float s = frac(i.world.y * 1.6 - _LovTime * 0.7);
            half band = smoothstep(0.82, 0.96, s) * (1 - smoothstep(0.96, 1.0, s));
            half3 c = _Color.rgb * form + rim * 0.35 + band * 0.25;
            return half4(c, saturate(0.42 + rim * 0.4 + band * 0.25) * _Color.a);
        }

        half4 Lane(Varyings i)
        {
            float across = abs(i.uv.y * 2 - 1);
            half can = step(0.5, i.can);
            half edge = 1 - smoothstep(0.94, 1.0, across);
            half rail = 1 - smoothstep(0.0, 0.05 + fwidth(across) * 1.5, abs(across - 0.9));
            float h = frac((i.world.x + i.world.z) * 0.9);
            float w = fwidth((i.world.x + i.world.z) * 0.9);
            half hatch = smoothstep(0.5 - w, 0.5 + w, abs(h * 2 - 1)) ;
            float d = (i.world.x - _Focus) / 18;
            half near = 0.35 + 0.65 * exp(-d * d);
            half a = can > 0 ? 0.16 + rail * 0.6 : 0.04 + hatch * 0.15 + rail * 0.22;
            return half4(can > 0 ? _Color.rgb : _Bad.rgb, a * edge * near * _Color.a);
        }

        half4 Foot(Varyings i)
        {
            float2 m = min(i.uv, 1 - i.uv) * _Size.xy;                  // metres in from the edge
            float e = min(m.x, m.y);
            float w = fwidth(e);
            half frame = 1 - smoothstep(0.06, 0.06 + w * 1.5, e);
            half corner = (1 - smoothstep(0.14, 0.14 + w * 1.5, e)) * step(max(m.x, m.y), 0.8);
            half glow = 1 - smoothstep(0, 0.7, e);
            return half4(_Color.rgb, saturate(0.14 + frame * 0.6 + corner + glow * 0.2) * _Color.a);
        }

        half4 Shape(Varyings i) { return _Shape < 0.5 ? Model(i) : _Shape < 1.5 ? Lane(i) : Foot(i); }
        ENDHLSL

        Pass
        {
            Name "GhostVisible"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest LEqual Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { return Shape(i); }
            ENDHLSL
        }
        Pass
        {
            Name "GhostHidden"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Greater Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(Varyings i) : SV_Target { half4 c = Shape(i); c.a *= _Occluded; return c; }
            ENDHLSL
        }
    }
}
