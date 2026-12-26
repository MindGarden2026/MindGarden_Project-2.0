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
half4  _MG_Fog;                     // rgb: 안개 색, a: 짙기
half   _MG_Snow;                    // 눈이 쌓인 정도
float4 _MG_Haze;                    // rgb: 먼 곳이 물드는 하늘색, a: 1미터마다 짙어지는 정도 (산책 초원에서만, 정원은 0)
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

// 땅 위에 넓게 퍼진 부드러운 얼룩 (0~1)
half MGPatch(float2 q)
{
    return (sin(q.x + sin(q.y * 1.7) * 1.8) + sin(q.y * 2.0 + sin(q.x * 0.8) * 1.6) + sin((q.x + q.y * 1.6) * 0.6 + 1.3)) / 6.0 + 0.5;
}

// 쌓인 눈: 위를 보는 면부터 하얘져요. take: 이 물건이 눈을 받는 정도
void MGSnow(inout half3 c, inout half3 base, half up, float3 positionWS, half take)
{
    half s = _MG_Snow * take;
    if (s < 0.004) return;
    half patches = MGPatch(positionWS.xz * 1.9) * 0.6 + MGPatch(positionWS.zx * 5.3) * 0.25;
    half k = saturate((s * 1.55 - 1.0 + patches) * 2.4) * saturate(up * 1.7 - 0.45) * 0.93;
    half lum = saturate(dot(c, half3(0.3, 0.59, 0.11)));
    c = lerp(c, half3(0.78, 0.84, 0.92) * (0.50 + 0.85 * lum), k);
    base = lerp(base, half3(0.75, 0.78, 0.82), k);
}

// 안개: 얼룩덜룩하게 천천히 흘러가요
half3 MGMist(half3 c, float3 positionWS)
{
    if (_MG_Fog.a < 0.004) return c;
    float2 q = positionWS.xz * 0.42 + float2(_Time.y * 0.05, _Time.y * 0.021);
    half a = _MG_Fog.a * (0.60 + 0.65 * MGPatch(q)) * saturate(1.15 - positionWS.y * 0.12);
    return lerp(c, _MG_Fog.rgb, saturate(a));
}

// 먼 곳이 하늘색에 물드는 것과 안개
half3 MGFog(half3 c, float3 positionWS)
{
    if (_MG_Haze.a > 0.00001) c = lerp(c, _MG_Haze.rgb, 1.0 - exp(-distance(positionWS, _WorldSpaceCameraPos) * _MG_Haze.a));
    return MGMist(c, positionWS);
}
// c: 낮의 색, base: 물건 자체의 색, lamps: MGLamps의 결과
half3 MGDay(half3 c, half3 base, half3 lamps)
{
    half grey = dot(c, half3(0.3, 0.59, 0.11));
    c = lerp(c, grey.xxx, _MG_Dim.a) * (1.0 - _MG_Dim.rgb);
    return c + base * lamps;
}
#endif
