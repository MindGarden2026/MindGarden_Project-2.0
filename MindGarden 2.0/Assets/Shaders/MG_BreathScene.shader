// 숨 고르기 배경: 그림 한 장을 부분마다 다르게 움직여요 (휴대폰에서도 가벼워요)
//  움직임 지도(_Mask): 빨강 = 바람에 흔들리는 풀, 초록 = 흘러가는 물안개, 파랑 = 숨 쉬는 꼬마와 몽이
Shader "MindGarden/BreathScene"
{
    Properties
    {
        [PerRendererData] _MainTex ("배경 그림", 2D) = "white" {}
        _Mask ("움직임 지도", 2D) = "black" {}
        _Wind ("바람 (0~1)", Range(0, 1)) = 0
        _Flow ("바람 시간", Float) = 0
        _Breath ("숨 (0~1)", Range(0, 1)) = 0
        _MistColor ("물안개 색", Color) = (1, 1, 1, 0.4)
        _BodyBase ("앉은 자리 높이 (0~1)", Range(0, 1)) = 0.2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex, _Mask;
            float _Wind, _Flow, _Breath, _BodyBase;
            half4 _MistColor;

            struct appdata { float4 vertex : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                half3 m = tex2D(_Mask, uv).rgb;

                // 풀: 바람이 왼쪽에서 오른쪽으로 물결치며 지나가요
                float wave = noise(float2(uv.x * 5.0 - _Flow * 0.9, uv.y * 7.0));
                float small = noise(float2(uv.x * 26.0 - _Flow * 2.4, uv.y * 18.0)) - 0.5;
                float bend = m.r * (_Wind * (0.25 + wave) + small * (0.10 + 0.35 * _Wind));
                uv += float2(-0.016, 0.004) * bend;

                // 꼬마와 몽이: 숨이 차면 앉은 자리에서 위로 아주 조금 부풀어요
                uv.y -= max(0.0, uv.y - _BodyBase) * 0.035 * _Breath * m.b;

                half4 c = tex2D(_MainTex, uv);

                // 물안개
                float mist = noise(float2(i.uv.x * 3.0 - _Flow * 0.10, i.uv.y * 26.0)) * 0.65 + noise(float2(i.uv.x * 7.0 - _Flow * 0.17, i.uv.y * 50.0 + 7.0)) * 0.35;
                c.rgb = lerp(c.rgb, _MistColor.rgb, saturate(mist * 1.5 - 0.35) * m.g * _MistColor.a);

                c.a = 1;
                return c * i.color;
            }
            ENDCG
        }
    }
}
