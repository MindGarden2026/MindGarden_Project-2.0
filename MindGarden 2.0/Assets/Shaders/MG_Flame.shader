// 모닥불 불꽃: 아래에서 위로 갈수록 크게 일렁여요. 스스로 빛나서 밤에도 그대로 밝아요.
//  - uv.x: 불꽃 번호 (1보다 크면 안쪽의 밝은 불꽃), uv.y: 높이 (0 = 바닥, 1 = 끝)
//  - 설정의 [움직임 줄이기]를 켜면 DayLight.cs가 _MG_Still을 1로 보내서 멈춰요.
Shader "MindGarden/Flame"
{
    Properties
    {
        _Low ("바깥 불꽃 아래", Color) = (1.0, 0.78, 0.30, 1)
        _High ("바깥 불꽃 위", Color) = (0.95, 0.42, 0.14, 1)
        _CoreLow ("안쪽 불꽃 아래", Color) = (1.0, 0.96, 0.74, 1)
        _CoreHigh ("안쪽 불꽃 위", Color) = (1.0, 0.78, 0.30, 1)
        _Sway ("흔들리는 폭 (미터)", Range(0, 0.15)) = 0.05
        _Speed ("빠르기", Range(0, 3)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/MG_Day.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Low;
                half4 _High;
                half4 _CoreLow;
                half4 _CoreHigh;
                float _Sway;
                float _Speed;
            CBUFFER_END

            float _MG_Still;

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS);
                float3 root = TransformObjectToWorld(float3(0, 0, 0));
                float live = 1.0 - _MG_Still, id = frac(v.uv.x) * 17.0 + root.x * 1.3 + root.z * 2.1;
                float t = fmod(_Time.y, 600.0) * _Speed, h = v.uv.y;
                float k = h * h * live;
                p.x += (sin(t * 5.1 + id - h * 3.4) * 0.65 + sin(t * 8.7 + id * 2.3 - h * 5.0) * 0.35) * _Sway * k;
                p.z += (sin(t * 4.3 + id * 1.7 - h * 3.0) * 0.65 + sin(t * 7.9 + id * 3.1 - h * 4.6) * 0.35) * _Sway * k;
                // 불꽃마다 다른 때에 키가 커졌다 작아져요
                float tall = sin(t * 3.7 + id * 2.9) * 0.6 + sin(t * 9.4 + id * 1.3) * 0.4;
                p.y = root.y + (p.y - root.y) * (1.0 + 0.16 * tall * h * live);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half core = i.uv.x >= 1.0 ? 1.0h : 0.0h;
                half k = smoothstep(0.12h, 0.80h, (half)i.uv.y);
                half3 c = lerp(lerp(_Low.rgb, _High.rgb, k), lerp(_CoreLow.rgb, _CoreHigh.rgb, k), core);
                return half4(MGFog(c, i.positionWS), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
