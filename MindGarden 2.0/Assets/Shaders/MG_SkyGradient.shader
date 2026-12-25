// 하늘 배경: 화면 위쪽에서 아래쪽으로 두 색을 부드럽게 섞어요.
// 카메라가 아래를 내려다봐도 화면 위쪽이 늘 진한 하늘색이 되도록 화면 좌표로 칠해요.
Shader "MindGarden/SkyGradient"
{
    Properties
    {
        _TopColor ("화면 위쪽 하늘", Color) = (0.13, 0.725, 0.863, 1)
        _BottomColor ("화면 아래쪽 하늘", Color) = (0.616, 0.937, 0.89, 1)
        _Power ("섞이는 위치 (작을수록 위쪽 색이 넓게)", Range(0.3, 3)) = 1.2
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

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _BottomColor;
                half _Power;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 screenPos : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = saturate(i.screenPos.y / i.screenPos.w);
                t = pow(t, _Power);
                return lerp(_BottomColor, _TopColor, t);
            }
            ENDHLSL
        }
    }
}
