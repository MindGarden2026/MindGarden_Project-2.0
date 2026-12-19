// =============================================================
// WeatherMapper.cs
// 기상청 날씨 숫자 → 정원 환경 으로 바꿔 주는 변환표예요. (감정 변환표 EnvironmentMapper와 따로 있어요)
//  - 하늘 상태(SKY): 1 맑음, 3 구름 많음, 4 흐림
//  - 강수 형태(PTY): 0 없음, 1 비, 2 비/눈, 3 눈, 4 소나기, 5 빗방울, 6 빗방울·눈날림, 7 눈날림
//  - 눈(3, 7)은 "눈 내리는 날" 환경이에요. (비/눈 섞임 2·6은 비로 보여요)
//  - 방문자에게 보이는 것은 환경뿐이라, 날씨 환경이어도 감정을 짐작할 수 없어요.
// =============================================================
namespace MindGarden
{
    public static class WeatherMapper
    {
        public static EnvironmentId ToEnvironment(int sky, int pty, int hour)
        {
            switch (pty)
            {
                case 1: case 2: case 5: case 6: return EnvironmentId.RainyEvening;
                case 4: return EnvironmentId.Shower;
                case 3: case 7: return EnvironmentId.Snow;   // 눈 / 눈날림
            }
            if (sky == 4) return EnvironmentId.QuietMorning;         // 흐림
            if (sky == 3) return EnvironmentId.LightMist;            // 구름 많음
            bool night = hour >= 19 || hour < 6;
            return night ? EnvironmentId.SunsetStars : EnvironmentId.ClearMorning;   // 맑음
        }
    }
}
