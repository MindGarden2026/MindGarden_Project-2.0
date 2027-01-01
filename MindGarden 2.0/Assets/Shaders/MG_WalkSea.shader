// 산책 초원 너머의 바다: 물가는 얕고 맑게, 멀수록 짙게. 파도가 밀려왔다 나가고 하늘이 비쳐요.
//  - 메시의 uv.x는 물가에서 바다 쪽으로 떨어진 거리(미터, 뭍 쪽은 음수), uv.y는 물가를 따라 간 거리예요.
//  - 파도 셋이 14초 동안 물가로 밀려오고, 하나가 닿을 때마다 물이 모래 위로 올라와요.
Shader "MindGarden/WalkSea"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("뭉게구름 그림 (MG_Walk_Clouds)", 2D) = "black" {}
        _Shallow ("물가", Color) = (0.648, 0.921, 0.866, 1)
        _Middle ("얕은 바다", Color) = (0.239, 0.749, 0.796, 1)
        _Deep ("먼바다", Color) = (0.122, 0.525, 0.722, 1)
        _Ripple ("물결 세기", Range(0, 0.3)) = 0.05
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/MG_Day.hlsl"
            #include "Assets/Shaders/MG_WalkSky.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow;
                half4 _Middle;
                half4 _Deep;
                half _Ripple;
            CBUFFER_END
            float _MG_WindStrength;
            float4 _MG_SeaFlow;      // 배를 타고 가는 동안 물결이 뒤로 흘러간 거리

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 shore : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.shore = v.uv;
                return o;
            }

            // 물거품 한 줄: 앞은 또렷하고 뒤로 갈수록 풀어져요
            float Foam(float d, float front, float back)
            {
                return smoothstep(-front, -front * 0.5, d) * (1.0 - smoothstep(0.0, back, d));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y, q = i.shore.x, along = i.shore.y;
                float2 p = i.positionWS.xz + _MG_SeaFlow.xy;
                float3 toEye = _WorldSpaceCameraPos - i.positionWS;
                float dist = length(toEye);

                // 물가를 따라 구불거리는 정도
                float wave = sin(along * 0.55 + 1.0) * 0.35 + sin(along * 1.37 + p.y * 0.4) * 0.18 + sin(along * 3.3 + p.y * 1.1) * 0.07;
                float lace = 0.5 + 0.5 * sin(p.x * 6.1 + sin(p.y * 7.0 + t * 0.5) * 2.0) * sin(p.y * 8.3 + p.x * 1.9 - t * 0.4);
                float rim = q + wave;

                // 물이 모래 위로 올라왔다 내려가요
                // 4.67초마다 파도 하나가 닿아요 (파도 소리와 같은 박자)
                float reach = 0.10 + 0.85 * (0.5 + 0.5 * cos(t * 1.346397));
                float edge = rim + reach;
                half foam = Foam(edge - 0.12, 0.12, 0.55) * (0.60 + 0.40 * lace);

                half lift = 0;
                for (int k = 0; k < 3; k++)
                {
                    float f = frac(t / 14.0 + k / 3.0);
                    float at = lerp(8.5, -0.3, f);
                    half on = smoothstep(0.08, 0.40, f) * (1.0 - smoothstep(0.90, 1.0, f));
                    float d = rim - at;
                    half broken = saturate(0.55 + 0.6 * sin(along * 0.21 + k * 2.1 + floor(t / 14.0 + k / 3.0) * 1.7) + f * 0.35);     // 파도마다 이어지는 모양이 달라요
                    foam = max(foam, Foam(d, 0.13, 0.35 + 0.8 * f) * (0.45 + 0.55 * lace) * on * broken);
                    lift += smoothstep(-0.9, -0.1, d) * (1.0 - smoothstep(-0.1, 0.05, d)) * on;       // 부서지기 직전의 앞면
                }

                // 물결. 멀리서는 지글거리지 않게 잔잔해져요
                float calm = 1.0 / (1.0 + dist * 0.045);
                float2 w = float2(0.3, 0.95) * cos(dot(p, float2(0.5, 1.7)) + t * 0.9)
                         + float2(-0.6, 0.8) * cos(dot(p, float2(-1.6, 2.3)) + t * 1.2) * 0.8
                         + float2(0.8, 0.6) * cos(dot(p, float2(3.4, 2.9)) - t * 1.6) * 0.6
                         + float2(0.1, 1.0) * cos(dot(p, float2(1.1, 6.3)) + t * 2.1) * 0.5;
                w *= _Ripple * (0.6 + _MG_WindStrength * 0.6) * (0.10 + 1.7 * calm);
                half3 n = normalize(half3(w.x, 1.0, w.y));
                half3 view = toEye / max(dist, 0.01);
                half3 r = reflect(-view, n);
                r.y = abs(r.y) + 0.02;
                float2 uv = MGSkyUV(normalize(r));
                half3 sky = MGSky(uv, SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, float2(uv.x, saturate(uv.y)), 0), 0.0);

                float deep = max(q, 0.0);
                half3 base = lerp(_Shallow.rgb, _Middle.rgb, smoothstep(0.0, 5.5, deep));
                base = lerp(base, _Deep.rgb, smoothstep(5.0, 45.0, deep));
                base *= 1.0 - 0.16 * saturate(lift);
                half fresnel = 0.03 + 0.62 * pow(1.0 - saturate(dot(view, n)), 4.0);
                half3 lamps = MGLamps(i.positionWS, half3(0, 1, 0));
                half3 c = lerp(MGDay(base, base, lamps), sky, fresnel);

                // 달밤에는 달 아래로 빛길이 나요
                if (_MG_MoonLight > 0.01)
                {
                    float2 dir = -toEye.xz / max(length(toEye.xz), 0.01);
                    float side = abs(atan2(dir.x, dir.y) + 0.283);        // 달이 뜬 방향
                    float glint = sin(p.x * 2.3 + t * 1.3) * sin(p.y * 1.1 - t * 0.9 + sin(p.x * 0.7) * 2.0);
                    c += half3(0.62, 0.68, 0.74) * _MG_MoonLight * exp(-side * side * 160.0) * (0.16 + 0.55 * smoothstep(0.25, 0.9, glint)) * smoothstep(4.0, 30.0, dist);
                }

                // 노을에는 지는 해 아래로 금빛 길이 나요
                if (_MG_SunSet > 0.01)
                {
                    float2 to = -toEye.xz / max(length(toEye.xz), 0.01);
                    float off = atan2(to.x, to.y) - 1.0647;
                    float gold = sin(p.x * 2.1 + t * 1.1) * sin(p.y * 1.3 - t * 0.8 + sin(p.x * 0.8) * 2.0);
                    c += half3(1.0, 0.62, 0.28) * _MG_SunSet * exp(-off * off * 90.0) * (0.14 + 0.62 * smoothstep(0.15, 0.85, gold)) * smoothstep(3.0, 26.0, dist);
                }

                half3 white = MGDay(half3(0.95, 0.98, 0.98), half3(0.9, 0.9, 0.9), lamps);
                c = lerp(c, white, foam * saturate(1.3 - dist * 0.006));

                // 수평선은 하늘 아래쪽 색으로 천천히 섞여요 (땅보다 훨씬 멀리까지 보여요)
                c = lerp(c, _MG_Haze.rgb, (1.0 - exp(-dist * _MG_Haze.a * 0.30)) * 0.92);
                c = MGMist(c, i.positionWS);
                half a = lerp(0.32, 0.97, smoothstep(0.0, 6.0, deep));
                a = max(max(a, fresnel), foam) * smoothstep(0.0, 0.10, edge);
                return half4(c, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
