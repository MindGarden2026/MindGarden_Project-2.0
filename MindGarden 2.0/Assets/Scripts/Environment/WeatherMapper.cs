// =============================================================
// WeatherMapper.cs
// 기상청 날씨 숫자 → 정원 풍경으로 바꿔 주는 변환표예요. (마음 변환표 EnvironmentMapper와 따로 있어요)
//  - 하늘 상태(SKY): 1 맑음, 3 구름 많음, 4 흐림
//  - 강수 형태(PTY): 0 없음, 1 비, 2 비/눈, 3 눈, 4 소나기, 5 빗방울, 6 빗방울·눈날림, 7 눈날림
//  - 낮과 밤은 시간대(DayLight)가 따로 그려서 여기서는 나누지 않아요.
// =============================================================
namespace MindGarden
{
    public static class WeatherMapper
    {
        public static EnvironmentId ToEnvironment(int sky, int pty)
        {
            switch (pty)
            {
                case 1: case 2: case 5: case 6: return EnvironmentId.RainyEvening;
                case 4: return EnvironmentId.Shower;
                case 3: case 7: return EnvironmentId.Snow;
            }
            return sky == 4 ? EnvironmentId.Overcast : sky == 3 ? EnvironmentId.Cloudy : EnvironmentId.ClearMorning;
        }

        public static string NameOf(int sky, int pty)
        {
            switch (pty)
            {
                case 1: return "비";
                case 2: return "비나 눈";
                case 3: return "눈";
                case 4: return "소나기";
                case 5: return "빗방울";
                case 6: return "빗방울이나 눈날림";
                case 7: return "눈날림";
            }
            return sky == 4 ? "흐림" : sky == 3 ? "구름 많음" : "맑음";
        }
    }
}
