// 내리는 것들의 모양: 0 눈송이(부드러운 동그라미), 1 빗줄기, 2 꽃잎, 3 땅에 퍼지는 물결
//  - 밤에는 시간대 빛을 따라 같이 어두워져요.
Shader "MindGarden/Weather"
{
    Properties
    {
        [Enum(Snow, 0, Rain, 1, Petal, 2, Ring, 3)] _Shape ("모양", Float) = 0
        _Lit ("시간대 빛을 따라가는 정도", Range(0, 1)) = 0.6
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
                half _Shape;
                half _Lit;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv * 2.0 - 1.0;
                o.color = v.color;
                o.color.rgb *= lerp(half3(1, 1, 1), 1.0 - _MG_Dim.rgb, _Lit);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half2 p = i.uv;
                half d = length(p);
                half a;
                if (_Shape < 0.5) a = smoothstep(1.0, 0.35, d);
                else if (_Shape < 1.5) a = (1.0 - p.x * p.x) * (1.0 - p.y * p.y);
                else if (_Shape < 2.5)
                {
                    // 동그라미 두 개가 겹친 자리 = 꽃잎. 한쪽 끝은 살짝 갈라져요
                    half lens = max(length(p - half2(0, 0.62)), length(p + half2(0, 0.62)));
                    half cleft = length((p - half2(0.92, 0.0)) * half2(1.0, 1.7));
                    a = smoothstep(1.16, 1.08, lens) * smoothstep(0.14, 0.22, cleft);
                    i.color.rgb *= 0.90 + 0.12 * p.x;
                }
                else a = smoothstep(0.62, 0.82, d) * smoothstep(1.0, 0.86, d);
                return half4(i.color.rgb, i.color.a * saturate(a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
