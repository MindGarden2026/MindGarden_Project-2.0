// 등대 불빛: 밤에만 보이는 길고 옅은 빛줄기. uv.x: 등에서 멀어지는 정도, uv.y: 가로 (가운데가 밝아요)
Shader "MindGarden/WalkBeam"
{
    Properties
    {
        _Color ("빛 색", Color) = (1, 0.86, 0.55, 1)
        _Strength ("세기", Range(0, 1)) = 0.42
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Strength;
            CBUFFER_END
            half _MG_Glow;

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half side = 1.0 - abs(i.uv.y * 2.0 - 1.0), away = 1.0 - i.uv.x;
                return half4(_Color.rgb, side * side * away * away * _Strength * _MG_Glow);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
