// 초원의 하늘: 한 바퀴 이어지는 뭉게구름. 하늘(WalkSky)과 연못에 비친 하늘(WalkWater)이 같이 써요.
//  - 새벽·노을·밤과 날씨의 색은 정원 하늘(DaySky)과 같은 값을 DayLight.cs가 보내요.
#ifndef MG_WALKSKY_INCLUDED
#define MG_WALKSKY_INCLUDED

half4 _MG_SkyTop, _MG_SkyMid, _MG_SkyLow;   // Top.a: 새 하늘색을 섞는 정도, Low.a: 흐린 정도
half4 _MG_CloudColor;
half  _MG_Stars, _MG_MoonLight;
half  _MG_SunSet;              // 먼 바다에서 보는 노을의 해 (0이면 없음)

float MGSkyHash(float2 c, float k)
{
    c = frac(c * float2(0.1031, 0.1030) + k * 0.137);
    c += dot(c, c.yx + 33.33);
    return frac((c.x + c.y) * c.x * 7.13);
}

// 바라보는 방향 → 구름 그림의 자리 (가로 한 바퀴, 세로 -4도 ~ 60도)
float2 MGSkyUV(float3 dir)
{
    float turn = atan2(dir.x, dir.z) / 6.28318, up = asin(clamp(dir.y, -1.0, 1.0)) * 57.2958;
    return float2(turn + _Time.y * 0.0003, (up + 4.0) / 64.0);
}

// cloud: 구름 그림 (rgb 밝기, a 구름)
half3 MGSky(float2 uv, half4 cloud, half detail)
{
    half up = saturate((uv.y * 64.0 - 4.0) / 60.0);
    half e = pow(1.0 - up, 2.2);
    half3 day = lerp(half3(0.0137, 0.3968, 0.7157), half3(0.6105, 0.8963, 0.8550), e);
    half s = cloud.r;
    half3 puff = s < 0.5 ? lerp(half3(0.2664, 0.4678, 0.6445), half3(0.7011, 0.8069, 0.8880), s * 2.0) : lerp(half3(0.7011, 0.8069, 0.8880), half3(1.0, 0.9647, 0.8714), s * 2.0 - 1.0);
    half a = cloud.a * step(uv.y, 0.999);

    half3 sky = up < 0.35 ? lerp(_MG_SkyLow.rgb, _MG_SkyMid.rgb, up / 0.35) : lerp(_MG_SkyMid.rgb, _MG_SkyTop.rgb, saturate((up - 0.35) / 0.55));
    if (detail > 0.5)
    {
        // 별: 칸마다 하나씩, 크기와 반짝임이 달라요
        float2 g = uv * float2(180.0, 32.0), cell = floor(g), f = g - cell;
        cell.x = fmod(cell.x + 1800.0, 180.0);
        float2 at = 0.15 + 0.7 * float2(MGSkyHash(cell, 1.0), MGSkyHash(cell, 2.0));
        float big = MGSkyHash(cell, 3.0);
        float star = saturate(1.0 - length(f - at) / (0.035 + 0.07 * big * big * big)) * step(0.45, MGSkyHash(cell, 4.0));
        sky += star * (0.65 + 0.35 * sin(_Time.y * (0.6 + big) + big * 40.0)) * _MG_Stars * saturate(up * 4.0) * half3(0.9, 0.95, 1.0);

        // 달: 큰 나무 왼쪽 위
        float m = length((float2(frac(uv.x - _Time.y * 0.0003 + 0.5) - 0.5, uv.y) - float2(-0.045, 0.60)) * float2(360.0, 64.0));
        sky += exp(-m * 0.16) * 0.10 * _MG_MoonLight * half3(0.7, 0.8, 1.0);
        sky = lerp(sky, half3(1.0, 0.95, 0.80), saturate((2.1 - m) / 0.12) * _MG_MoonLight);
    }
    // 흐린 날에는 구름 사이까지 뿌옇게
    sky = lerp(sky, _MG_CloudColor.rgb * (0.55 + 0.45 * s), a * 0.92);
    half3 whole = lerp(lerp(day, puff, a), sky, _MG_SkyTop.a);
    if (detail > 0.5 && _MG_SunSet > 0.01)
    {
        // 구름 사이로 비치는 지는 해: 오른쪽 앞, 수평선 조금 위
        float d = length((float2(frac(uv.x - _Time.y * 0.0003 - 0.1694 + 0.5) - 0.5, uv.y) - float2(0.0, 0.195)) * float2(360.0, 64.0));
        whole += exp(-d / 9.0) * 0.38 * _MG_SunSet * half3(1.0, 0.45, 0.14);
        whole = lerp(whole, half3(1.0, 0.86, 0.48), saturate((1.5 - d) / 0.18) * smoothstep(0.1, 0.5, _MG_SunSet));
    }
    return whole;
}
#endif
