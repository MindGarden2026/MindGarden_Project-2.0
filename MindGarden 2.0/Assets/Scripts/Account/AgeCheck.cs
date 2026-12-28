using System;
using UnityEngine;

namespace MindGarden
{
    // 만 14세 확인. 친구 기능, 동네 날씨, 구글 계정 연결은 서버에 번호가 생겨서 만 14세부터 쓸 수 있어요 (묻는 화면은 AgeUI).
    //  - 만 14세 이상이면 "확인했다"는 표시만 남기고, 고른 해와 달은 어디에도 저장하지 않아요.
    //  - 14세 미만이면 하루 동안은 다시 묻지 않아요. 잘못 고른 사람은 다음 날 고칠 수 있어요.
    public static class AgeCheck
    {
        public const int Least = 14;
        private const string OkKey = "age_ok", WaitKey = "age_wait";

        public static bool Passed { get { return PlayerPrefs.GetInt(OkKey, 0) == 1; } }

        /// <summary>14세 미만으로 고른 지 하루가 지나지 않았는지</summary>
        public static bool Waiting
        {
            get
            {
                long at;
                if (!long.TryParse(PlayerPrefs.GetString(WaitKey, ""), out at)) return false;
                double hours = (DateTime.UtcNow - new DateTime(at, DateTimeKind.Utc)).TotalHours;
                return hours >= 0 && hours < 24;
            }
        }

        /// <summary>고른 해와 달로 확인하고 결과만 남겨요</summary>
        public static bool Answer(int year, int month)
        {
            bool ok = IsOld(year, month, DateTime.Now);
            if (ok)
            {
                PlayerPrefs.SetInt(OkKey, 1);
                PlayerPrefs.DeleteKey(WaitKey);
            }
            else PlayerPrefs.SetString(WaitKey, DateTime.UtcNow.Ticks.ToString());
            PlayerPrefs.Save();
            return ok;
        }

        // 날짜까지는 묻지 않아서, 생일이 있는 달에는 아직 지나지 않은 것으로 봐요
        public static bool IsOld(int year, int month, DateTime now) { return now.Year * 12 + now.Month - (year * 12 + month) > Least * 12; }
    }
}
