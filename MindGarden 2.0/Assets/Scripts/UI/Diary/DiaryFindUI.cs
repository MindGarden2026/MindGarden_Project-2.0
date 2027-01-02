using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 일기 찾기: 적은 말이나 기분으로 지난 일기를 찾고, 사진 있는 날과 꾸민 날을 모아 봐요.
    //  - 일기 글, 답한 질문, 꾸민 쪽의 짧은 글에서 찾아요. 누르면 그날의 책이 펼쳐지고, 닫으면 여기로 돌아와요.
    //  - 찾은 말은 저장하지 않아요. 몇 개를 찾았는지도 보여 주지 않아요.
    //  - 일기가 많아도 가볍게, 화면에 보이는 것과 그 둘레만 만들어요.
    public class DiaryFindUI : GardenUIBase
    {
        [SerializeField] private DiaryArt art;
        [SerializeField] private DiaryBookUI book;
        [SerializeField] private Sprite glassSprite;

        private const int Moods = 8;
        private const float Side = 44f, ListTop = 532f, PageWidth = 308f, Ahead = 700f;
        private static readonly string[] ModeNames = { "모두", "사진 있는 날", "꾸민 날", "질문에 답한 날" };
        private static readonly float[] ModeWidths = { 180f, 290f, 220f, 290f };

        // 목록의 한 칸. 화면 가까이 왔을 때만 만들어요
        private class Spot
        {
            public DateTime day;
            public string head;             // 연도 글자
            public DiaryPage page;
            public EmotionEntry entry;      // 보여 줄 일기
            public string text = "";
            public int from, count;         // 찾은 말의 자리
            public bool grid;
            public float x, top, height;
            public GameObject made;
        }

        private readonly List<Spot> rows = new List<Spot>();
        private readonly Image[] modeBacks = new Image[4], moodBacks = new Image[Moods];
        private GameObject root, clear;
        private InputField input;
        private ScrollRect scroll;
        private RectTransform content;
        private Text empty;
        private int mode, mood = -1;
        private float searchIn = -1f;

        protected override int SortingOrder { get { return 16; } }
        public bool IsOpen { get { return root.activeSelf; } }

        // ---------- 열고 닫기 ----------

        public void Open()
        {
            mode = 0;
            mood = -1;
            root.SetActive(true);
            input.text = "";
            Search();
            AudioManager.Play(SfxId.PageTurn);
        }

        /// <summary>닫아요. 찾던 말도 남기지 않아요</summary>
        public void Shut()
        {
            if (!IsOpen) return;
            Forget();
            input.text = "";
            root.SetActive(false);
        }

        private void Forget()
        {
            foreach (Spot r in rows) Drop(r);
            rows.Clear();
        }

        // ---------- 찾기 ----------

        private void Typed(string text)
        {
            clear.SetActive(text.Length > 0);
            searchIn = 0.25f;           // 적는 동안 글자마다 찾지 않게 조금 기다려요
        }

        private void Search()
        {
            searchIn = -1f;
            Forget();
            for (int i = 0; i < modeBacks.Length; i++) SetSliced(modeBacks[i], i == mode ? buttonSprite : disabledSprite, 2.3f);
            for (int i = 0; i < Moods; i++) SetSliced(moodBacks[i], i == mood ? buttonSprite : disabledSprite, 2.6f);

            Dictionary<DateTime, List<EmotionEntry>> days = new Dictionary<DateTime, List<EmotionEntry>>();
            foreach (EmotionEntry e in EmotionRecords.Store.Entries)
            {
                List<EmotionEntry> list;
                DateTime d = e.LocalTime.Date;
                if (!days.TryGetValue(d, out list)) days[d] = list = new List<EmotionEntry>();
                list.Add(e);
            }
            Dictionary<DateTime, DiaryPage> pages = new Dictionary<DateTime, DiaryPage>();
            foreach (DiaryPage p in DiaryStore.All.pages)
            {
                DateTime d;
                if (!DiaryPage.TryDay(p.day, out d)) continue;
                pages[d] = p;
                if (!days.ContainsKey(d)) days[d] = new List<EmotionEntry>();
            }

            string word = input.text.Trim();
            bool grid = (mode == 1 || mode == 2) && word.Length == 0;
            List<DateTime> order = new List<DateTime>(days.Keys);
            order.Sort((a, b) => b.CompareTo(a));       // 새 일기가 위에
            foreach (DateTime d in order)
            {
                DiaryPage p;
                pages.TryGetValue(d, out p);
                Spot r = Match(d, days[d], p, word);
                if (r == null) continue;
                r.grid = grid;
                rows.Add(r);
            }
            Place(grid);
            empty.text = rows.Count > 0 ? "" : word.Length > 0 || mode > 0 || mood >= 0 ? "찾는 일기가 없어요.\n다른 말이나 기분으로 찾아보세요." : "아직 적은 일기가 없어요.";
            content.anchoredPosition = Vector2.zero;
            scroll.velocity = Vector2.zero;
            Reveal();
        }

        // 조건에 맞는 날이면 보여 줄 칸을, 아니면 null
        private Spot Match(DateTime day, List<EmotionEntry> entries, DiaryPage page, string word)
        {
            if (mode == 1 && (page == null || page.Photos == 0)) return null;
            if (mode == 2 && page == null) return null;
            if (mode == 3 && !entries.Exists(e => !string.IsNullOrEmpty(e.ask) && !string.IsNullOrEmpty(e.memo))) return null;
            if (mood >= 0 && !entries.Exists(e => e.emotion == mood)) return null;

            entries.Sort((a, b) => a.createdUnixSeconds.CompareTo(b.createdUnixSeconds));
            Spot r = new Spot { day = day, page = page };
            if (word.Length == 0)
            {
                // 기분을 골랐으면 그 기분의 기록을, 질문을 골랐으면 답한 글을 먼저 보여요
                r.entry = entries.FindLast(e => (mood < 0 || e.emotion == mood) && (mode != 3 || !string.IsNullOrEmpty(e.ask)) && !string.IsNullOrEmpty(e.memo))
                    ?? entries.FindLast(e => mood < 0 || e.emotion == mood);
                bool wrote = r.entry != null && !string.IsNullOrEmpty(r.entry.memo);
                if (!wrote && page == null && mood < 0) return null;        // 기분만 고른 날은 기분으로 찾을 때만 보여요
                r.text = wrote ? Flat((mode == 3 ? r.entry.ask + "  " : "") + r.entry.memo) : page != null ? "꾸민 쪽만 있어요." : "적은 글이 없어요.";
                return r;
            }
            foreach (EmotionEntry e in entries)
            {
                if (mood >= 0 && e.emotion != mood) continue;
                if (Found(r, e.memo, word) || Found(r, e.ask, word)) { r.entry = e; return r; }
            }
            if (page != null)
                foreach (DiaryItem i in page.items)
                    if (i.kind == DiaryItem.Words && Found(r, i.text, word))
                    {
                        r.entry = entries.FindLast(e => e.Emotion != EmotionType.Note) ?? (entries.Count > 0 ? entries[entries.Count - 1] : null);
                        return r;
                    }
            return null;
        }

        private static string Flat(string s) { return s.Replace("\r", "").Replace('\n', ' '); }

        // 찾은 말의 앞뒤만 잘라 담아요
        private static bool Found(Spot r, string text, string word)
        {
            if (string.IsNullOrEmpty(text)) return false;
            text = Flat(text);
            int at = text.IndexOf(word, StringComparison.OrdinalIgnoreCase);
            if (at < 0) return false;
            int start = at <= 14 ? 0 : at - 12;
            string lead = start > 0 ? "…" : "";
            r.text = lead + text.Substring(start, Mathf.Min(text.Length - start, 140));
            r.from = lead.Length + at - start;
            r.count = Mathf.Min(word.Length, r.text.Length - r.from);
            return true;
        }

        // ---------- 자리 정하기 ----------

        private void Place(bool grid)
        {
            float y = 12f;
            if (!grid)
            {
                foreach (Spot r in rows)
                {
                    r.top = y;
                    r.height = 236f;
                    y += 252f;
                }
            }
            else
            {
                float high = PageWidth * DiaryPage.Height / DiaryPage.Width + 92f;
                List<Spot> all = new List<Spot>();
                int year = -1, n = 0;
                foreach (Spot r in rows)
                {
                    if (r.day.Year != year)
                    {
                        if (n % 3 != 0) y += high;
                        year = r.day.Year;
                        n = 0;
                        all.Add(new Spot { head = year + "년", top = y, height = 70f });
                        y += 76f;
                    }
                    r.x = n % 3 * 330f + 12f;
                    r.top = y;
                    r.height = high;
                    all.Add(r);
                    if (++n % 3 == 0) y += high;
                }
                if (n % 3 != 0) y += high;
                rows.Clear();
                rows.AddRange(all);
            }
            content.sizeDelta = new Vector2(0f, y + 60f);
        }

        // 화면 가까이에 온 칸을 만들고 멀어진 칸을 치워요. 꾸민 쪽은 한 프레임에 하나씩 그려요
        private void Reveal()
        {
            float at = content.anchoredPosition.y, low = at - Ahead, high = at + scroll.viewport.rect.height + Ahead;
            bool drew = false;
            foreach (Spot r in rows)
            {
                bool near = r.top + r.height > low && r.top < high;
                if (!near) { if (r.made != null) Drop(r); continue; }
                if (r.made != null || (r.page != null && drew)) continue;
                if (r.head != null) MakeHead(r); else if (r.grid) MakePage(r); else MakeCard(r);
                drew |= r.page != null;
            }
        }

        private static void Drop(Spot r)
        {
            if (r.made == null) return;
            r.made.SetActive(false);
            Destroy(r.made);
            r.made = null;
            if (r.page != null) DiaryStore.DropSmall(r.page);
        }

        // ---------- 칸 만들기 ----------

        private void MakeHead(Spot r)
        {
            Text t = MakeText("Year", content, 38, TextAnchor.MiddleLeft);
            t.text = r.head;
            TopRow(t.rectTransform, r.top, r.height, 14f);
            r.made = t.gameObject;
        }

        private void MakePage(Spot r)
        {
            Button b = MakeButton("Page", content, null, null, null, new Vector2(PageWidth, r.height - 14f));
            b.GetComponent<Image>().color = Color.clear;
            b.transition = Selectable.Transition.None;
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(r.x, -r.top));
            b.onClick.AddListener(() => book.Open(r.day));
            Small(b.transform, r, PageWidth, Vector2.zero);
            Text t = MakeText("Day", b.transform, 33, TextAnchor.MiddleCenter);
            t.text = r.day.Month + "월 " + r.day.Day + "일";
            Row(t.rectTransform, 8f, 54f, 0f);
            r.made = b.gameObject;
        }

        private void MakeCard(Spot r)
        {
            Button b = MakeButton("Card", content, null, disabledSprite, null, new Vector2(100f, r.height));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 1.8f);
            TopRow(b.GetComponent<RectTransform>(), r.top, r.height, 0f);
            b.onClick.AddListener(() => book.Open(r.day));
            r.made = b.gameObject;

            float left = 34f;
            if (r.entry != null)
            {
                RectTransform pic = NewRect("Mood", b.transform);
                pic.sizeDelta = new Vector2(70f, 70f);
                Anchor(pic, new Vector2(0f, 1f), new Vector2(34f, -22f));
                Image img = pic.gameObject.AddComponent<Image>();
                img.sprite = EmotionRecords.IconOf(art.moods, r.entry.Emotion);
                img.preserveAspect = true;
                img.raycastTarget = false;
                left = 120f;
            }
            float right = r.page != null ? 200f : 34f;
            Text date = MakeText("Date", b.transform, 35, TextAnchor.MiddleLeft);
            date.text = r.day.Year + "년 " + r.day.Month + "월 " + r.day.Day + "일 " + "일월화수목금토"[(int)r.day.DayOfWeek] + "요일";
            TopRow(date.rectTransform, 28f, 58f, 0f);
            date.rectTransform.offsetMin = new Vector2(left, date.rectTransform.offsetMin.y);
            date.rectTransform.offsetMax = new Vector2(-right, date.rectTransform.offsetMax.y);
            FitText(date, 24);

            RectTransform marks = NewRect("Marks", b.transform);
            Text t = MakeText("Text", b.transform, 33, TextAnchor.UpperLeft);
            t.supportRichText = false;
            t.text = r.text;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            foreach (RectTransform q in new[] { marks, t.rectTransform })
            {
                TopRow(q, 98f, 112f, 0f);
                q.offsetMin = new Vector2(38f, q.offsetMin.y);
                q.offsetMax = new Vector2(-right, q.offsetMax.y);
            }
            if (r.count > 0)
                foreach (Rect box in TextRuler.Boxes(t, r.from, r.count))
                {
                    RectTransform m = NewRect("Mark", marks);
                    m.anchorMin = m.anchorMax = m.pivot = new Vector2(0f, 1f);
                    m.anchoredPosition = new Vector2(box.x - 4f, -box.y);
                    m.sizeDelta = new Vector2(box.width + 8f, box.height);
                    Image img = m.gameObject.AddComponent<Image>();
                    img.color = new Color(0.80f, 0.89f, 0.63f);
                    img.raycastTarget = false;
                }
            if (r.page != null) Small(b.transform, r, 138f, new Vector2(816f, -28f));
        }

        private void Small(Transform parent, Spot r, float width, Vector2 at)
        {
            RectTransform box = NewRect("Small", parent);
            box.sizeDelta = new Vector2(width, width * DiaryPage.Height / DiaryPage.Width);
            Anchor(box, new Vector2(0f, 1f), at);
            float k = width / PageWidth;
            RectTransform sh = NewRect("Shade", box);
            Fill(sh);
            sh.offsetMin = new Vector2(-14f, -20f) * k;
            sh.offsetMax = new Vector2(14f, 10f) * k;
            Image shade = sh.gameObject.AddComponent<Image>();
            shade.sprite = art.shadow;
            shade.color = new Color(0.24f, 0.15f, 0.07f, 0.4f);
            shade.raycastTarget = false;
            RectTransform page = NewRect("Page", box);
            page.sizeDelta = new Vector2(DiaryPage.Width, DiaryPage.Height);
            Anchor(page, new Vector2(0f, 1f), Vector2.zero);
            page.localScale = Vector3.one * (width / DiaryPage.Width);
            new DiaryPageView(art, MakeText) { small = true }.Draw(page, r.page, r.day);
        }

        // ---------- 화면 만들기 ----------

        protected override void Update()
        {
            base.Update();
            if (!root.activeSelf) return;
            if (searchIn > 0f && (searchIn -= Time.unscaledDeltaTime) <= 0f) Search();
            Reveal();
        }

        protected override void Build(RectTransform canvas)
        {
            RectTransform rr = NewRect("Find", canvas);
            Fill(rr);
            root = rr.gameObject;
            rr.gameObject.AddComponent<Image>().color = new Color(0.98f, 0.937f, 0.851f);
            RectTransform safe = NewRect("Safe", rr);
            KeepSafe(safe);

            Text title = MakeText("Title", safe, 48, TextAnchor.MiddleCenter);
            title.text = "일기 찾기";
            TopRow(title.rectTransform, 50f, 92f, 250f);
            Button x = MakeButton("Close", safe, null, null, null, new Vector2(110f, 110f));
            x.GetComponent<Image>().sprite = closeSprite;
            Anchor(x.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(Edge, -42f));
            x.onClick.AddListener(Shut);

            BuildInput(safe);
            float at = Side;
            for (int i = 0; i < ModeNames.Length; i++)
            {
                int index = i;
                Button b = MakeButton("Mode_" + i, safe, ModeNames[i], disabledSprite, null, new Vector2(ModeWidths[i], 88f));
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(at, -306f));
                at += ModeWidths[i] + 4f;
                b.transition = Selectable.Transition.None;
                Text t = b.GetComponentInChildren<Text>();
                FontLook.Size(t, 32);
                t.rectTransform.offsetMin = new Vector2(14f, 8f);
                t.rectTransform.offsetMax = new Vector2(-14f, 0f);
                FitText(t, 22);
                b.onClick.AddListener(() => { mode = index; Search(); });
                modeBacks[i] = b.GetComponent<Image>();
            }
            for (int i = 0; i < Moods; i++)
            {
                int index = i;
                Button b = MakeButton("Mood_" + i, safe, null, disabledSprite, null, new Vector2(118f, 104f));
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(Side + i * 125f, -410f));
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { mood = mood == index ? -1 : index; Search(); });
                moodBacks[i] = b.GetComponent<Image>();
                RectTransform pic = NewRect("Icon", b.transform);
                pic.anchorMin = pic.anchorMax = new Vector2(0.5f, 0.5f);
                pic.sizeDelta = new Vector2(72f, 72f);
                pic.anchoredPosition = new Vector2(0f, 3f);
                Image img = pic.gameObject.AddComponent<Image>();
                img.sprite = EmotionRecords.IconOf(art.moods, (EmotionType)i);
                img.preserveAspect = true;
                img.raycastTarget = false;
            }

            RectTransform list = NewRect("List", safe);
            Fill(list);
            list.offsetMin = new Vector2(Side, 16f);
            list.offsetMax = new Vector2(-Side, -ListTop);
            list.gameObject.AddComponent<Image>().color = Color.clear;
            RectMask2D mask = list.gameObject.AddComponent<RectMask2D>();
            content = NewRect("Content", list);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = content.pivot = new Vector2(1f, 1f);
            content.sizeDelta = Vector2.zero;
            scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = list;
            scroll.content = content;
            scroll.horizontal = false;
            ListFade.Add(scroll, mask);
            empty = MakeText("Empty", list, 38, TextAnchor.MiddleCenter);
            Fill(empty.rectTransform);
            empty.color = TextSoft;

            TrackWindow(root, Shut);
            root.SetActive(false);
        }

        private void BuildInput(RectTransform safe)
        {
            RectTransform box = NewRect("Search", safe);
            TopRow(box, 176f, 112f, Side);
            Image back = box.gameObject.AddComponent<Image>();
            SetSliced(back, disabledSprite, 1.9f);
            RectTransform glass = NewRect("Glass", box);
            glass.sizeDelta = new Vector2(58f, 58f);
            Anchor(glass, new Vector2(0f, 0.5f), new Vector2(34f, 3f));
            Image gi = glass.gameObject.AddComponent<Image>();
            gi.sprite = glassSprite;
            gi.preserveAspect = true;
            gi.raycastTarget = false;
            Text hint = MakeText("Placeholder", box, 38, TextAnchor.MiddleLeft), text = MakeText("Text", box, 38, TextAnchor.MiddleLeft);
            hint.text = "찾을 말을 적어 주세요";
            hint.color = new Color(TextDark.r, TextDark.g, TextDark.b, 0.55f);
            text.supportRichText = false;
            foreach (Text t in new[] { hint, text })
            {
                Fill(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(112f, 10f);
                t.rectTransform.offsetMax = new Vector2(-124f, -4f);
            }
            input = box.gameObject.AddComponent<InputField>();
            input.targetGraphic = back;
            input.transition = Selectable.Transition.None;
            input.textComponent = text;
            input.placeholder = hint;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 30;
            TypingCare.Apply(input);
            input.onValueChanged.AddListener(Typed);
            Button gone = MakeButton("Clear", box, null, null, null, new Vector2(80f, 80f));
            gone.GetComponent<Image>().sprite = closeSprite;
            Anchor(gone.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-20f, 3f));
            gone.onClick.AddListener(() => { input.text = ""; Search(); });
            clear = gone.gameObject;
            clear.SetActive(false);
        }
    }
}
