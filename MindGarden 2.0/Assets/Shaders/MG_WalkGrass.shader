// 산책 초원의 풀 포기 (MeadowGrass가 GPU 인스턴싱으로 그려요)
//  - 멀어질수록 포기 수가 줄고, 남은 포기가 넓어져서 빈틈이 보이지 않아요.
//  - 사라질 포기는 갑자기 없어지지 않고 땅으로 천천히 낮아져요.
//  - 메시의 버텍스 컬러 빨강(R): 0 뿌리 ~ 1 끝
Shader "MindGarden/WalkGrass"
{
    Properties
    {
        _WindAmount ("바람 영향", Range(0, 2)) = 1
        _PushStrength ("밟으면 비키는 정도", Range(0, 1.5)) = 0.9
        _Reach ("보이는 거리 배율 (MeadowGrass가 넣어요)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/MG_Day.hlsl"
            #include "Assets/Shaders/MG_Walk.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _WindAmount;
                float _PushStrength;
                float _Reach;
            CBUFFER_END

            float4 _MG_WindDir;
            float  _MG_WindStrength;
            float  _MG_WindGust;
            float  _MG_WindTime;
            float4 _MG_PushA;
            float4 _MG_PushB;
            float  _MG_PushRadius;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  albedo     : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half3  lamps      : TEXCOORD3;
                half   tip        : TEXCOORD4;
            };

            // 순번이 앞인 포기일수록 멀리까지 보여요 (MeadowGrass.ReachOf와 같은 식)
            float ReachOf(float rank)
            {
                return rank < 0.13 ? lerp(44.0, 25.0, rank / 0.13) : rank < 0.37 ? lerp(25.0, 13.0, (rank - 0.13) / 0.24) : lerp(13.0, 8.0, (rank - 0.37) / 0.63);
            }

            float2 PushOffset(float3 pivot, float4 pusher)
            {
                float2 d = pivot.xz - pusher.xz;
                float dist = length(d);
                return d / max(dist, 0.001) * saturate(1.0 - dist / max(_MG_PushRadius, 0.001)) * pusher.w;
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 pivot = TransformObjectToWorld(float3(0, 0, 0));
                // 순번은 앞뒤 굵기와 좌우 굵기의 비율에 담겨 있어요
                float rank = saturate((length(TransformObjectToWorld(float3(0, 0, 1)) - pivot) / length(TransformObjectToWorld(float3(1, 0, 0)) - pivot) - 0.8) / 0.4);
                float dist = length(pivot.xz - _WorldSpaceCameraPos.xz);
                float reach = ReachOf(rank) * _Reach;
                float grow = saturate((reach - dist) / (reach * 0.22)) * saturate((distance(pivot + float3(0, 0.2, 0), _WorldSpaceCameraPos) - 0.7) / 0.7);
                float wide = 1.0 + max(dist - 6.0, 0.0) * 0.055;

                float3 local = TransformObjectToWorld(v.positionOS.xyz) - pivot;
                local.xz *= lerp(1.0, wide, 0.6);
                local.y *= grow * lerp(1.0, wide, 0.12);

                float t = v.color.r, bend = t * t;
                float2 dir = _MG_WindDir.xz;
                float dl = length(dir);
                dir = dl > 0.0001 ? dir / dl : float2(1, 0);
                float along = dot(pivot.xz, dir);
                float wave = sin(along * 0.45 - _MG_WindTime * 1.7) * 0.5 + 0.5;
                float gust = sin(along * 0.09 - _MG_WindTime * 0.35) * 0.5 + 0.5;
                float flutter = sin(_MG_WindTime * 5.0 + pivot.x * 3.1 + pivot.z * 2.3 + v.positionOS.x * 20.0);
                float sway = (_MG_WindStrength * (0.3 + 0.7 * wave) + _MG_WindGust * gust * gust) * _WindAmount;
                float2 push = (PushOffset(pivot, _MG_PushA) + PushOffset(pivot, _MG_PushB)) * _PushStrength;
                float h = max(local.y, 0.0);
                local.xz += (dir * sway + float2(-dir.y, dir.x) * flutter * 0.10 * (_MG_WindStrength + 0.05) * _WindAmount) * bend * h * 1.2;
                local.xz += push * bend * h * 1.6;
                local.y -= (sway * 0.25 + length(push) * 0.65) * bend * h;

                o.positionWS = pivot + local;
                o.positionCS = TransformWorldToHClip(o.positionWS);
                float vary = frac(sin(dot(pivot.xz, float2(12.9898, 78.233))) * 43758.5453);
                o.albedo = MGWalkColor(pivot.xz - _MG_WalkOrigin.xz, saturate(lerp(0.16, 1.0, t) * lerp(0.86, 1.05, vary)));
                o.albedo += wave * _MG_WindStrength * bend * 0.10 * half3(0.6724, 0.8388, 0.2542);     // 바람이 지나가는 자리가 밝아져요
                float3 side = v.normalOS;
                o.normalWS = normalize(float3(side.x * 0.12 - 0.12, 1.0, side.z * 0.12 - 0.08));
                o.lamps = MGLamps(o.positionWS, half3(0, 1, 0));
                o.tip = t;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 c = i.albedo * MGWalkLight(normalize(i.normalWS), sun.direction, sun.color, sun.shadowAttenuation);
                half3 base = i.albedo;
                MGSnow(c, base, 1.0, i.positionWS, smoothstep(0.25, 0.85, i.tip));
                return half4(MGFog(MGDay(c, base, i.lamps), i.positionWS), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
