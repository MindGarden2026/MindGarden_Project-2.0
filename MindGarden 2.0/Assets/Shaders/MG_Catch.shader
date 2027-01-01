// 낚시에서 쓰는 얇은 것들: 낚싯줄(0), 물 위의 동그란 물결(1), 물속의 물고기 그림자(2)
//  - 색과 진하기는 꼭짓점 색이나 _Tint로 정해요. 밤에는 부르는 쪽에서 어둡게 해요 (Fishing.cs).
Shader "MindGarden/Catch"
{
    Properties
    {
        _Kind ("모양 (0 줄, 1 물결, 2 그림자)", Float) = 0
        _Tint ("색", Color) = (1, 1, 1, 1)
        _Width ("물결 굵기", Range(0.01, 0.5)) = 0.1
        _Wag ("꼬리 흔들기", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-18" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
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
                half _Kind;
                half4 _Tint;
                half _Width;
                float _Wag;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 at : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.at = v.uv * 2.0 - 1.0;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a = 1.0;
                float2 p = i.at;
                if (_Kind > 1.5)
                {
                    // 앞(+y)이 머리. 꼬리 쪽으로 갈수록 좌우로 흔들려요
                    float back = saturate(0.35 - p.y);
                    p.x += sin(_Wag - back * 2.6) * back * back * 0.30;
                    float body = length(float2(p.x / 0.30, (p.y - 0.18) / 0.72));
                    float t = (p.y + 0.42) / -0.46, tail = abs(p.x) - 0.36 * saturate(t);
                    half fin = smoothstep(0.06, -0.06, tail) * smoothstep(0.0, 0.25, t) * smoothstep(1.15, 0.85, t);
                    a = max(smoothstep(1.1, 0.55, body), fin);
                }
                else if (_Kind > 0.5)
                {
                    float r = length(p), d = (r - (0.94 - _Width)) / _Width;
                    a = smoothstep(1.0, 0.25, abs(d));
                }
                return half4(_Tint.rgb, _Tint.a * a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
