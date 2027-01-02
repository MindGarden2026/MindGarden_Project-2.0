using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    /// <summary>나중의 나에게 쓴 편지 한 통</summary>
    [Serializable]
    public class LetterSave
    {
        public string id;
        public string text = "";
        public int paper;               // 편지지 (LetterUI의 차례)
        public int when;                // 고른 때 (LetterWhen)
        public string wrote = "";       // 쓴 날 (yyyy-MM-dd)
        public string due = "";         // 도착하는 날
        public string place = "";       // 쓴 곳 ("연못 데크에서")
        public bool seen;               // 우편함에서 봤는지 (깃발을 내려요)
        public string read = "";        // 열어 본 날
    }

    /// <summary>쓰다 만 편지. 하나만 남겨 둬요</summary>
    [Serializable]
    public class LetterDraft
    {
        public string text = "";
        public int paper;
    }

    public enum LetterWhen { Week, Month, Season, Birthday, Year, Any }

    // 나중의 나에게 쓰는 편지
    //  - 일기와 같은 파일에 잠가서 이 휴대폰에만 저장해요 (DiaryStore). 백업과 [모두 지우기]도 일기와 함께예요.
    //  - 정한 날이 되면 우편함에 도착해요. 늦게 들어와도 그대로 기다려요.
    //  - 몇 통인지 세지 않고, 햇살도 주지 않아요.
    public static class Letters
    {
        public const int MaxLength = 600, Papers = 4;
        private const string DayForm = "yyyy-MM-dd";

        /// <summary>편지가 늘거나 바뀌었을 때</summary>
        public static event Action Changed;

        private static bool known, fresh;       // 우편함 깃발은 매 프레임 물어봐서, 바뀔 때만 다시 살펴요
        private static DateTime knownDay;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Changed = null;
            known = fresh = false;
        }

        private static List<LetterSave> All { get { return DiaryStore.All.letters; } }
        private static string Key(DateTime day) { return day.ToString(DayForm, System.Globalization.CultureInfo.InvariantCulture); }
        private static string Today { get { return Key(DateTime.Now); } }

        private static bool IsDay(string s, out DateTime day)
        {
            return DateTime.TryParseExact(s ?? "", DayForm, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out day);
        }

        public static DateTime DayOf(string s)
        {
            DateTime d;
            return IsDay(s, out d) ? d : DateTime.Now.Date;
        }

        // ---------- 찾기 ----------

        private static bool Here(LetterSave l) { return l.read.Length > 0 || string.CompareOrdinal(l.due, Today) <= 0; }

        /// <summary>도착했지만 아직 열지 않은 편지. 먼저 온 것부터</summary>
        public static List<LetterSave> Arrived()
        {
            List<LetterSave> list = All.FindAll(l => l.read.Length == 0 && Here(l));
            list.Sort((a, b) => string.CompareOrdinal(a.due, b.due));
            return list;
        }

        /// <summary>읽은 편지. 요즘 읽은 것부터</summary>
        public static List<LetterSave> Opened()
        {
            List<LetterSave> list = All.FindAll(l => l.read.Length > 0);
            list.Sort((a, b) => string.CompareOrdinal(b.read + b.wrote, a.read + a.wrote));
            return list;
        }

        /// <summary>몽이가 맡아 둔 편지. 먼저 쓴 것부터</summary>
        public static List<LetterSave> Held()
        {
            List<LetterSave> list = All.FindAll(l => !Here(l));
            list.Sort((a, b) => string.CompareOrdinal(a.wrote, b.wrote));
            return list;
        }

        public static bool AnyHeld { get { return All.Exists(l => !Here(l)); } }

        /// <summary>우편함에서 아직 못 본 편지가 도착해 있는지</summary>
        public static bool HasNew
        {
            get
            {
                DateTime now = DateTime.Now.Date;
                if (known && knownDay == now) return fresh;
                known = true;
                knownDay = now;
                return fresh = All.Exists(l => !l.seen && l.read.Length == 0 && Here(l));
            }
        }

        // ---------- 쓰기 ----------

        public static LetterDraft Draft { get { return DiaryStore.All.letterDraft; } }

        public static void KeepDraft(string text, int paper)
        {
            LetterDraft d = Draft;
            text = text ?? "";
            if (text.Trim().Length == 0) text = "";
            if (d.text == text && (d.paper == paper || text.Length == 0)) return;
            d.text = text;
            d.paper = paper;
            DiaryStore.SaveLetters();
        }

        /// <summary>몽이에게 맡겨요. 저장하지 못하면 null</summary>
        public static LetterSave Add(string text, int paper, LetterWhen when, string place)
        {
            DateTime today = DateTime.Now.Date;
            LetterSave l = new LetterSave
            {
                id = Guid.NewGuid().ToString("N"), text = text, paper = paper, when = (int)when,
                wrote = Key(today), due = Key(DueOf(when, today)), place = place,
            };
            string was = Draft.text;
            All.Add(l);
            Draft.text = "";
            if (!DiaryStore.SaveLetters())
            {
                All.Remove(l);
                Draft.text = was;
                return null;
            }
            Tell();
            return l;
        }

        /// <summary>맡긴 편지를 돌려받아서 다시 쓰는 중인 편지로 만들어요</summary>
        public static bool TakeBack(LetterSave l)
        {
            int at = All.IndexOf(l);
            if (at < 0) return false;
            string was = Draft.text;
            int wasPaper = Draft.paper;
            All.RemoveAt(at);
            Draft.text = l.text;
            Draft.paper = l.paper;
            if (!DiaryStore.SaveLetters())
            {
                All.Insert(at, l);
                Draft.text = was;
                Draft.paper = wasPaper;
                return false;
            }
            Tell();
            return true;
        }

        public static void MarkRead(LetterSave l)
        {
            if (l.read.Length > 0) return;
            l.read = Today;
            l.seen = true;
            DiaryStore.SaveLetters();
            Tell();
        }

        public static void MarkSeen()
        {
            if (!HasNew) return;
            foreach (LetterSave l in All) if (Here(l)) l.seen = true;
            DiaryStore.SaveLetters();
            Tell();
        }

        public static void Remove(LetterSave l)
        {
            if (!All.Remove(l)) return;
            DiaryStore.SaveLetters();
            Tell();
        }

        /// <summary>파일을 다시 읽었거나 모두 지웠을 때</summary>
        public static void Tell()
        {
            known = false;
            if (Changed != null) Changed();
        }

        // ---------- 백업 ----------

        internal static int Merge(List<LetterSave> mine, List<LetterSave> other)
        {
            int added = 0;
            foreach (LetterSave l in other)
                if (!mine.Exists(m => m.id == l.id)) { mine.Add(l); added++; }
            return added;
        }

        // 파일이나 백업에서 온 값을 다듬어요
        internal static void Fix(DiaryLog d)
        {
            if (d.letters == null) d.letters = new List<LetterSave>();
            if (d.letterDraft == null) d.letterDraft = new LetterDraft();
            DateTime day;
            d.letters.RemoveAll(l => l == null || string.IsNullOrEmpty(l.id) || string.IsNullOrEmpty(l.text) || !IsDay(l.wrote, out day) || !IsDay(l.due, out day));
            foreach (LetterSave l in d.letters)
            {
                l.text = Short(l.text, MaxLength);
                l.place = Short(l.place, 30);
                l.paper = Mathf.Clamp(l.paper, 0, Papers - 1);
                l.when = Mathf.Clamp(l.when, 0, (int)LetterWhen.Any);
                if (!IsDay(l.read, out day)) l.read = "";
            }
            d.letterDraft.text = Short(d.letterDraft.text, MaxLength);
            d.letterDraft.paper = Mathf.Clamp(d.letterDraft.paper, 0, Papers - 1);
        }

        private static string Short(string s, int most) { return string.IsNullOrEmpty(s) ? "" : s.Length > most ? s.Substring(0, most) : s; }

        // ---------- 받는 날 ----------

        /// <summary>다음 계절이 시작하는 날. 일주일도 안 남았으면 그다음 계절이에요</summary>
        public static DateTime NextSeason(DateTime today)
        {
            DateTime first = new DateTime(today.Year, today.Month, 1);
            do first = first.AddMonths(1); while (first.Month % 3 != 0 || (first - today).Days < 7);
            return first;
        }

        private static DateTime NextBirthday(DateTime today)
        {
            for (int year = today.Year; ; year++)
            {
                DateTime d = new DateTime(year, Birthday.Month, Mathf.Min(Birthday.Day, DateTime.DaysInMonth(year, Birthday.Month)));
                if (d > today) return d;
            }
        }

        private static DateTime DueOf(LetterWhen when, DateTime today)
        {
            switch (when)
            {
                case LetterWhen.Week: return today.AddDays(7);
                case LetterWhen.Month: return today.AddMonths(1);
                case LetterWhen.Season: return NextSeason(today).AddDays(UnityEngine.Random.Range(0, 21));
                case LetterWhen.Birthday: return Birthday.Has ? NextBirthday(today) : today.AddMonths(1);
                case LetterWhen.Year: return today.AddYears(1);
                default: return today.AddDays(UnityEngine.Random.Range(10, 61));
            }
        }

        public static string SeasonOf(int month) { return month >= 3 && month <= 5 ? "봄" : month >= 6 && month <= 8 ? "여름" : month >= 9 && month <= 11 ? "가을" : "겨울"; }

        /// <summary>고르는 칸의 이름</summary>
        public static string NameOf(LetterWhen when)
        {
            switch (when)
            {
                case LetterWhen.Week: return "일주일 뒤";
                case LetterWhen.Month: return "한 달 뒤";
                case LetterWhen.Season: return KoreanJosa.Fill("{name:이가} 오면", SeasonOf(NextSeason(DateTime.Now.Date).Month));
                case LetterWhen.Birthday: return "내 생일에";
                case LetterWhen.Year: return "일 년 뒤";
                default: return "아무 날에나";
            }
        }

        /// <summary>고르는 칸의 작은 글</summary>
        public static string NoteOf(LetterWhen when)
        {
            DateTime today = DateTime.Now.Date;
            switch (when)
            {
                case LetterWhen.Season: return NextSeason(today).Month + "월의 어느 날";
                case LetterWhen.Any: return "몽이가 골라서 가져와요";
                default: return DayText(DueOf(when, today));
            }
        }

        /// <summary>"1월 8일". 올해가 아니면 해도 적어요</summary>
        public static string DayText(DateTime d) { return (d.Year != DateTime.Now.Year ? d.Year + "년 " : "") + d.Month + "월 " + d.Day + "일"; }

        /// <summary>맡긴 편지의 이름</summary>
        public static string HeldName(LetterSave l)
        {
            DateTime due = DayOf(l.due);
            switch ((LetterWhen)l.when)
            {
                case LetterWhen.Season: return KoreanJosa.Fill("{name:이가} 오면 받을 편지", SeasonOf(due.Month));
                case LetterWhen.Birthday: return "생일에 받을 편지";
                case LetterWhen.Any: return "아무 날에나 받을 편지";
                default: return DayText(due) + "에 받을 편지";
            }
        }

        /// <summary>도착한 편지의 이름</summary>
        public static string FromName(LetterSave l) { return SeasonOf(DayOf(l.wrote).Month) + "의 내가 보낸 편지"; }

        /// <summary>지금 있는 곳. 편지 끝에 적어요</summary>
        public static string PlaceNow()
        {
            if (!WalkRest.Resting || WalkRest.Current == null) return "우편함 앞에서";
            switch (WalkRest.Current.At)
            {
                case WalkRest.Place.Bench: return "연못이 보이는 벤치에서";
                case WalkRest.Place.Tree: return "큰 나무 아래에서";
                case WalkRest.Place.Log: return "바닷가 통나무에서";
                case WalkRest.Place.Deck: return "연못 데크에서";
                case WalkRest.Place.Tea: return "몽이네 찻집에서";
                case WalkRest.Place.Pier: return "선착장 끝에서";
                case WalkRest.Place.Diner: return "바닷가 식당에서";
                case WalkRest.Place.Boat: return "먼 바다, 배 위에서";
                default: return "정원 벤치에서";
            }
        }
    }
}
