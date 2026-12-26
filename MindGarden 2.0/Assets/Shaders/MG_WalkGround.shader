// 산책 초원의 땅: 자리마다 다른 풀색 위에 오솔길과 물가 흙을 덧그려요.
Shader "MindGarden/WalkGround"
{
    Properties
    {
        [NoScaleOffset] _Path ("길 그림 (MG_Walk_Path, A 길)", 2D) = "black" {}
        _PathAmount ("길 보이기", Range(0, 1)) = 1
        _Shore ("모래사장 (먼 언덕용: 메시의 uv.x 모래, uv.y 젖은 정도)", Range(0, 1)) = 0
        _Root ("땅의 풀색 (0 뿌리 ~ 1 끝)", Range(0, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/MG_Day.hlsl"
            #include "Assets/Shaders/MG_Walk.hlsl"

            TEXTURE2D(_Path); SAMPLER(sampler_Path);
            CBUFFER_START(UnityPerMaterial)
                half _PathAmount;
                half _Shore;
                half _Root;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; half2 shore : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.shore = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 at = i.positionWS.xz - _MG_WalkOrigin.xz;
                half3 base = MGWalkColor(at, _Root);
                half4 path = SAMPLE_TEXTURE2D(_Path, sampler_Path, at / 64.0 + 0.5);
                half k = path.a * _PathAmount;
                base = lerp(base, path.rgb, k);
                base = lerp(base, lerp(half3(0.863, 0.723, 0.434), half3(0.626, 0.464, 0.231), i.shore.y), i.shore.x * _Shore);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 n = normalize(i.normalWS);
                half3 soft = normalize(lerp(n, half3(0, 1, 0), 0.4));
                half3 c = base * MGWalkLight(soft, sun.direction, sun.color, sun.shadowAttenuation);
                MGSnow(c, base, n.y, i.positionWS, 1.0 - 0.35 * k);
                return half4(MGFog(MGDay(c, base, MGLamps(i.positionWS, n)), i.positionWS), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
