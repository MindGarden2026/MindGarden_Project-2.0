using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGarden
{
    // 하루 모아보기: 하루를 일기장처럼 한 쪽씩 넘겨 읽어요
    //  - 첫 쪽: 그날 고른 기분들 / 꾸민 쪽(꾸몄을 때만) / 가운데: 기록 한 건이 한 쪽 / 마지막 쪽: 하루를 마치는 한마디
    //  - 좌우로 밀면 종이가 손가락을 따라 말려 넘어가요. 조금만 밀고 놓으면 제자리로 돌아가요. 아래 버튼으로도 넘겨요.
    //  - 종이는 두 장이에요: 넘어가는 장(top)과 그 아래 장(under). 모양은 Book 폴더의 PageCurl이 계산해요.
    //  - 고치기와 지우기는 일기장 달력에서 해요. 한마디는 같은 날짜면 늘 같은 것이 나와요 (DiaryQuoteBank).
    public class DiaryBookUI : GardenUIBase
    {
        [Tooltip("기분 그림 (EmotionType 순서)")]
        [SerializeField] private Sprite[] icons = new Sprite[0];
        [SerializeField] private DiaryArt art;
        [SerializeField] private DiarySaveUI save;

        private const float TurnSeconds = 0.95f;            // 한 쪽을 끝까지 넘기는 시간
        private const float PageWidth = 920f, PageHeight = 1182f;
        private const float Enough = 0.22f;                 // 이만큼 넘겼다가 놓으면 끝까지 넘어가요

        // 종이 한 장
        private class Leaf
        {
            public PageCurl curl = new PageCurl(PageWidth, PageHeight);
            public GameObject root;
            public CanvasGroup fade;
            public Image icon;
            public Text day, heading, body, author, ghostHeading, ghostBody;
            public readonly List<Graphic> parts = new List<Graphic>();
            public RectTransform decor;             // 꾸민 쪽이 그려지는 자리
            public readonly List<Graphic> decorParts = new List<Graphic>();
            public DiaryPageView view;

            public void Bend(float turned)
            {
                curl.Set(turned);
                fade.alpha = 1f - Mathf.Clamp01((turned - 0.87f) / 0.12f);      // 태블릿에서는 왼쪽에 자리가 남아서, 다 넘어간 종이가 옅어지며 사라져요
                foreach (Graphic g in parts) g.SetVerticesDirty();
                foreach (Graphic g in decorParts) g.SetVerticesDirty();
            }
        }

        private Window window;
        private Leaf top, under;
        private LeafPaper shadow;
        private Text dots;
        private Button prev, next;
        private List<EmotionEntry> entries = new List<EmotionEntry>();
        private class Slice { public EmotionEntry entry; public string text; public bool more; }
        private readonly List<Slice> sheets = new List<Slice>();    // 기록을 쪽으로 나눈 것 (긴 글은 여러 쪽)
        private const float BodyWidth = PageWidth - 148f, BodyHeight = 590f;
        private DateTime date;
        private DiaryPage decorated;        // 이날 꾸민 쪽 (없으면 null)
        private int page, goal;
        private bool turning, dragging, pressing;
        private Vector2 pressAt;
        private float pressTime;

        // 첫 쪽 + 꾸민 쪽 + 기록 수 + 마지막 쪽
        private int PageCount { get { return sheets.Count + (decorated != null ? 3 : 2); } }

        protected override int SortingOrder { get { return 17; } }

        public void Open(DateTime day)
        {
            StopAllCoroutines();
            date = day.Date;
            entries = EmotionRecords.OfDay(date);
            decorated = DiaryStore.PageOf(date);
            Split();
            pressing = false;
            Rest(decorated != null ? 1 : 0);        // 꾸민 날은 꾸민 쪽부터 펼쳐요
            ShowWindow(window);
            AudioManager.Play(SfxId.PageTurn);
        }

        /// <summary>펼쳐져 있으면 덮어요 (잠금)</summary>
        public void Shut()
        {
            save.Shut();
            if (window.root.activeSelf) Close();
        }

        private void Close()
        {
            StopAllCoroutines();
            turning = dragging = pressing = false;
            window.root.SetActive(false);
            AudioManager.Play(SfxId.BookClose);
        }

        // 한 쪽에 다 들어가지 않는 긴 글을 나눠요
        private void Split()
        {
            sheets.Clear();
            foreach (EmotionEntry e in entries)
            {
                string rest = e.memo ?? "";
                if (rest.Length > 0 && !string.IsNullOrEmpty(e.ask)) rest = e.ask + "\n\n" + rest;
                bool more = false;
                while (rest.Length > 0 && !Fits(rest, 30) && sheets.Count < 60)
                {
                    int n = Mathf.Clamp(Room(rest, 34), 1, rest.Length);
                    if (n >= rest.Length) break;
                    int gap = rest.LastIndexOfAny(new[] { ' ', '\n' }, n - 1);
                    if (gap > n / 2) n = gap + 1;       // 낱말 가운데서 끊지 않아요
                    sheets.Add(new Slice { entry = e, text = rest.Substring(0, n).TrimEnd(), more = more });
                    rest = rest.Substring(n).TrimStart();
                    more = true;
                }
                if (rest.Length > 0 || !more) sheets.Add(new Slice { entry = e, text = rest, more = more });
            }
        }

        private readonly TextGenerator ruler = new TextGenerator();

        // 이 크기로 적으면 한 쪽에 몇 글자가 들어가는지
        private int Room(string text, int size)
        {
            TextGenerationSettings s = top.body.GetGenerationSettings(new Vector2(BodyWidth, BodyHeight));
            s.resizeTextForBestFit = false;
            s.fontSize = FontLook.Scaled(font, size);
            s.textAnchor = TextAnchor.UpperLeft;
            s.verticalOverflow = VerticalWrapMode.Truncate;
            ruler.Invalidate();
            return ruler.Populate(text, s) ? ruler.characterCountVisible : text.Length;
        }

        private bool Fits(string text, int size) { return Room(text, size) >= text.Length; }

        // ---------- 손가락으로 넘기기 ----------

        protected override void Update()
        {
            base.Update();
            Pointer p = Pointer.current;
            if (p == null || !window.root.activeSelf) return;
            if (save.IsOpen) { pressing = false; return; }      // 저장 창 뒤에서 쪽이 넘어가지 않게
            Vector2 pos = p.position.ReadValue();
            if (p.press.wasPressedThisFrame)
            {
                pressAt = pos;
                pressTime = Time.unscaledTime;
                pressing = !turning && RectTransformUtility.RectangleContainsScreenPoint(window.panel, pos, null);
                return;
            }
            if (!pressing) return;

            float wide = Mathf.Max(1f, PageWidth * window.panel.lossyScale.x);      // 화면에서의 종이 너비
            Vector2 d = pos - pressAt;
            if (p.press.wasReleasedThisFrame)
            {
                pressing = false;
                float swipe = Mathf.Abs(d.x) / wide;
                bool quick = swipe > 0.06f && Time.unscaledTime - pressTime < 0.35f;
                if (dragging)
                {
                    dragging = false;
                    bool same = d.x < 0f == goal > page;        // 처음 민 쪽으로 놓았는지
                    StartCoroutine(Glide(same && (quick || Moved() > Enough)));
                }
                else if (Accessibility.ReduceMotion && swipe > 0.1f && Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.2f) Turn(d.x < 0f ? 1 : -1);
                return;
            }
            if (!p.press.isPressed) { pressing = false; return; }

            if (!dragging)
            {
                if (Accessibility.ReduceMotion || Mathf.Abs(d.x) < wide * 0.02f || Mathf.Abs(d.x) < Mathf.Abs(d.y) * 1.2f) return;
                if (!Begin(d.x < 0f ? 1 : -1)) { pressing = false; return; }
                dragging = true;
            }
            float moved = Mathf.Clamp01((goal > page ? -d.x : d.x) / wide * 0.8f);
            Bend(goal > page ? moved : 1f - moved);
        }

        // 지금 얼마나 넘어갔는지 (0~1, 어느 쪽으로 넘기든)
        private float Moved() { return goal > page ? top.curl.Turned : 1f - top.curl.Turned; }

        // ---------- 넘기기 ----------

        private void Turn(int dir)
        {
            if (turning) return;
            if (Accessibility.ReduceMotion)
            {
                int to = page + dir;
                if (to < 0 || to >= PageCount) return;
                AudioManager.Play(SfxId.PageTurn);
                Rest(to);
                return;
            }
            if (Begin(dir)) StartCoroutine(Glide(true));
        }

        // 다음으로: 지금 쪽이 넘어가고 아래에 다음 쪽 / 이전으로: 넘어갔던 이전 쪽이 돌아와 지금 쪽을 덮어요
        private bool Begin(int dir)
        {
            int to = page + dir;
            if (turning || to < 0 || to >= PageCount) return false;
            turning = true;
            goal = to;
            Draw(top, dir > 0 ? page : to);
            Draw(under, dir > 0 ? to : page);
            under.root.SetActive(true);
            Bend(dir > 0 ? 0f : 1f);
            AudioManager.Play(SfxId.PageTurn);
            return true;
        }

        private void Bend(float turned)
        {
            top.Bend(turned);
            shadow.SetVerticesDirty();
        }

        // 끝까지 넘기거나(finish) 제자리로 돌려놓아요
        private IEnumerator Glide(bool finish)
        {
            float from = top.curl.Turned, to = finish == goal > page ? 1f : 0f;
            float seconds = TurnSeconds * Mathf.Lerp(0.35f, 1f, Mathf.Abs(to - from));
            bool still = Mathf.Abs(to - from) > 0.98f;      // 멈춰 있다가 시작하면 천천히 떠나고, 손을 놓은 뒤에는 바로 이어서 움직여요
            for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / seconds)
            {
                float k = still ? t * t * (3f - 2f * t) : 1f - (1f - t) * (1f - t);
                Bend(Mathf.Lerp(from, to, k));
                yield return null;
            }
            Rest(finish ? goal : page);
        }

        // 한 쪽을 펼쳐 두고 쉬는 모습
        private void Rest(int at)
        {
            turning = dragging = false;
            page = goal = at;
            Draw(top, page);
            Bend(0f);
            under.root.SetActive(false);

            prev.interactable = page > 0;
            next.interactable = page < PageCount - 1;
            if (PageCount > 12) dots.text = (page + 1) + " / " + PageCount;
            else
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < PageCount; i++) sb.Append(i == page ? "•" : "<color=#40241255>•</color>");
                dots.text = sb.ToString();
            }
        }

        // ---------- 한 쪽 그리기 ----------

        private void Draw(Leaf leaf, int at)
        {
            bool decor = decorated != null && at == 1;
            leaf.decorParts.Clear();
            DiaryPageView.Clear(leaf.decor);
            leaf.decor.gameObject.SetActive(decor);
            leaf.day.enabled = leaf.heading.enabled = leaf.body.enabled = leaf.author.enabled = !decor;
            if (decor)
            {
                leaf.icon.enabled = false;
                leaf.ghostHeading.text = leaf.ghostBody.text = "";
                leaf.view.Draw(leaf.decor, decorated, date);
                return;
            }
            if (decorated != null && at > 1) at--;      // 꾸민 쪽을 빼고 센 차례
            EmotionEntry last = entries.Count > 0 ? entries[entries.Count - 1] : null;
            leaf.day.text = date.Year + "년 " + date.Month + "월 " + date.Day + "일";
            Slice sheet = at >= 1 && at <= sheets.Count ? sheets[at - 1] : null;
            EmotionEntry shown = sheet != null ? sheet.entry : last;
            leaf.icon.enabled = shown != null;
            if (shown != null) leaf.icon.sprite = EmotionRecords.IconOf(icons, shown.Emotion);
            leaf.author.text = "";
            SetBody(leaf.body, TextAnchor.UpperLeft, 38, 24, 1f);

            if (at == 0)
            {
                leaf.heading.text = "이날의 마음";
                StringBuilder sb = new StringBuilder();
                foreach (EmotionEntry e in entries)
                    sb.Append(e.LocalTime.ToString("HH:mm")).Append("   ").Append(e.Emotion.ToKorean()).Append('\n');
                SetBody(leaf.body, TextAnchor.UpperCenter, 40, 22, 1f);
                leaf.body.text = entries.Count > 0 ? sb.ToString().TrimEnd() : "이 날은 기록이 없어요.";
            }
            else if (sheet != null)
            {
                leaf.heading.text = shown.LocalTime.ToString("HH:mm") + "  " + shown.Emotion.ToKorean() + (sheet.more ? " (이어서)" : "");
                bool has = sheet.text.Length > 0;
                if (!has) SetBody(leaf.body, TextAnchor.UpperCenter, 38, 24, 0.55f);
                leaf.body.text = has ? sheet.text : "적은 글이 없어요";
            }
            else
            {
                leaf.heading.text = "하루를 마치며";
                DiaryQuote q = PickQuote(last);
                SetBody(leaf.body, TextAnchor.MiddleCenter, 46, 30, 1f);
                leaf.body.text = q != null ? q.text : "";
                leaf.author.text = q != null && !string.IsNullOrEmpty(q.author) ? "- " + q.author : "";
            }

            // 뒷면에 비치는 글씨
            leaf.ghostHeading.text = leaf.heading.text;
            leaf.ghostBody.text = leaf.body.text;
            leaf.ghostBody.alignment = leaf.body.alignment;
            leaf.ghostBody.fontSize = leaf.body.fontSize;
            leaf.ghostBody.resizeTextMinSize = leaf.body.resizeTextMinSize;
            leaf.ghostBody.resizeTextMaxSize = leaf.body.resizeTextMaxSize;
        }

        private void SetBody(Text body, TextAnchor align, int size, int smallest, float alpha)
        {
            body.alignment = align;
            FontLook.Size(body, size);
            body.color = new Color(TextDark.r, TextDark.g, TextDark.b, alpha);
            FitText(body, smallest);
        }

        // 그날 마지막 기분에 어울리는 한마디. 같은 날짜면 늘 같은 것
        private DiaryQuote PickQuote(EmotionEntry last)
        {
            List<DiaryQuote> pool = new List<DiaryQuote>();
            foreach (DiaryQuote q in DiaryQuoteBank.All)
                if (q.emotions == null || q.emotions.Length == 0 || (last != null && Array.IndexOf(q.emotions, last.Emotion) >= 0)) pool.Add(q);
            return pool.Count > 0 ? pool[(date.Year * 400 + date.DayOfYear) % pool.Count] : null;
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "", 1290f, Close);
            RectTransform panel = window.panel;
            SizePanel(panel, 1290f, 210f);       // 종이를 위로 올려 아래에 버튼 자리를 만들어요

            // 아래에 쌓인 종이
            for (int i = 3; i >= 1; i--)
            {
                float o = i * 5f;
                Sheet(panel, o, new Color(0.77f, 0.64f, 0.48f));
                Sheet(panel, o - 1.5f, new Color(0.93f - 0.03f * i, 0.86f - 0.035f * i, 0.73f - 0.04f * i));
            }

            under = MakeLeaf(panel, "Under");
            shadow = MakePaper(panel, "Shadow", LeafPaper.Part.Under);
            top = MakeLeaf(panel, "Top");
            shadow.curl = top.curl;
            under.root.SetActive(false);
            panel.Find("Close").SetAsLastSibling();

            prev = MakeButton("Prev", window.holder, "이전", buttonSprite, disabledSprite, new Vector2(270f, 132f));
            Anchor(prev.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(50f, 50f));
            prev.onClick.AddListener(() => Turn(-1));
            next = MakeButton("Next", window.holder, "다음", buttonSprite, disabledSprite, new Vector2(270f, 132f));
            Anchor(next.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-50f, 50f));
            next.onClick.AddListener(() => Turn(1));

            Button keep = MakeButton("Keep", panel, "사진으로 저장", pillSprite, null, new Vector2(330f, 100f));
            SetSliced(keep.GetComponent<Image>(), pillSprite, 2f);
            FontLook.Size(keep.GetComponentInChildren<Text>(), 35);
            Anchor(keep.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-10f, 118f));       // 종이 바깥, 오른쪽 위
            keep.onClick.AddListener(() => save.Open(date));

            RectTransform strip = NewRect("Dots", window.holder);
            strip.sizeDelta = new Vector2(400f, 84f);
            Anchor(strip, new Vector2(0.5f, 0f), new Vector2(0f, 74f));
            Image sb = strip.gameObject.AddComponent<Image>();
            SetSliced(sb, disabledSprite, 2.2f);
            sb.raycastTarget = false;
            dots = MakeText("Text", strip, 34, TextAnchor.MiddleCenter);
            Fill(dots.rectTransform);
            dots.rectTransform.offsetMin = new Vector2(24f, 8f);
            dots.rectTransform.offsetMax = new Vector2(-24f, 0f);
            FitText(dots, 18);
        }

        // 종이 자리: 나무 테두리 안쪽
        private static void Seat(RectTransform r)
        {
            Anchor(r, new Vector2(0f, 0f), new Vector2(50f, 58f));
            r.sizeDelta = new Vector2(PageWidth, PageHeight);
        }

        private static void Sheet(RectTransform panel, float offset, Color color)
        {
            RectTransform r = NewRect("Sheet", panel);
            Seat(r);
            r.anchoredPosition += new Vector2(offset, -offset);
            Image img = r.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static LeafPaper MakePaper(Transform parent, string name, LeafPaper.Part part)
        {
            RectTransform r = NewRect(name, parent);
            LeafPaper p = r.gameObject.AddComponent<LeafPaper>();
            Seat(r);
            p.part = part;
            p.raycastTarget = false;
            return p;
        }

        private Leaf MakeLeaf(RectTransform panel, string name)
        {
            Leaf leaf = new Leaf();
            RectTransform root = NewRect(name, panel);
            Seat(root);
            leaf.root = root.gameObject;
            leaf.fade = leaf.root.AddComponent<CanvasGroup>();
            leaf.fade.blocksRaycasts = false;

            // 앞면 → 앞면의 글 → 뒷면 → 뒷면에 비치는 글 순서로 그려야 겹침이 맞아요
            Part(leaf, root, MakePaper(root, "Front", LeafPaper.Part.Front));
            leaf.day = Words(leaf, root, "Day", 44, TextAnchor.MiddleCenter, 60f, 64f, 60f, false);
            RectTransform ir = NewRect("Icon", root);
            TopRow(ir, 150f, 160f, 0f);
            ir.anchorMin = ir.anchorMax = new Vector2(0.5f, 1f);        // 그림은 네모 칸에 넣어야 나눠 휘기 쉬워요
            ir.sizeDelta = new Vector2(160f, 160f);
            ir.anchoredPosition = new Vector2(0f, -230f);
            leaf.icon = ir.gameObject.AddComponent<Image>();
            leaf.icon.preserveAspect = true;
            leaf.icon.raycastTarget = false;
            Bind(leaf, root, leaf.icon, false);
            leaf.heading = Words(leaf, root, "Heading", 46, TextAnchor.MiddleCenter, 330f, 70f, 74f, false);
            leaf.body = Words(leaf, root, "Body", 38, TextAnchor.UpperLeft, 430f, 590f, 74f, false);
            leaf.author = Words(leaf, root, "Author", 34, TextAnchor.MiddleCenter, 1040f, 56f, 74f, false);

            leaf.decor = NewRect("Decor", root);
            Fill(leaf.decor);
            leaf.decor.gameObject.AddComponent<RectMask2D>();
            leaf.view = new DiaryPageView(art, MakeText, g =>
            {
                LeafBend bend = g.gameObject.AddComponent<LeafBend>();
                bend.curl = leaf.curl;
                bend.paper = root;
                bend.cells = g.name == "Paper" ? 40 : 10;
                leaf.decorParts.Add(g);
            });

            Part(leaf, root, MakePaper(root, "Back", LeafPaper.Part.Back));
            leaf.ghostHeading = Words(leaf, root, "GhostHeading", 46, TextAnchor.MiddleCenter, 330f, 70f, 74f, true);
            leaf.ghostBody = Words(leaf, root, "GhostBody", 38, TextAnchor.UpperLeft, 430f, 590f, 74f, true);
            FitText(leaf.ghostBody, 24);
            return leaf;
        }

        private static void Part(Leaf leaf, RectTransform root, LeafPaper paper)
        {
            Fill(paper.rectTransform);
            paper.curl = leaf.curl;
            leaf.parts.Add(paper);
        }

        private Text Words(Leaf leaf, RectTransform root, string name, int size, TextAnchor align, float topAt, float height, float side, bool ghost)
        {
            Text t = MakeText(name, root, size, align);
            t.supportRichText = false;
            TopRow(t.rectTransform, topAt, height, side);
            Bind(leaf, root, t, ghost);
            return t;
        }

        private static void Bind(Leaf leaf, RectTransform root, Graphic g, bool ghost)
        {
            LeafBend bend = g.gameObject.AddComponent<LeafBend>();      // 글자 높이를 맞추는 FontNudge보다 뒤에 붙어야 해요
            bend.curl = leaf.curl;
            bend.paper = root;
            bend.ghost = ghost;
            leaf.parts.Add(g);
        }
    }
}
