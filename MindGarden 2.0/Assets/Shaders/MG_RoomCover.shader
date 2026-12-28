// 방의 벽지, 벽 아래 나무판, 바닥을 덮는 얇은 면의 셰이더 (URP)
//  - 무늬(_BaseMap)와 그늘 그림(_ShadeMap, 두 번째 UV)을 곱하고, 방(MindGarden/Plant의 Warm = 1)과 같은 빛으로 칠해요.
Shader "MindGarden/RoomCover"
{
    Properties
    {
        [MainTexture] _BaseMap ("무늬", 2D) = "white" {}
        [MainColor] _BaseColor ("색", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _ShadeMap ("그늘 그림 (MG_Room_CoverShade)", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Assets/Shaders/MG_Day.hlsl"

        TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
        TEXTURE2D(_ShadeMap); SAMPLER(sampler_ShadeMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
        CBUFFER_END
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
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            struct Attributes { float3 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = float4(TRANSFORM_TEX(v.uv, _BaseMap), v.uv2);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).rgb * _BaseColor.rgb
                           * SAMPLE_TEXTURE2D(_ShadeMap, sampler_ShadeMap, i.uv.zw).rgb;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 n = normalize(i.normalWS);
                half nl = saturate(dot(n, sun.direction) * 0.65h + 0.35h);
                half3 c = base * (half3(0.70, 0.65, 0.57) + sun.color * nl * 0.42h * sun.shadowAttenuation);
                half edge = 1.0h - saturate(dot(n, (half3)GetWorldSpaceNormalizeViewDir(i.positionWS)));
                c += half3(0.056, 0.058, 0.023) * edge * edge * nl;
                return half4(MGFog(MGDay(c, base, MGLamps(i.positionWS, n)), i.positionWS), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
