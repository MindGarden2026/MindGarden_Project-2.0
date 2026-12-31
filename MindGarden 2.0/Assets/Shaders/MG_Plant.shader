// 식물·밭·캐릭터용 셰이더 (URP)
//  - Astra 땅(MindGarden/Daylight/Meadow)과 같은 빛 계산이라 정원에 자연스럽게 섞여요.
//  - 더한 것: 잎 그림의 투명한 부분 잘라내기, 바람에 흔들리기, 실시간 그림자 주고받기.
//  - 바람은 WindController의 전역 값(_MG_Wind...)을 써요. 밭과 캐릭터는 Wind Amount를 0으로 둬요.
Shader "MindGarden/Plant"
{
    Properties
    {
        [MainTexture] _BaseMap ("그림", 2D) = "white" {}
        [MainColor] _BaseColor ("색", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _LightMap ("그늘 지도 (MG_GroundLight)", 2D) = "black" {}
        _Shade ("그늘 색", Color) = (0.57, 0.80, 0.79, 1)
        _Strength ("그늘 세기", Range(0, 1)) = 0.9
        _Surface ("그늘 지도 받기", Range(0, 1)) = 1
        _Contact ("물건 밑 어둠 받기", Range(0, 1)) = 0
        _Receive ("실시간 그림자 받기", Range(0, 1)) = 1
        _Soft ("잎의 부드러운 빛", Range(0, 1)) = 0
        _Cutoff ("투명 자르기", Range(0, 1)) = 0
        _WindAmount ("바람 영향", Range(0, 2)) = 0
        _Warm ("따뜻한 반사광 (집과 방)", Range(0, 1)) = 0
        [Enum(None, 0, Lamp, 1, Window, 2)] _GlowKind ("그림의 투명한 자리 (1 밤에 켜지는 등과 창문, 2 하늘이 보이는 방 창문)", Float) = 0
        _SnowTake ("눈이 쌓이는 정도 (캐릭터는 0)", Range(0, 1)) = 0
        _NightGlow ("밤에 빛나는 푸른 꽃잎 (특별한 식물)", Range(0, 3)) = 0
        _Fade ("비쳐 보이기 (1 = 그대로)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Shaders/MG_Day.hlsl"

        TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
        TEXTURE2D(_LightMap); SAMPLER(sampler_LightMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _Shade;
            half _Strength;
            half _Surface;
            half _Contact;
            half _Receive;
            half _Soft;
            half _Cutoff;
            float _WindAmount;
            half _Warm;
            half _Fade;
            half _GlowKind;
            half _SnowTake;
            half _NightGlow;
        CBUFFER_END

        float4 _MG_WindDir;
        float  _MG_WindStrength;
        float  _MG_WindGust;
        float  _MG_WindTime;

        // 키가 큰 곳일수록 많이, 잎 끝은 잘게 흔들려요
        float3 Sway(float3 posWS)
        {
            float3 root = TransformObjectToWorld(float3(0, 0, 0));
            float h = max(posWS.y - root.y, 0.0);
            float2 dir = _MG_WindDir.xz;
            float len = length(dir);
            dir = len > 0.0001 ? dir / len : float2(1, 0);

            float t = _MG_WindTime;
            float along = dot(root.xz, dir);
            float wave = sin(along * 0.45 - t * 1.7) * 0.5 + 0.5;
            float gust = sin(along * 0.09 - t * 0.35) * 0.5 + 0.5;
            float power = (_MG_WindStrength * (0.3 + 0.7 * wave) + _MG_WindGust * gust * gust) * _WindAmount;

            float bend = h * h / (h + 0.6);
            float flutter = sin(t * 4.3 + posWS.x * 9.0 + posWS.z * 7.0) * 0.012 * saturate(h * 4.0) * (_MG_WindStrength + 0.1) * _WindAmount;
            posWS.xz += dir * (power * bend * 0.16) + float2(-dir.y, dir.x) * flutter;
            posWS.y += flutter * 0.5;
            return posWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            // _MG_SOLID: 구멍이 없는 재질. 잘라내기를 아예 빼서 휴대폰이 가려진 자리를 건너뛰게 해요
            #pragma multi_compile_fragment _ _MG_SOLID
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = Sway(TransformObjectToWorld(v.positionOS));
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                #ifndef _MG_SOLID
                clip(tex.a - _Cutoff);
                // 집 뒤에 누가 있을 때: 촘촘한 점무늬로 솎아 내서 비쳐 보이게 해요
                uint2 px = uint2(i.positionCS.xy) & 3;
                const half bayer[16] = { 0.03h, 0.53h, 0.16h, 0.66h, 0.78h, 0.28h, 0.91h, 0.41h, 0.22h, 0.72h, 0.09h, 0.59h, 0.97h, 0.47h, 0.84h, 0.34h };
                clip(_Fade - bayer[px.y * 4 + px.x]);
                #endif
                half3 base = tex.rgb * _BaseColor.rgb;

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = lerp(1.0h, sun.shadowAttenuation, _Receive);

                half3 n = normalize(i.normalWS);
                n = normalize(lerp(n, half3(0, 1, 0), _Soft * 0.45h));
                half up = saturate(n.y);
                half nl = saturate(dot(n, sun.direction) * 0.65h + 0.35h);
                nl = lerp(nl, 0.35h + 0.65h * nl, _Soft * 0.6h);        // 얇은 잎은 뒤쪽도 빛이 조금 비쳐요

                half3 bounce = lerp(half3(0.30, 0.42, 0.44), half3(0.41, 0.48, 0.50), up);
                bounce = lerp(bounce, half3(0.70, 0.65, 0.57), _Warm);     // 해를 등진 벽도 포근하게
                half3 lit = bounce + sun.color * nl * lerp(0.71h, 0.42h, _Warm) * shadow;

                half3 mask = SAMPLE_TEXTURE2D(_LightMap, sampler_LightMap, i.positionWS.xz / 18.0 + 0.5).rgb;
                float2 drift = float2(0.057 * sin(_Time.y * 0.09), 0.018 * cos(_Time.y * 0.063));
                half haze = SAMPLE_TEXTURE2D(_LightMap, sampler_LightMap, i.positionWS.xz / 22.0 + 0.5 + drift).g;
                half3 sunPatch = lerp(half3(0.68, 0.83, 0.88), half3(1.38, 1.24, 0.96), mask.g * 0.76h + haze * 0.24h);
                half shade = saturate(mask.r * 1.14h * _Strength);
                half3 ground = lerp(sunPatch, _Shade.rgb * half3(0.54, 0.74, 1.06), shade) * (1.0h - 0.66h * mask.b * _Contact);

                half3 c = base * lit * lerp(half3(1, 1, 1), ground, _Surface);
                c += _Surface * shade * half3(0.012, 0.026, 0.078);
                half edge = 1.0h - saturate(dot(n, (half3)GetWorldSpaceNormalizeViewDir(i.positionWS)));
                c += half3(0.056, 0.058, 0.023) * edge * edge * nl * (1.0h - _Soft);

                // 시간대 빛과 등불
                MGSnow(c, base, n.y, i.positionWS, _SnowTake);
                c = MGFog(MGDay(c, base, MGLamps(i.positionWS, n)), i.positionWS);
                c += base * _NightGlow * _MG_Glow * saturate((base.b - base.g) * 4.0h);     // 푸른 꽃잎만. 잎과 줄기는 빛나지 않아요
                half mark = 1.0h - tex.a;
                half3 lampFace = half3(1.25, 0.80, 0.27) * (0.8h + 0.5h * dot(base, half3(0.3, 0.59, 0.11)));
                c = lerp(c, lampFace, mark * _MG_Glow * (_GlowKind > 0.5h && _GlowKind < 1.5h ? 1.0h : 0.0h));
                c = lerp(c, _MG_Window.rgb, mark * _MG_Window.a * (_GlowKind > 1.5h ? 1.0h : 0.0h));
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fragment _ _MG_SOLID
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = Sway(TransformObjectToWorld(v.positionOS));
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection));
                #if UNITY_REVERSED_Z
                    o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                #ifndef _MG_SOLID
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                #endif
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
