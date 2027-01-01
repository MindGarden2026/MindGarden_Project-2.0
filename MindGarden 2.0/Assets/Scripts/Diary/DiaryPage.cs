using System;
using System.Collections.Generic;
using System.Globalization;

namespace MindGarden
{
    /// <summary>꾸민 쪽에 붙인 것 하나. 자리는 종이 왼쪽 위가 (0, 0)이고 아래로 갈수록 커져요</summary>
    [Serializable]
    public class DiaryItem
    {
        public const int Photo = 0, Sticker = 1, Flower = 2, Tape = 3, Words = 4, Slot = 5, Memo = 6;     // Slot: 아직 비어 있는 사진 자리, Memo: 몽이의 쪽지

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

    /// <summary>손가락으로 그은 선 하나. 다 그은 뒤에는 바꾸지 않아요 (되돌리기가 같은 선을 나눠 써요)</summary>
    [Serializable]
    public class DiaryStroke
    {
        public const int Pencil = 0, Crayon = 1, Marker = 2;

        public int pen;
        public int color;           // 0xRRGGBB
        public float width;
        public List<int> points = new List<int>();     // x, y를 번갈아. 반 칸 단위 (실제 자리의 2배)

        public UnityEngine.Vector2 At(int i) { return new UnityEngine.Vector2(points[i * 2] * 0.5f, points[i * 2 + 1] * 0.5f); }
        public UnityEngine.Color Color { get { return new UnityEngine.Color(((color >> 16) & 255) / 255f, ((color >> 8) & 255) / 255f, (color & 255) / 255f, 1f); } }

        public void Add(UnityEngine.Vector2 p)
        {
            points.Add(UnityEngine.Mathf.RoundToInt(p.x * 2f));
            points.Add(UnityEngine.Mathf.RoundToInt(p.y * 2f));
        }

        /// <summary>이 자리에서 reach 안에 선이 지나는지 (지우개)</summary>
        public bool Near(UnityEngine.Vector2 p, float reach)
        {
            reach += width * 0.5f;
            int n = points.Count / 2;
            for (int i = 0; i < n; i++)
            {
                UnityEngine.Vector2 a = At(i), d = At(UnityEngine.Mathf.Min(n - 1, i + 1)) - a;
                float t = d.sqrMagnitude < 0.01f ? 0f : UnityEngine.Mathf.Clamp01(UnityEngine.Vector2.Dot(p - a, d) / d.sqrMagnitude);
                if ((a + d * t - p).sqrMagnitude < reach * reach) return true;
            }
            return false;
        }
    }

    /// <summary>하루에 한 장씩 꾸미는 쪽</summary>
    [Serializable]
    public class DiaryPage
    {
        public const int MaxPhotos = 3, MaxItems = 40, MaxInk = 16000;      // MaxInk: 한 쪽에 그릴 수 있는 점의 수 (x와 y를 따로 세요)
        public const float Width = 920f, Height = 1182f, TextTop = 800f;

        public string day;          // yyyy-MM-dd
        public string paper = "line";
        public float textTop = TextTop;     // 저절로 들어가는 일기 글의 자리
        public bool noWords;                // 일기 글이 저절로 들어가지 않게
        public List<DiaryItem> items = new List<DiaryItem>();
        public List<DiaryStroke> strokes = new List<DiaryStroke>();     // 손글씨와 그림

        public int Ink { get { int n = 0; foreach (DiaryStroke s in strokes) n += s.points.Count; return n; } }
        /// <summary>아무것도 꾸미지 않은 기본 종이인지 (비어 있는 사진 자리는 세지 않아요)</summary>
        public bool Blank { get { return paper == "line" && !noWords && strokes.Count == 0 && !items.Exists(i => i.kind != DiaryItem.Slot); } }

        /// <summary>일기 글이 저절로 들어가는지. 일기를 골라 붙였으면 고른 것만 보여요</summary>
        public bool AutoWords { get { return !noWords && !items.Exists(i => i.kind == DiaryItem.Words && i.entry != 0); } }

        public int Photos { get { int n = 0; foreach (DiaryItem i in items) if (i.kind == DiaryItem.Photo) n++; return n; } }

        public DiaryPage Clone()
        {
            DiaryPage p = (DiaryPage)MemberwiseClone();
            p.items = new List<DiaryItem>();
            foreach (DiaryItem i in items) p.items.Add(i.Clone());
            p.strokes = new List<DiaryStroke>(strokes);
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
        public List<LetterSave> letters = new List<LetterSave>();     // 나중의 나에게 쓴 편지 (Letters)
        public LetterDraft letterDraft = new LetterDraft();
    }
}
