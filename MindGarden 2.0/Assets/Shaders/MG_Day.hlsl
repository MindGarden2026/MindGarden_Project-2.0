// 시간대 빛: 정원의 모든 셰이더가 마지막에 한 번 불러요.
//  - 값은 DayLight.cs가 전역으로 보내요. 아무 값도 없으면(편집 화면 등) 낮 그대로예요.
//  - 등불은 가장 가까운 6개까지 둘레를 따뜻하게 밝혀요.
#ifndef MG_DAY_INCLUDED
#define MG_DAY_INCLUDED

#define MG_MAX_LAMPS 6

half4  _MG_Dim;                     // rgb: 1에서 이만큼 뺀 값을 곱해요, a: 색을 차분하게 하는 정도
half4  _MG_LampColor;               // rgb: 등불 색 x 세기
float4 _MG_Lamps[MG_MAX_LAMPS];     // xyz: 자리, w: 닿는 거리
float  _MG_LampCount;
half   _MG_Glow;                    // 창문과 등이 빛나는 정도
half4  _MG_Window;                  // rgb: 방 창문 밖의 하늘색, a: 섞는 정도

half3 MGLamps(float3 positionWS, half3 n)
{
    half sum = 0;
    int count = min((int)(_MG_LampCount + 0.5), MG_MAX_LAMPS);
    for (int i = 0; i < count; i++)
    {
        float3 d = _MG_Lamps[i].xyz - positionWS;
        float q = dot(d, d);
        half k = saturate(1.0 - q / max(_MG_Lamps[i].w * _MG_Lamps[i].w, 0.01));
        sum += k * k * saturate(dot(n, d * rsqrt(q + 0.0001)) * 0.5 + 0.5);
    }
    return _MG_LampColor.rgb * sum;
}

// c: 낮의 색, base: 물건 자체의 색, lamps: MGLamps의 결과
half3 MGDay(half3 c, half3 base, half3 lamps)
{
    half grey = dot(c, half3(0.3, 0.59, 0.11));
    c = lerp(c, grey.xxx, _MG_Dim.a) * (1.0 - _MG_Dim.rgb);
    return c + base * lamps;
}
#endif
