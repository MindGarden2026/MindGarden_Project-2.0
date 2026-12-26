// 산책 초원의 땅과 풀이 같이 쓰는 색과 빛. 땅과 풀이 같은 계산이라 이음매가 보이지 않아요.
#ifndef MG_WALK_INCLUDED
#define MG_WALK_INCLUDED

float4 _MG_WalkOrigin;      // xyz: 초원 가운데 (MeadowController가 보내요)

// 자리마다 다른 풀색. at: 초원 가운데에서 본 자리(미터), t: 0 뿌리 ~ 1 끝
half3 MGWalkColor(float2 at, half t)
{
    half p = saturate((sin(at.x * 0.28 + sin(at.y * 0.2) * 1.8) + sin(at.y * 0.31 + sin(at.x * 0.17) * 1.6) + sin((at.x + at.y) * 0.155 + 1.3)) / 6.0 + 0.5);
    half3 low = half3(0.1746, 0.4342, 0.0595), mid = half3(0.2874, 0.6038, 0.0802), tip = half3(0.6724, 0.8388, 0.2542);
    half3 c = t < 0.5 ? lerp(low, mid, t * 2.0) : lerp(mid, tip, t * 2.0 - 1.0);
    c = lerp(c, half3(0.8714, 0.8880, 0.3813), smoothstep(0.45, 0.9, p) * 0.42 * clamp(t * 1.4, 0.3, 1.0));   // 햇빛이 고인 곳
    return lerp(c, half3(0.1248, 0.4452, 0.1559), (1.0 - smoothstep(0.1, 0.5, p)) * 0.40);                      // 서늘한 곳
}

// 식물 셰이더(MindGarden/Plant)와 같은 빛
half3 MGWalkLight(half3 n, half3 toSun, half3 sunColor, half shadow)
{
    half nl = saturate(dot(n, toSun) * 0.65 + 0.35);
    return lerp(half3(0.30, 0.42, 0.44), half3(0.41, 0.48, 0.50), saturate(n.y)) + sunColor * nl * 0.71 * shadow;
}
#endif
