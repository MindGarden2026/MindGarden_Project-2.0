// 빛 알갱이와 불빛 번짐: 가운데가 밝고 가장자리로 부드럽게 사라지는 동그라미를 더해서 그려요.
Shader "MindGarden/Glow"
{
    Properties
    {
        _Core ("가운데 밝은 점", Range(0, 1)) = 0.5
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
                half _Core;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv * 2.0 - 1.0;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half d = saturate(1.0 - length(i.uv));
                half soft = d * d;
                half core = smoothstep(0.72, 0.92, d) * _Core;
                return half4(i.color.rgb + core * 0.6, i.color.a * saturate(soft * 0.8 + core));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
