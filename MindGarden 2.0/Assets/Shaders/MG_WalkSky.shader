// 산책 초원의 하늘 (둘러볼 수 있게 한 바퀴 이어져요)
Shader "MindGarden/WalkSky"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("뭉게구름 그림 (MG_Walk_Clouds)", 2D) = "black" {}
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
            #include "Assets/Shaders/MG_WalkSky.hlsl"

            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);

            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(float3 p : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(p);
                o.dir = p;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = MGSkyUV(normalize(i.dir));
                half4 cloud = SAMPLE_TEXTURE2D_LOD(_Clouds, sampler_Clouds, float2(uv.x, saturate(uv.y)), 0);
                return half4(MGSky(uv, cloud, 1.0), 1);
            }
            ENDHLSL
        }
    }
}
