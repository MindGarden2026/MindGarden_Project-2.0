// 배 둘레의 물거품과 지나온 물자국. 밤에는 물자국과 물결이 푸르게 빛나요.
//  - uv는 배에서 본 자리 (미터, x 오른쪽, y 앞쪽). 배 모양은 너비 1.2, 길이 2.8쯤이에요.
Shader "MindGarden/BoatWake"
{
    Properties
    {
        _Glow ("밤에 빛나는 색", Color) = (0.10, 0.80, 0.92, 1)
        [HideInInspector] _Scroll ("배가 온 거리", Float) = 0
        [HideInInspector] _Night ("밤", Float) = 0
        [HideInInspector] _Fade ("진하기", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-19" "IgnoreProjector"="True" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/Shaders/MG_Day.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Glow;
                float _Scroll;
                half _Night;
                half _Fade;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 at : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.at = v.uv;
                return o;
            }

            float Hash(float2 c)
            {
                c = frac(c * float2(0.1031, 0.1030));
                c += dot(c, c.yx + 33.33);
                return frac((c.x + c.y) * c.x * 7.13);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 q = i.at, f = float2(q.x, q.y + _Scroll);      // f: 바닷물에 붙은 자리. 배가 가면 뒤로 흘러요
                float t = _Time.y, back = max(-q.y - 0.7, 0.0);

                // 양옆으로 벌어지는 물자국
                float e = abs(q.x) - (0.46 + 0.20 * max(-q.y - 0.9, 0.0)), w = 0.05 + 0.03 * back;
                half foam = exp(-e * e / (w * w)) * exp(-back / 3.2) * step(q.y, -0.7) * saturate(0.55 + 0.45 * sin(f.y * 9.0 + q.x * 5.0));
                // 배 바로 뒤
                float c = q.x / (0.30 + 0.06 * max(-q.y, 0.0));
                foam = max(foam, exp(-c * c) * smoothstep(-1.25, -1.45, q.y) * exp(-max(-q.y - 1.35, 0.0) / 2.2) * saturate(0.35 + 0.35 * sin(f.y * 14.0 + sin(q.x * 17.0) * 2.0)));
                // 배 둘레
                float h = length(q / float2(0.60, 1.50)), ring = (h - 1.06) / 0.07;
                foam = max(foam, exp(-ring * ring) * 0.75 * saturate(0.5 + 0.5 * sin(atan2(q.y, q.x) * 23.0 + 1.0 + t * 1.3)));
                foam *= _Fade;

                half3 lamps = MGLamps(i.positionWS, half3(0, 1, 0));
                half3 day = MGDay(half3(0.95, 0.98, 0.98), half3(0.9, 0.9, 0.9), lamps);
                half a = foam * 0.85;
                half3 col = day * a;

                if (_Night > 0.02)
                {
                    float r = length(q);
                    half patchy = pow(saturate(0.5 + 0.5 * sin(f.x * 2.1 + sin(f.y * 1.7) * 1.6 + t * 0.2) * sin(f.y * 1.9 - f.x * 0.7)), 5.0) * exp(-r * r / 26.0) * 0.5;
                    // 작은 빛 알갱이
                    float2 g = f * 3.6, cell = floor(g), p = frac(g) - 0.5;
                    float k = Hash(cell + 200.0), size = 0.05 + 0.07 * Hash(cell + 31.0);
                    float2 off = float2(Hash(cell + 7.0), Hash(cell + 77.0)) - 0.5;
                    half dot_ = smoothstep(size, size * 0.4, length(p - off * 0.7)) * step(0.62, k) * (0.55 + 0.45 * sin(t * (0.8 + k) + k * 40.0)) * exp(-r * r / 20.0) * smoothstep(0.98, 1.15, h);
                    half n = _Night * _Night * _Fade;
                    half glow = (foam * 0.95 + patchy) * n;
                    col = lerp(col, _Glow.rgb * glow, saturate(n));
                    col += half3(0.55, 1.0, 0.95) * dot_ * n;
                    a = lerp(a, saturate(glow * 0.9), saturate(n));
                }
                // 네모난 가장자리가 보이지 않게
                half edge = saturate((8.0 - abs(q.x)) * 0.6) * saturate((q.y + 11.0) * 0.5) * saturate((7.0 - q.y) * 0.6);
                half air = exp(-distance(i.positionWS, _WorldSpaceCameraPos) * _MG_Haze.a * 0.3) * (1.0 - 0.8 * saturate(_MG_Fog.a));
                return half4(col, a) * edge * air;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
