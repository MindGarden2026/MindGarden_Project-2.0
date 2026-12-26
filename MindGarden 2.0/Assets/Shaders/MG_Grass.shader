// 마음 정원 2.0 - 풀·꽃 셰이더 (URP)
//  - GrassField가 GPU 인스턴싱으로 수천 개를 한 번에 그려요.
//  - 바람은 WindController가 보내는 전역 값(_MG_Wind...)으로 흔들려요.
//  - 내 캐릭터·몽이가 지나가면 풀이 옆으로 비켜요 (_MG_PushA / _MG_PushB).
//  - 색: 메시의 버텍스 컬러 빨강(R) 값  0 = 땅 색(뿌리) → 0.5 = 풀 색 → 1 = 끝 색
//  - 부드러운 느낌을 위해: 뿌리를 땅 색에 녹이고, 큰 햇빛 얼룩과 포기마다 약간의 밝기 차이를 줘요.
Shader "MindGarden/Grass"
{
    Properties
    {
        _GroundColor ("뿌리 색 (땅과 같게)", Color) = (0.44, 0.65, 0.25, 1)
        _BaseColor ("풀 색", Color) = (0.55, 0.77, 0.32, 1)
        _TipColor ("끝 색", Color) = (0.81, 0.90, 0.54, 1)
        _PatchColor ("햇빛 얼룩 색", Color) = (0.89, 0.93, 0.61, 1)
        _PatchAmount ("햇빛 얼룩 정도", Range(0, 1)) = 0.45
        _PatchScale ("햇빛 얼룩 크기 (클수록 작게)", Range(0.05, 1)) = 0.28
        _Variation ("포기마다 밝기 차이", Range(0, 0.3)) = 0.06
        _ShadowTint ("그림자 색 (청록빛)", Color) = (0.62, 0.78, 0.74, 1)
        _Softness ("부드러움 (빛 대비를 줄임)", Range(0, 1)) = 0.6
        _WindAmount ("바람 영향", Range(0, 2)) = 1
        _PushStrength ("밟으면 비키는 정도", Range(0, 1.5)) = 0.7
        _MeshHeight ("메시 높이 (GrassField가 자동으로 넣어요)", Float) = 1
        [NoScaleOffset] _GroundLight ("그늘 지도 (R 그늘 · G 햇빛 · B 접지, Astra MG_GroundLight)", 2D) = "black" {}
        _GroundLightSize ("그늘 지도 범위 (미터)", Float) = 18
        _GroundLightAmount ("그늘 지도 세기", Range(0, 1)) = 1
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
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/Shaders/MG_Day.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GroundColor;
                half4 _BaseColor;
                half4 _TipColor;
                half4 _PatchColor;
                half  _PatchAmount;
                float _PatchScale;
                half  _Variation;
                half4 _ShadowTint;
                half  _Softness;
                float _WindAmount;
                float _PushStrength;
                float _MeshHeight;
                float _GroundLightSize;
                half  _GroundLightAmount;
            CBUFFER_END
            TEXTURE2D(_GroundLight); SAMPLER(sampler_GroundLight);

            float4 _MG_WindDir;
            float  _MG_GrassFlatten;   // 정원 가꾸기 중 풀을 납작하게 (0~1, GardenPlotEditor가 보내요)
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
                half3  normalWS   : TEXCOORD1;
                half   colorT     : TEXCOORD2;
                half   sheen      : TEXCOORD3;
                half   fogFactor  : TEXCOORD4;
                half3  lamps      : TEXCOORD6;   // 밤의 등불
                half2  patchVar   : TEXCOORD5;   // x: 햇빛 얼룩, y: 포기 밝기 차이
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // 부드러운 큰 얼룩 (sin을 겹친 값싼 노이즈, 0~1)
            float SoftPatch(float2 p)
            {
                float a = sin(p.x * 1.0 + sin(p.y * 0.7) * 1.8);
                float b = sin(p.y * 1.1 + sin(p.x * 0.6) * 1.6);
                float c = sin((p.x + p.y) * 0.55 + 1.3);
                return saturate((a + b + c) / 6.0 + 0.5);
            }

            float2 PushOffset(float3 pivotWS, float4 pusher)
            {
                float2 d = pivotWS.xz - pusher.xz;
                float dist = length(d);
                float r = max(_MG_PushRadius, 0.001);
                float k = saturate(1.0 - dist / r) * pusher.w;
                return (d / max(dist, 0.001)) * k;
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);

                float3 pivotWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 posWS   = TransformObjectToWorld(v.positionOS.xyz);
                float  hWorld  = max(posWS.y - pivotWS.y, 0.0);

                float bendT = saturate(v.positionOS.y / max(_MeshHeight, 0.001));
                float bend  = bendT * bendT;

                float2 dir = _MG_WindDir.xz;
                float dl = length(dir);
                dir = dl > 0.0001 ? dir / dl : float2(1, 0);
                float2 perp = float2(-dir.y, dir.x);

                float along = dot(pivotWS.xz, dir);
                float t = _MG_WindTime;
                float wave    = sin(along * 0.45 - t * 1.7) * 0.5 + 0.5;
                float gust    = sin(along * 0.09 - t * 0.35) * 0.5 + 0.5;
                float flutter = sin(t * 5.0 + pivotWS.x * 3.1 + pivotWS.z * 2.3);

                float sway = (_MG_WindStrength * (0.3 + 0.7 * wave) + _MG_WindGust * gust * gust) * _WindAmount;
                float side = flutter * 0.10 * (_MG_WindStrength + 0.05) * _WindAmount;

                float2 push = (PushOffset(pivotWS, _MG_PushA) + PushOffset(pivotWS, _MG_PushB)) * _PushStrength;

                posWS.xz += (dir * sway + perp * side) * bend * hWorld * 1.2;
                posWS.xz += push * bend * hWorld * 1.5;
                posWS.y  -= (sway * 0.25 + length(push) * 0.6) * bend * hWorld;
                posWS.y   = lerp(posWS.y, pivotWS.y, _MG_GrassFlatten);

                // 빛을 거의 위에서 받는 것처럼 (한 올 한 올 명암이 튀지 않게)
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                o.normalWS   = normalize(lerp(nWS, float3(0, 1, 0), 0.85));
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.colorT     = v.color.r;
                o.sheen      = wave * _MG_WindStrength * bendT;
                o.lamps      = MGLamps(posWS, half3(0, 1, 0));
                o.fogFactor  = ComputeFogFactor(o.positionCS.z);
                o.patchVar   = half2(SoftPatch(pivotWS.xz * _PatchScale), Hash21(pivotWS.xz) * 2.0 - 1.0);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half t = saturate(i.colorT);
                half3 albedo = t < 0.5
                    ? lerp(_GroundColor.rgb, _BaseColor.rgb, t * 2.0)
                    : lerp(_BaseColor.rgb, _TipColor.rgb, (t - 0.5) * 2.0);

                // 큰 햇빛 얼룩 (뿌리에는 약하게)
                half patch = smoothstep(0.35, 0.85, i.patchVar.x) * _PatchAmount * saturate(t * 1.5);
                albedo = lerp(albedo, _PatchColor.rgb, patch);
                albedo *= 1.0 + i.patchVar.y * _Variation;
                albedo += i.sheen * 0.08 * _TipColor.rgb;

                half3 n = normalize(i.normalWS);
                half wrap = saturate(dot(n, mainLight.direction) * 0.5 + 0.5);
                wrap = lerp(wrap, 1.0, _Softness * 0.6);

                half shadow = lerp(mainLight.shadowAttenuation, 1.0, _Softness * 0.4);
                half3 direct  = mainLight.color * wrap * lerp(_ShadowTint.rgb, half3(1, 1, 1), shadow);
                half3 ambient = SampleSH(n);

                // Astra 그늘 지도: 나무 그늘(R)은 청록빛으로 어둡게, 햇빛 얼룩(G)은 밝게, 물건 밑(B)은 살짝 어둡게
                half3 gl = SAMPLE_TEXTURE2D(_GroundLight, sampler_GroundLight, i.positionWS.xz / max(_GroundLightSize, 0.01) + 0.5).rgb * _GroundLightAmount;
                direct *= lerp(half3(1, 1, 1), _ShadowTint.rgb * 0.7, saturate(gl.r * 1.1));
                albedo *= 1.0 + gl.g * 0.18;

                half3 col = albedo * (direct * 0.75 + ambient * 0.5);
                col *= 1.0 - 0.35 * gl.b * (1.0 - t);
                MGSnow(col, albedo, 1.0, i.positionWS, smoothstep(0.25, 0.85, t));
                col = MGFog(MGDay(col, albedo, i.lamps), i.positionWS);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
