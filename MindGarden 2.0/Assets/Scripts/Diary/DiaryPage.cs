using System;
using System.Collections.Generic;
using System.Globalization;

namespace MindGarden
{
    /// <summary>꾸민 쪽에 붙인 것 하나. 자리는 종이 왼쪽 위가 (0, 0)이고 아래로 갈수록 커져요</summary>
    [Serializable]
    public class DiaryItem
    {
        public const int Photo = 0, Sticker = 1, Flower = 2, Tape = 3, Words = 4;

        public int kind;
        public string id;           // 그림 이름. 사진이면 사진 파일 이름
        public float x, y;          // 가운데 자리
        public float size;          // 너비
        public float angle;         // 왼쪽으로 돈 각도
        public float aspect = 1f;   // 사진: 높이 / 너비
        public string tape;         // 사진: 위에 붙인 테이프
        public string text = "";    // 글: 적은 글이나 일기에서 고른 부분. 비어 있으면 entry의 일기를 그대로 보여요
        public long entry;          // 글: 어느 일기에서 왔는지 (EmotionEntry.createdUnixSeconds). 따로 적은 글이면 0
        public float font = 36f;    // 글자 크기

        public DiaryItem Clone() { return (DiaryItem)MemberwiseClone(); }
    }

    /// <summary>하루에 한 장씩 꾸미는 쪽</summary>
    [Serializable]
    public class DiaryPage
    {
        public const int MaxPhotos = 3, MaxItems = 40;
        public const float Width = 920f, Height = 1182f, TextTop = 800f;

        public string day;          // yyyy-MM-dd
        public string paper = "line";
        public float textTop = TextTop;     // 저절로 들어가는 일기 글의 자리
        public bool noWords;                // 일기 글이 저절로 들어가지 않게
        public List<DiaryItem> items = new List<DiaryItem>();

        /// <summary>일기 글이 저절로 들어가는지. 일기를 골라 붙였으면 고른 것만 보여요</summary>
        public bool AutoWords { get { return !noWords && !items.Exists(i => i.kind == DiaryItem.Words && i.entry != 0); } }

        public int Photos { get { int n = 0; foreach (DiaryItem i in items) if (i.kind == DiaryItem.Photo) n++; return n; } }

        public DiaryPage Clone()
        {
            DiaryPage p = (DiaryPage)MemberwiseClone();
            p.items = new List<DiaryItem>();
            foreach (DiaryItem i in items) p.items.Add(i.Clone());
            return p;
        }

        public static string Key(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

        public static bool TryDay(string key, out DateTime day) { return DateTime.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out day); }
    }

    /// <summary>그날의 정원: 날씨와 거둔 것, 산책. 저절로 적혀요</summary>
    [Serializable]
    public class DiaryNote
    {
        public string day;
        public string weather = "";
        public List<string> reaped = new List<string>();    // 거둔 식물 이름 (거둔 순서)
        public int count;                                   // 거둔 밭 수
        public bool flower;                                 // 처음 거둔 것이 꽃인지
        public bool walked, sea;
    }

    /// <summary>쓰다 만 일기. 하루에 하나씩</summary>
    [Serializable]
    public class DiaryDraft
    {
        public string day;
        public int mood = -1;
        public string ask = "", text = "";
    }

    [Serializable]
    public class DiaryLog
    {
        public int version = 1;
        public List<DiaryPage> pages = new List<DiaryPage>();
        public List<DiaryNote> notes = new List<DiaryNote>();
        public List<DiaryDraft> drafts = new List<DiaryDraft>();
    }
}
