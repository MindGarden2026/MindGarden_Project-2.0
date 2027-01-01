// 온실 유리: 뒤가 비치고, 비스듬한 빛줄기가 얹혀요. 밤에는 안쪽 불빛이 은은하게 배어 나와요.
//  - 모델의 그림 자리 왼쪽 절반이 유리, 오른쪽 절반이 빛줄기예요.
Shader "MindGarden/Glass"
{
    Properties
    {
        _Tint ("유리 색", Color) = (0.72, 0.92, 0.95, 0.10)
        _Shine ("빛줄기", Color) = (1, 1, 1, 0.26)
        _Warm ("밤 불빛", Color) = (1, 0.72, 0.36, 0.10)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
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
            #include "Assets/Shaders/MG_Day.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _Shine;
                half4 _Warm;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half shine : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.shine = step(0.5, v.uv.x);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 day = lerp(_Tint, _Shine, i.shine);
                half3 c = MGDay(day.rgb, day.rgb, half3(0, 0, 0));
                half a = day.a * lerp(1.0h, 1.0h - 0.6h * _MG_Glow, i.shine);
                half4 warm = half4(_Warm.rgb, _Warm.a) * (1.0h - i.shine);
                c = lerp(c, warm.rgb, _MG_Glow * step(0.001h, warm.a));
                a = lerp(a, max(a * i.shine, warm.a), _MG_Glow);
                return half4(MGFog(c, i.positionWS), saturate(a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
