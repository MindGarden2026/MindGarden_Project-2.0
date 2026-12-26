// 시간대 하늘: 낮에는 그림 그대로, 새벽·노을·밤에는 구름 모양만 살려서 하늘색을 다시 칠해요.
//  - 색은 DayLight.cs가 보내요. 밤에는 별과 달이 떠요.
Shader "MindGarden/DaySky"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("낮 하늘 그림", 2D) = "white" {}
        _Drift ("구름이 흐르는 정도", Range(0, 1)) = 1
        _Moon ("달 자리 (화면 비율)", Vector) = (0.62, 0.9, 0, 0)
        _MoonSize ("달 크기", Range(0, 0.1)) = 0.042
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
                float _Drift;
                float4 _Moon;
                float _MoonSize;
            CBUFFER_END

            half4 _MG_SkyTop, _MG_SkyMid, _MG_SkyLow;   // Top.a: 새 하늘색을 섞는 정도 (0 = 낮 그림 그대로)
            half4 _MG_CloudColor;                       // Low.a: 흐린 정도
            half  _MG_Stars, _MG_MoonLight;

            struct Varyings { float4 positionCS : SV_POSITION; float4 screen : TEXCOORD0; };

            Varyings vert(float3 p : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p);
                o.screen = ComputeScreenPos(o.positionCS);
                return o;
            }

            float Hash(float2 c, float k)
            {
                c = frac(c * float2(0.1031, 0.1030) + k * 0.137);
                c += dot(c, c.yx + 33.33);
                return frac((c.x + c.y) * c.x * 7.13);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = i.screen.xy / i.screen.w;
                float tall = _ScreenParams.y / _ScreenParams.x;
                float aspect = (1.0 / tall) / (9.0 / 16.0);
                float2 uv = (screen - 0.5) * min(float2(aspect, 1.0 / aspect), 1.0) + 0.5;
                float t = _Time.y * 0.057;
                uv = uv * 0.947 + 0.0265 + float2(0.021 * sin(t + uv.y * 3.1), 0.009 * cos(t * 0.81 + uv.x)) * _Drift;
                half3 day = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, uv).rgb;
                if (_MG_SkyTop.a < 0.002) return half4(day, 1);

                half v = saturate(screen.y);
                half3 sky = v > 0.5 ? lerp(_MG_SkyMid.rgb, _MG_SkyTop.rgb, v * 2.0 - 1.0) : lerp(_MG_SkyLow.rgb, _MG_SkyMid.rgb, v * 2.0);

                // 별: 칸마다 하나씩, 크기와 반짝임이 달라요
                float2 p = screen * float2(1.0, tall);
                float2 g = p * 26.0, cell = floor(g), f = g - cell;
                float2 at = 0.15 + 0.7 * float2(Hash(cell, 1.0), Hash(cell, 2.0));
                float big = Hash(cell, 3.0);
                float star = saturate(1.0 - length(f - at) / (0.035 + 0.07 * big * big * big)) * step(0.45, Hash(cell, 4.0));
                star *= 0.65 + 0.35 * sin(_Time.y * (0.6 + big) + big * 40.0);
                sky += star * _MG_Stars * saturate(v * 1.4 + 0.1) * half3(0.9, 0.95, 1.0);

                // 달
                float m = length(p - _Moon.xy * float2(1.0, tall));
                sky += exp(-m * 9.0) * 0.10 * _MG_MoonLight * half3(0.7, 0.8, 1.0);
                sky = lerp(sky, half3(1.0, 0.95, 0.80), saturate((_MoonSize - m) / 0.003) * _MG_MoonLight);

                // 구름: 낮 그림에서 하얀 부분만 골라 물들여요
                half3 seen = saturate(1.055 * pow(max(day, 0.0001), 1.0 / 2.4) - 0.055);     // 눈에 보이는 밝기로
                half cloud = smoothstep(0.62, 0.95, seen.r);
                // 흐린 날에는 그림에 그려진 햇살 줄기를 감춰요
                cloud *= 1.0 - _MG_SkyLow.a * smoothstep(0.36, 0.12, length((uv - float2(0.0, 0.92)) * float2(1.0, 1.3)));
                half bright = smoothstep(0.72, 1.0, dot(seen, half3(0.3, 0.59, 0.11)));
                sky = lerp(sky, _MG_CloudColor.rgb * (0.45 + 0.55 * bright), cloud * 0.92);
                return half4(lerp(day, sky, _MG_SkyTop.a), 1);
            }
            ENDHLSL
        }
    }
}
