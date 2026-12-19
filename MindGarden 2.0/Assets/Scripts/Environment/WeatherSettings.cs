// =============================================================
// WeatherSettings.cs
// "날씨 배경" 스위치와, 마지막으로 받아 둔 날씨(기기 안에만 저장)예요.
//  - 스위치를 끄면 날씨를 묻지 않고, 위치도 쓰지 않아요.
//  - 저장하는 것은 하늘 상태·강수 형태 숫자와 받은 시각뿐이에요. (위치는 저장하지 않아요)
// =============================================================
using System;
using UnityEngine;

namespace MindGarden
{
    public static class WeatherSettings
    {
        private const string EnabledKey = "weather_bg";
        private const string AskedKey = "weather_asked";
        private const string SkyKey = "weather_sky";
        private const string PtyKey = "weather_pty";
        private const string AtKey = "weather_at";

        /// <summary>스위치가 바뀌면 알려 줘요</summary>
        public static event Action Changed;

        public static bool Enabled
        {
            get { return PlayerPrefs.GetInt(EnabledKey, 1) == 1; }
            set
            {
                if (Enabled == value) return;
                PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0);
                PlayerPrefs.Save();
                if (Changed != null) Changed();
            }
        }

        /// <summary>위치 안내창을 이미 보여 줬는지 (한 번만 물어요)</summary>
        public static bool Asked
        {
            get { return PlayerPrefs.GetInt(AskedKey, 0) == 1; }
            set { PlayerPrefs.SetInt(AskedKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void SaveWeather(int sky, int pty)
        {
            PlayerPrefs.SetInt(SkyKey, sky);
            PlayerPrefs.SetInt(PtyKey, pty);
            PlayerPrefs.SetString(AtKey, DateTime.UtcNow.Ticks.ToString());
            PlayerPrefs.Save();
        }

        /// <summary>마지막으로 받은 지 몇 분 지났는지 (없으면 아주 큰 값)</summary>
        public static double AgeMinutes
        {
            get
            {
                long ticks;
                if (!long.TryParse(PlayerPrefs.GetString(AtKey, ""), out ticks)) return double.MaxValue;
                return (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalMinutes;
            }
        }

        /// <summary>받아 둔 날씨가 아직 쓸 만하면(기본 6시간 안) 지금 시간대에 맞는 환경을 돌려줘요.</summary>
        public static bool TryGetCachedEnvironment(out EnvironmentId env, double maxAgeMinutes = 360)
        {
            env = EnvironmentId.ClearMorning;
            if (AgeMinutes > maxAgeMinutes) return false;
            int sky = PlayerPrefs.GetInt(SkyKey, 0), pty = PlayerPrefs.GetInt(PtyKey, 0);
            if (sky == 0 && pty == 0) return false;
            env = WeatherMapper.ToEnvironment(sky, pty, DateTime.Now.Hour);
            return true;
        }
    }
}
