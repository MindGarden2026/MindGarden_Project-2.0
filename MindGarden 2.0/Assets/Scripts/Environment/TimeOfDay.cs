// =============================================================
// TimeOfDay.cs
// "현실 시간 배경" 스위치와, 지금이 낮인지 노을인지 밤인지를 계산해 줘요.
//  - 기기의 현재 시각과 날짜(계절)만 써요. 위치·인터넷은 필요 없어요.
//  - 해 뜨고 지는 시각은 우리나라(서울) 기준 계절 변화를 대략 따라가요.
//      여름: 일출 05시대 / 일몰 19시 50분쯤,  겨울: 일출 07시 40분쯤 / 일몰 17시 20분쯤
//  - 밤으로 가는 동안 30분~1시간에 걸쳐 천천히 어두워져서, 어느 순간 갑자기 바뀌지 않아요.
// =============================================================
using System;
using UnityEngine;

namespace MindGarden
{
    public static class TimeOfDay
    {
        private const string Key = "clock_bg";

        /// <summary>스위치가 바뀌면 알려 줘요</summary>
        public static event Action Changed;

        /// <summary>현실 시간 배경 켜기/끄기 (기본: 켜짐)</summary>
        public static bool Enabled
        {
            get { return PlayerPrefs.GetInt(Key, 1) == 1; }
            set
            {
                if (Enabled == value) return;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
                if (Changed != null) Changed();
            }
        }

        /// <summary>시험용: 0~24 사이로 정하면 그 시각인 것처럼 보여요. -1이면 진짜 시각을 써요.</summary>
        public static float DebugHour = -1f;

        public static float Hour
        {
            get
            {
                if (DebugHour >= 0f) return DebugHour;
                DateTime n = DateTime.Now;
                return n.Hour + n.Minute / 60f + n.Second / 3600f;
            }
        }

        /// <summary>오늘의 일출·일몰 시각(시). 날짜에 따라 계절 변화를 반영해요.</summary>
        public static void SunTimes(out float sunrise, out float sunset)
        {
            int doy = DateTime.Now.DayOfYear;
            float theta = 2f * Mathf.PI * (doy - 172) / 365f;     // 하지(6/21) 무렵이 0
            float c = Mathf.Cos(theta);
            sunrise = 6.45f - 1.27f * c;
            sunset = 18.60f + 1.30f * c;
        }

        /// <summary>시험용: 오늘 노을이 가장 짙은 시각 / 새벽 노을이 가장 짙은 시각</summary>
        public static float DuskPeakHour { get { float r, s; SunTimes(out r, out s); return s + 0.15f; } }
        public static float DawnPeakHour { get { float r, s; SunTimes(out r, out s); return r - 0.55f; } }

        /// <summary>
        /// 지금 시각의 모습.
        /// night: 0(낮)~1(한밤),  dusk: 해질녘 노을 정도,  dawn: 새벽 노을 정도 (모두 0~1)
        /// </summary>
        public static void Get(out float night, out float dusk, out float dawn)
        {
            float h = Hour, rise, set;
            SunTimes(out rise, out set);

            // 해가 진 뒤 한 시간 반에 걸쳐 밤이 되고, 그 사이(해질 무렵 약 두 시간)가 노을이에요
            float evening = Smooth(set - 0.1f, set + 1.5f, h);
            float morning = 1f - Smooth(rise - 1.4f, rise + 0.1f, h);
            night = h >= 12f ? evening : morning;

            dusk = h >= 12f ? Bump(h, set + 0.15f, 1.0f) : 0f;
            dawn = h < 12f ? Bump(h, rise - 0.55f, 1.0f) : 0f;
        }

        private static float Smooth(float a, float b, float x)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((x - a) / Mathf.Max(0.001f, b - a)));
        }

        private static float Bump(float x, float center, float width)
        {
            return Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(Mathf.Abs(x - center) / width));
        }
    }
}
