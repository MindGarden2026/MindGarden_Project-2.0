// 산책 초원의 연못: 하늘과 구름이 비치고 잔물결이 일어요.
Shader "MindGarden/WalkWater"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("뭉게구름 그림 (MG_Walk_Clouds)", 2D) = "black" {}
        _Deep ("깊은 곳", Color) = (0.184, 0.561, 0.659, 1)
        _Shallow ("얕은 곳", Color) = (0.388, 0.749, 0.722, 1)
        _Ripple ("물결 세기", Range(0, 0.3)) = 0.07
        _Clear ("맑은 정도 (연못을 돌보면 물속이 비쳐요)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/MG_Day.hlsl"
            #include "Assets/Shaders/MG_WalkSky.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep;
                half4 _Shallow;
                half _Ripple;
                half _Clear;
            CBUFFER_END
            float _MG_WindStrength;

            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float edge : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.edge = v.uv.x;        // 0 가운데 ~ 1 가장자리
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 p = i.positionWS.xz;
                // 방향이 다른 물결 네 개를 겹쳐요
                float2 w = float2(0.8, 0.6) * cos(dot(p, float2(3.1, 2.3)) + t * 1.1)
                         + float2(-0.5, 0.86) * cos(dot(p, float2(-2.6, 4.4)) + t * 1.4)
                         + float2(0.96, -0.28) * cos(dot(p, float2(7.4, -2.2)) - t * 1.9) * 0.6
                         + float2(0.2, 0.98) * cos(dot(p, float2(1.7, 8.6)) + t * 2.3) * 0.5;
                half3 n = normalize(half3(w.x * _Ripple * (0.35 + _MG_WindStrength), 1.0, w.y * _Ripple * (0.35 + _MG_WindStrength)));
                half3 view = normalize(_WorldSpaceCameraPos - i.positionWS);
                half3 r = reflect(-view, n);
                r.y = abs(r.y) + 0.02;
                float2 uv = MGSkyUV(normalize(r));
                half3 sky = MGSky(uv, SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, float2(uv.x, saturate(uv.y)), 0), 0.0);

                half3 body = lerp(_Deep.rgb, _Shallow.rgb, smoothstep(0.35, 0.95, i.edge));
                body = MGDay(body, body, MGLamps(i.positionWS, half3(0, 1, 0)));
                half fresnel = 0.06 + 0.94 * pow(1.0 - saturate(dot(view, n)), 3.0);
                half3 c = lerp(body, sky, saturate(fresnel * 0.9));
                c = MGFog(c, i.positionWS);
                half a = lerp(0.90, 0.55, smoothstep(0.80, 1.0, i.edge)) * (1.0 - _Clear);
                return half4(c, max(a, fresnel));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
