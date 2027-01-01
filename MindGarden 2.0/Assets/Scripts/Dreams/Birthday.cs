using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 내 생일: 월과 일만, 이 휴대폰에만 적어요 (PlayerPrefs). 정원 저장 파일에 넣지 않아서 서버로 가지 않아요.
    //  - 카드는 한 해에 한 번이에요. 날짜를 바꿔도 그해의 카드는 다시 오지 않아요.
    //  - 그날 못 들어와도 30일까지는 기다렸다가 축하해요. 2월 29일이 없는 해에는 2월 28일이에요.
    public static class Birthday
    {
        private const string DateKey = "birth_md", AskedKey = "birth_asked", CardKey = "birth_cards", PartyKey = "birth_party";
        private const int WaitDays = 30;

        /// <summary>적어 둔 날짜 (월 * 100 + 일). 없으면 0</summary>
        private static int Date { get { return PlayerPrefs.GetInt(DateKey, 0); } }
        public static bool Has { get { return Date > 0; } }
        public static int Month { get { return Date / 100; } }
        public static int Day { get { return Date % 100; } }

        /// <summary>몽이가 생일을 물어봤는지 (한 번만 물어봐요)</summary>
        public static bool Asked
        {
            get { return PlayerPrefs.GetInt(AskedKey, 0) == 1; }
            set { PlayerPrefs.SetInt(AskedKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static int DaysIn(int month) { return month == 2 ? 29 : DateTime.DaysInMonth(2024, month); }

        public static void Set(int month, int day)
        {
            PlayerPrefs.SetInt(DateKey, Mathf.Clamp(month, 1, 12) * 100 + Mathf.Clamp(day, 1, DaysIn(Mathf.Clamp(month, 1, 12))));
            PlayerPrefs.SetInt(AskedKey, 1);
            PlayerPrefs.Save();
        }

        public static void Erase()
        {
            PlayerPrefs.DeleteKey(DateKey);
            PlayerPrefs.Save();
        }

        // ---------- 축하할 때 ----------

        /// <summary>지금 축하할 생일의 해. 축하할 때가 아니면 0</summary>
        public static int YearNow(out bool late)
        {
            late = false;
            if (!Has) return 0;
            DateTime today = DateTime.Now.Date;
            for (int year = today.Year; year >= today.Year - 1; year--)
            {
                DateTime that = new DateTime(year, Month, Mathf.Min(Day, DateTime.DaysInMonth(year, Month)));
                int passed = (today - that).Days;
                if (passed < 0 || passed > WaitDays) continue;
                late = passed > 0;
                return year;
            }
            return 0;
        }

        /// <summary>받은 카드의 해. 요즘 것이 앞에 와요</summary>
        public static List<int> Cards
        {
            get
            {
                List<int> list = new List<int>();
                foreach (string s in PlayerPrefs.GetString(CardKey, "").Split(','))
                {
                    int year;
                    if (int.TryParse(s, out year) && !list.Contains(year)) list.Add(year);
                }
                list.Sort((a, b) => b.CompareTo(a));
                return list;
            }
        }

        /// <summary>아직 못 준 카드의 해. 없으면 0</summary>
        public static int CardDue(out bool late)
        {
            int year = YearNow(out late);
            return year > 0 && !Cards.Contains(year) ? year : 0;
        }

        public static void TakeCard(int year)
        {
            List<int> list = Cards;
            if (list.Contains(year)) return;
            list.Add(year);
            PlayerPrefs.SetString(CardKey, string.Join(",", list));
            PlayerPrefs.Save();
        }

        /// <summary>생일상이 기다리는 해. 카드를 받은 뒤부터 파티를 마칠 때까지예요. 없으면 0</summary>
        public static int PartyDue
        {
            get
            {
                bool late;
                int year = YearNow(out late);
                return year > 0 && Cards.Contains(year) && PlayerPrefs.GetInt(PartyKey, 0) < year ? year : 0;
            }
        }

        /// <summary>파티를 마쳤거나 카드만 받았을 때</summary>
        public static void EndParty(int year)
        {
            PlayerPrefs.SetInt(PartyKey, Mathf.Max(year, PlayerPrefs.GetInt(PartyKey, 0)));
            PlayerPrefs.Save();
        }

        public static string PhotoId(int year) { return "birthday_" + year; }

        /// <summary>시험용: 카드와 날짜, 사진을 모두 지워요</summary>
        public static void Clear()
        {
            foreach (int year in Cards) if (System.IO.File.Exists(MongiDreams.PhotoPath(PhotoId(year)))) System.IO.File.Delete(MongiDreams.PhotoPath(PhotoId(year)));
            foreach (string k in new[] { DateKey, AskedKey, CardKey, PartyKey }) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
        }
    }
}
