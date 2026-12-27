// =============================================================
// WeatherSettings.cs
// "우리 동네 날씨" 설정과, 마지막으로 받아 둔 날씨예요. 모두 이 기기에만 저장돼요.
//  - 처음에는 꺼져 있어요. 지역을 고르면 켜져요. 휴대폰의 위치는 묻지 않아요.
//  - 끄면 날씨를 묻지 않아요. 고른 지역은 남아 있어서 다시 켜기 쉬워요.
// =============================================================
using System;
using UnityEngine;

namespace MindGarden
{
    public static class WeatherSettings
    {
        private const string OnKey = "weather_on", RegionKey = "weather_region";
        private const string SkyKey = "weather_sky", PtyKey = "weather_pty", TempKey = "weather_temp", AtKey = "weather_at";
        private const double KeepMinutes = 180;     // 이보다 오래된 날씨는 보여 주지 않아요

        /// <summary>켜고 끄거나, 지역이 바뀌거나, 새 날씨를 받았을 때</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Changed = null; }

        public static WeatherRegions.Region Region { get { return WeatherRegions.Find(PlayerPrefs.GetString(RegionKey, "")); } }

        /// <summary>우리 동네 날씨를 보여 주는지 (지역을 골라야 켜져요)</summary>
        public static bool Enabled { get { return PlayerPrefs.GetInt(OnKey, 0) == 1 && Region != null; } }

        public static void Choose(WeatherRegions.Region region)
        {
            if (region == null) return;
            if (PlayerPrefs.GetString(RegionKey, "") != region.Key) PlayerPrefs.DeleteKey(AtKey);     // 다른 동네의 날씨는 버려요
            PlayerPrefs.SetString(RegionKey, region.Key);
            PlayerPrefs.SetInt(OnKey, 1);
            Tell();
        }

        public static void SetEnabled(bool on)
        {
            PlayerPrefs.SetInt(OnKey, on ? 1 : 0);
            Tell();
        }

        public static void SaveWeather(int sky, int pty, float temperature)
        {
            PlayerPrefs.SetInt(SkyKey, sky);
            PlayerPrefs.SetInt(PtyKey, pty);
            PlayerPrefs.SetFloat(TempKey, temperature);
            PlayerPrefs.SetString(AtKey, DateTime.UtcNow.Ticks.ToString());
            Tell();
        }

        private static void Tell()
        {
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }

        /// <summary>마지막으로 받은 지 몇 분 지났는지 (없으면 아주 큰 값)</summary>
        public static double AgeMinutes
        {
            get
            {
                long ticks;
                if (!long.TryParse(PlayerPrefs.GetString(AtKey, ""), out ticks)) return double.MaxValue;
                double age = (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalMinutes;
                return age < 0 ? double.MaxValue : age;      // 휴대폰 시계를 뒤로 돌렸으면 다시 받아요
            }
        }

        /// <summary>쓸 만한 날씨가 있으면 그 풍경을 돌려줘요</summary>
        public static bool TryGet(out EnvironmentId env)
        {
            env = EnvironmentId.ClearMorning;
            if (!Enabled || AgeMinutes > KeepMinutes) return false;
            env = WeatherMapper.ToEnvironment(PlayerPrefs.GetInt(SkyKey, 1), PlayerPrefs.GetInt(PtyKey, 0));
            return true;
        }

        /// <summary>"흐림, 3도" 같은 글. 받은 날씨가 없으면 빈 글</summary>
        public static string Words
        {
            get
            {
                if (!Enabled || AgeMinutes > KeepMinutes) return "";
                return WeatherMapper.NameOf(PlayerPrefs.GetInt(SkyKey, 1), PlayerPrefs.GetInt(PtyKey, 0)) + ", " + Mathf.RoundToInt(PlayerPrefs.GetFloat(TempKey, 0f)) + "도";
            }
        }
    }
}
