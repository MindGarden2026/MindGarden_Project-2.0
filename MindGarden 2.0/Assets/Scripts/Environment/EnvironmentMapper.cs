// =============================================================
// EnvironmentMapper.cs
// 감정 → 환경 으로 바꿔 주는 "한 방향" 변환표입니다.
//
// ※ 중요: 환경에서 감정을 거꾸로 알아내는 함수는 만들지 않습니다.
//   방문자에게 보이는 것은 환경뿐이므로, 환경만 보고 감정을 알 수 없어야 해요.
//   (나중에 여러 감정이 같은 환경을 쓰게 바꾸고 싶다면 이 표만 고치면 됩니다.)
// =============================================================
namespace MindGarden
{
    public static class EnvironmentMapper
    {
        public static EnvironmentId FromEmotion(EmotionType emotion)
        {
            switch (emotion)
            {
                case EmotionType.Calm:    return EnvironmentId.ClearMorning;
                case EmotionType.Joy:     return EnvironmentId.FlowerDay;
                case EmotionType.Tired:   return EnvironmentId.LightMist;
                case EmotionType.Sad:     return EnvironmentId.RainyEvening;
                case EmotionType.Anxious: return EnvironmentId.FireflyForest;
                case EmotionType.Angry:   return EnvironmentId.Shower;
                case EmotionType.Lonely:  return EnvironmentId.SunsetStars;
                case EmotionType.Numb:    return EnvironmentId.QuietMorning;
                case EmotionType.Other:   return EnvironmentId.ClearMorning;   // 기타는 평상시 배경
                default:                  return EnvironmentId.ClearMorning;
            }
        }
    }
}
