using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 꾸민 쪽 하나를 그려요. 일기장의 작은 그림, 꾸미기 화면, 하루 보기의 책이 모두 이것을 같이 써요.
    // 종이는 920 x 1182이고, 작게 보일 때는 부모의 크기(localScale)로 줄여요.
    public class DiaryPageView
    {
        public readonly Dictionary<DiaryItem, RectTransform> items = new Dictionary<DiaryItem, RectTransform>();
        public RectTransform words;         // 일기 글 (글이 없으면 null)
        public Graphic paper;
        /// <summary>일기 글 대신 적을 글 (사진으로 저장할 때). 비워 두면 그날의 일기예요</summary>
        public string own;
        /// <summary>작은 사진으로 그려요 (여러 날을 모아 볼 때)</summary>
        public bool small;
        /// <summary>꾸미는 중이라 비어 있는 사진 자리도 보여요</summary>
        public bool editing;
        public InkLayer ink;

        private readonly DiaryArt art;
        private readonly Func<string, Transform, int, TextAnchor, Text> text;
        private readonly Action<Graphic> made;
        private readonly Dictionary<DiaryItem, Text> written = new Dictionary<DiaryItem, Text>();
        private List<EmotionEntry> entries = new List<EmotionEntry>();
        private bool night, ruled;
        private Text wordsText;
        // 줄 공책 그림의 첫 줄과 줄 사이
        private const float RuleFirst = 236f, RuleStep = 58f;

        private static readonly Color Ink = new Color(0.25f, 0.14f, 0.07f), Soft = new Color(0.40f, 0.25f, 0.13f);
        private static readonly Color NightInk = new Color(1f, 0.97f, 0.87f), NightSoft = new Color(0.88f, 0.86f, 0.95f);

        /// <param name="text">글자를 만드는 방법 (GardenUIBase.MakeText)</param>
        /// <param name="made">그림이나 글자를 하나 만들 때마다 (책에서 종이를 따라 휘게 할 때)</param>
        public DiaryPageView(DiaryArt art, Func<string, Transform, int, TextAnchor, Text> text, Action<Graphic> made = null)
        {
            this.art = art;
            this.text = text;
            this.made = made;
        }

        public void Draw(RectTransform root, DiaryPage page, DateTime day)
        {
            Clear(root);
            items.Clear();
            written.Clear();
            entries = EmotionRecords.OfDay(day);
            words = null;
            night = page.paper == "night";
            ruled = page.paper == "line";

            RectTransform back = Rect("Paper", root, 0f, 0f, DiaryPage.Width, DiaryPage.Height);
            paper = Picture(back, art.Paper(page.paper), Color.white);

            Text date = Words("Date", root, 46, TextAnchor.MiddleCenter, night ? NightInk : Ink, 60f, 44f, 800f, 66f);
            date.text = day.Year + "년 " + day.Month + "월 " + day.Day + "일 " + "일월화수목금토"[(int)day.DayOfWeek] + "요일";
            Header(root, day, night ? NightSoft : Soft);

            StringBuilder sb = new StringBuilder();
            if (own != null) sb.Append(own);
            else if (page.AutoWords) foreach (EmotionEntry e in entries)
                if (!string.IsNullOrEmpty(e.memo)) sb.Append(sb.Length > 0 ? "\n" : "").Append(e.memo);
            if (sb.Length > 0)
            {
                Text t = Words("Words", root, 38, TextAnchor.UpperLeft, night ? NightInk : Ink, 110f, page.textTop, 710f, 100f);
                t.text = sb.ToString();
                wordsText = t;
                words = t.rectTransform;
                PlaceWords(page);
            }
            foreach (DiaryItem i in page.items) if (editing || i.kind != DiaryItem.Slot) Add(root, i);
            ink = null;
            if (page.strokes.Count > 0 || editing)
            {
                ink = Stretch("Ink", root, Vector2.zero, Vector2.one).gameObject.AddComponent<InkLayer>();
                ink.ink = art.ink;
                ink.raycastTarget = false;
                ink.Show(page.strokes);
                if (made != null) made(ink);
            }
        }

        /// <summary>일기 글의 자리를 맞춰요. 줄 공책에서는 글이 줄과 줄의 한가운데에 와요. 글이 길면 작아져요</summary>
        public void PlaceWords(DiaryPage page)
        {
            if (words == null) return;
            Text t = wordsText;
            t.resizeTextForBestFit = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            FontLook.Lines(t, 1f);
            const float end = DiaryPage.Height - 46f;
            float top = page.textTop;
            words.sizeDelta = new Vector2(710f, 100f);
            if (ruled)
            {
                float center;
                if (TextRuler.Fit(t, RuleStep, out center))
                {
                    float at = OnRule(top, center), high = t.preferredHeight + 8f;
                    if (at + high <= end + 12f)
                    {
                        words.anchoredPosition = new Vector2(words.anchoredPosition.x, -at);
                        words.sizeDelta = new Vector2(710f, high);
                        return;
                    }
                }
                FontLook.Lines(t, 1f);
            }
            words.anchoredPosition = new Vector2(words.anchoredPosition.x, -top);
            words.sizeDelta = new Vector2(710f, Mathf.Min(t.preferredHeight + 8f, end - top));
            Fit(t, 20);
        }

        // 글자의 가운데가 줄과 줄의 한가운데에 오는, 가장 가까운 자리
        private static float OnRule(float top, float center)
        {
            const float first = RuleFirst - RuleStep * 0.5f;
            return first + Mathf.Max(0, Mathf.RoundToInt((top + center - first) / RuleStep)) * RuleStep - center;
        }

        public static void Clear(RectTransform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject g = root.GetChild(i).gameObject;
                g.SetActive(false);         // 지워지기 전 한 프레임 동안 겹쳐 보이지 않게
                UnityEngine.Object.Destroy(g);
            }
        }

        // 기분 그림 + "기쁨  ·  맑음, 3도  ·  튤립을 거뒀어요"
        private void Header(RectTransform root, DateTime day, Color color)
        {
            EmotionEntry last = entries.FindLast(e => e.Emotion != EmotionType.Note);
            string line = DiaryStore.LineOf(day);
            if (last != null) line = line.Length > 0 ? last.Emotion.ToKorean() + "  ·  " + line : last.Emotion.ToKorean();
            if (line.Length == 0) return;
            Text t = Words("Line", root, 30, TextAnchor.MiddleLeft, color, 0f, 118f, 100f, 62f);
            t.text = line;
            float icon = last != null ? 72f : 0f, w = Mathf.Min(t.preferredWidth + 6f, 800f - icon), x = (DiaryPage.Width - w - icon) * 0.5f;
            Place(t.rectTransform, x + icon, 118f, w, 62f);
            Fit(t, 20);
            if (last != null) Picture(Rect("Mood", root, x, 119f, 60f, 60f), EmotionRecords.IconOf(art.moods, last.Emotion), Color.white).preserveAspect = true;
        }

        // ---------- 붙인 것 ----------

        public RectTransform Add(RectTransform root, DiaryItem i)
        {
            RectTransform r = new GameObject("Item", typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(root, false);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            items[i] = r;
            if (i.kind == DiaryItem.Photo) MakePhoto(r, i);
            else if (i.kind == DiaryItem.Words) MakeWords(r, i);
            else if (i.kind == DiaryItem.Slot) MakeSlot(r, i);
            else if (i.kind == DiaryItem.Memo) MakeMemo(r, i);
            else
            {
                Sprite s = art.Of(i);
                Image img = Picture(Stretch("Picture", r, Vector2.zero, Vector2.one), s, Color.white);
                img.enabled = s != null;
            }
            Move(i);
            if (ink != null) ink.transform.SetAsLastSibling();      // 그림은 늘 맨 위에
            return r;
        }

        /// <summary>자리와 크기, 각도를 다시 맞춰요</summary>
        public void Move(DiaryItem i)
        {
            RectTransform r;
            if (!items.TryGetValue(i, out r)) return;
            r.anchoredPosition = new Vector2(i.x, -i.y);
            r.localRotation = Quaternion.Euler(0f, 0f, i.angle);
            if (i.kind == DiaryItem.Words)
            {
                Text t = written[i];
                FontLook.Size(t, Mathf.RoundToInt(i.font));
                FontLook.Lines(t, 1f);
                float center = 0f;
                // 줄 공책에 반듯하게 붙인 글은 줄에 맞춰요. 기울이거나 아주 크고 작은 글은 자유롭게 둬요
                bool fit = ruled && Mathf.Abs(i.angle) < 0.1f && i.font >= 26f && i.font <= 44f && TextRuler.Fit(t, RuleStep, out center);
                r.sizeDelta = new Vector2(i.size, 100f);
                float high = Mathf.Max(40f, t.preferredHeight + 6f);
                r.sizeDelta = new Vector2(i.size, high);        // 높이는 글의 길이를 따라가요
                if (fit) r.anchoredPosition = new Vector2(i.x, -OnRule(i.y - high * 0.5f, center) - high * 0.5f);
                return;
            }
            r.sizeDelta = new Vector2(i.size, i.size * Shape(i));
            if (i.kind == DiaryItem.Memo) r.GetChild(1).localScale = Vector3.one * (i.size / MemoWidth);
            if (i.kind == DiaryItem.Slot) Tapes(r, i);
            if (i.kind != DiaryItem.Photo) return;
            r.GetChild(0).localPosition = Quaternion.Euler(0f, 0f, -i.angle) * new Vector3(0f, -7f, 0f);      // 그림자는 늘 아래로 져요
            Tapes(r, i);
        }

        /// <summary>높이 / 너비</summary>
        public float Shape(DiaryItem i)
        {
            if (i.kind == DiaryItem.Photo || i.kind == DiaryItem.Slot) return i.aspect;
            if (i.kind == DiaryItem.Memo) return MemoHeight / MemoWidth;
            if (i.kind == DiaryItem.Words) return items[i].sizeDelta.y / Mathf.Max(1f, i.size);
            Sprite s = art.Of(i);
            return s != null ? s.rect.height / s.rect.width : 1f;
        }

        // 붙인 글. 손가락으로 잡을 수 있게 투명한 칸 위에 글을 놓아요
        private void MakeWords(RectTransform r, DiaryItem i)
        {
            Picture(Stretch("Area", r, Vector2.zero, Vector2.one), null, Color.clear);
            Text t = Words("Words", r, 36, TextAnchor.UpperLeft, night ? NightInk : Ink, 0f, 0f, 100f, 100f);
            RectTransform tr = t.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            string own = i.text;
            if (string.IsNullOrEmpty(own))
            {
                EmotionEntry e = entries.Find(q => q.createdUnixSeconds == i.entry);
                own = e != null ? e.memo : "";      // 일기를 고치면 붙인 글도 함께 바뀌어요
            }
            t.text = own;
            written[i] = t;
        }

        // 비어 있는 사진 자리. 누르면 사진을 붙여요 (DiaryEditUI)
        private void MakeSlot(RectTransform r, DiaryItem i)
        {
            Picture(Stretch("Area", r, Vector2.zero, Vector2.one), null, new Color(1f, 0.99f, 0.97f, 0.62f));
            DashFrame dash = Stretch("Dash", r, Vector2.zero, Vector2.one).gameObject.AddComponent<DashFrame>();
            dash.color = new Color(0.59f, 0.49f, 0.33f);
            dash.raycastTarget = false;
            Picture(Stretch("Camera", r, new Vector2(0.36f, 0.34f), new Vector2(0.64f, 0.66f)), art.slotSprite, Color.white).preserveAspect = true;
            Image a = Picture(Rect("Tape", r, 0f, 0f, 10f, 10f), art.Tape(i.tape), Color.white), b = Picture(Rect("Tape", r, 0f, 0f, 10f, 10f), art.Tape(i.tape), Color.white);
            a.enabled = b.enabled = a.sprite != null;
            b.gameObject.SetActive(i.aspect > 1.05f);
        }

        private const float MemoWidth = 400f, MemoHeight = 250f;

        // 몽이의 쪽지. 400 x 250으로 만들고 크기에 맞춰 통째로 줄여요
        private void MakeMemo(RectTransform r, DiaryItem i)
        {
            Picture(Stretch("Memo", r, Vector2.zero, Vector2.one), art.Memo(i.id), Color.white);
            RectTransform box = Stretch("Inside", r, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            box.sizeDelta = new Vector2(MemoWidth, MemoHeight);
            Picture(Rect("Mongi", box, 18f, 134f, 96f, 104f), art.mongi, Color.white).preserveAspect = true;
            Text t = Words("Words", box, 34, TextAnchor.UpperLeft, Ink, 30f, 28f, 350f, 104f);
            t.text = i.text;
            Fit(t, 22);
            Text from = Words("From", box, 28, TextAnchor.MiddleLeft, Soft, 126f, 186f, 160f, 44f);
            from.text = "몽이가";
            RectTransform tape = Rect("Tape", box, 0f, 0f, 124f, 32f);
            tape.pivot = new Vector2(0.5f, 0.5f);
            tape.anchoredPosition = new Vector2(MemoWidth * 0.52f, 2f);
            tape.localRotation = Quaternion.Euler(0f, 0f, 3f);
            Picture(tape, art.Tape("plain"), new Color(1f, 1f, 1f, 0.92f));
        }

        // 하얀 테두리가 있는 사진. 테두리는 사진 너비의 4%
        private void MakePhoto(RectTransform r, DiaryItem i)
        {
            const float edge = 0.04f;
            float up = edge / Mathf.Max(0.1f, i.aspect);
            RectTransform shade = Stretch("Shade", r, Vector2.zero, Vector2.one);
            shade.pivot = new Vector2(0.5f, 0.5f);
            Picture(shade, art.shadow, new Color(0.24f, 0.15f, 0.07f, 0.42f));
            shade.localScale = Vector3.one * 1.09f;
            Picture(Stretch("White", r, Vector2.zero, Vector2.one), null, new Color(1f, 0.992f, 0.973f));

            RawImage img = Stretch("Photo", r, new Vector2(edge, up), new Vector2(1f - edge, 1f - up)).gameObject.AddComponent<RawImage>();
            img.raycastTarget = false;
            Texture2D t = small ? DiaryStore.SmallPhoto(i.id) : DiaryStore.Photo(i.id);
            img.texture = t;
            if (t == null) img.color = new Color(0.90f, 0.86f, 0.78f);      // 사진을 읽지 못하면 빈 종이로
            else
            {
                // 칸 모양에 맞게 가운데를 잘라 보여요
                float room = (i.aspect - edge * 2f) / (1f - edge * 2f), own = t.height / (float)t.width;
                img.uvRect = own > room ? new Rect(0f, (1f - room / own) * 0.5f, 1f, room / own) : new Rect((1f - own / room) * 0.5f, 0f, own / room, 1f);
            }
            if (made != null) made(img);
            Image a = Picture(Rect("Tape", r, 0f, 0f, 10f, 10f), art.Tape(i.tape), Color.white), b = Picture(Rect("Tape", r, 0f, 0f, 10f, 10f), art.Tape(i.tape), Color.white);
            a.enabled = b.enabled = a.sprite != null;
            b.gameObject.SetActive(i.aspect > 1.05f);
        }

        // 세로 사진은 두 귀퉁이에, 가로 사진은 위 가운데에 붙여요
        private static void Tapes(RectTransform r, DiaryItem i)
        {
            bool tall = i.aspect > 1.05f;
            RectTransform a = (RectTransform)r.GetChild(3), b = (RectTransform)r.GetChild(4);
            Vector2 size = new Vector2(0.48f, 0.125f) * i.size * (tall ? 1f : 1.15f);
            Tape(a, size, new Vector2(tall ? 0.10f : 0.5f, 1f), tall ? 30f : 3f);
            Tape(b, size, new Vector2(0.90f, 1f), -30f);
        }

        private static void Tape(RectTransform t, Vector2 size, Vector2 at, float angle)
        {
            t.anchorMin = t.anchorMax = at;
            t.pivot = new Vector2(0.5f, 0.5f);
            t.anchoredPosition = Vector2.zero;
            t.sizeDelta = size;
            t.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        // ---------- 도구 ----------

        private static void Place(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            Place(r, x, y, w, h);
            return r;
        }

        private static RectTransform Stretch(string name, Transform parent, Vector2 min, Vector2 max)
        {
            RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = min;
            r.anchorMax = max;
            r.offsetMin = r.offsetMax = Vector2.zero;
            return r;
        }

        private Image Picture(RectTransform r, Sprite sprite, Color color)
        {
            Image img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (made != null) made(img);
            return img;
        }

        private Text Words(string name, RectTransform root, int size, TextAnchor align, Color color, float x, float y, float w, float h)
        {
            Text t = text(name, root, size, align);
            t.supportRichText = false;
            t.color = color;
            Place(t.rectTransform, x, y, w, h);
            if (made != null) made(t);
            return t;
        }

        private static void Fit(Text t, int smallest)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = FontLook.Scaled(t.font, smallest);
            t.resizeTextMaxSize = t.fontSize;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }
    }
}
