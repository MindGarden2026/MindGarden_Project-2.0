// 밭을 놓을 수 있는 칸 표시: 모서리가 둥근 네모와 테두리
Shader "MindGarden/CellOverlay"
{
    Properties
    {
        _Corner ("모서리 둥글기", Range(0, 0.5)) = 0.18
        _Border ("테두리 두께", Range(0, 0.2)) = 0.045
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Corner;
                float _Border;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 q = abs(i.uv - 0.5) - (0.5 - _Corner);
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - _Corner;   // 0보다 작으면 안쪽
                float aa = max(fwidth(d), 0.0001);
                float inside = saturate(-d / aa);
                float edge = saturate((d + _Border) / aa);
                half a = i.color.a * lerp(0.55, 1.0, edge) * inside;
                return half4(i.color.rgb, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
