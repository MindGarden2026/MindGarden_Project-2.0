using System;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 정원 소식 화면 셋 (소식은 NewsBoard가 받아 와요)
    //  - 목록: 시작 화면과 설정에서 열어요. 우편함의 [정원 소식]은 GuestbookUI가 같은 칸(Draw)을 그려요.
    //  - 읽기: 목록에서 고른 소식 하나. 앱보다 높은 버전의 업데이트면 [스토어 열기]가 보여요.
    //  - 중요한 소식 창: 관리자가 창으로 띄우기로 한 것만, 정원이 조용할 때 한 번 보여 줘요.
    public class NewsUI : ListWindowUI
    {
        [SerializeField] private HomeController home;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private Sprite updateSprite, restSprite, infoSprite;

        private const string Store = "https://play.google.com/store/apps/details?id=com.mindgarden2026.mindgarden";
        private const float Height = 1500f, CardHeight = 218f, Quiet = 1.2f, NoticeText = 560f, NoticeButton = 226f;

        private static Sprite dot;

        private class Sheet
        {
            public Window w;
            public Image picture, tag;
            public Text kind, day, title, body;
            public ScrollRect scroll;
        }

        private Window window;
        private Sheet reader, notice;
        private RectTransform paper;
        private Button store;
        private Action back;
        private float quiet;

        // 시작 화면(55)보다 위, 구글 로그인 창(58)보다 아래
        protected override int SortingOrder { get { return 57; } }

        private void OnEnable() { NewsBoard.Changed += OnChanged; }
        private void OnDisable() { NewsBoard.Changed -= OnChanged; }

        private void OnChanged()
        {
            if (window == null || !window.root.activeSelf) return;
            Redraw();
            NewsBoard.MarkSeen();
        }

        // ---------- 목록 ----------

        public void OpenList()
        {
            Redraw();
            page.anchoredPosition = Vector2.zero;
            ShowWindow(window);
            NewsBoard.MarkSeen();
        }

        protected override void Redraw()
        {
            BeginPage();
            if (NewsBoard.Items.Count == 0) Message(Nothing);
            else
            {
                y = Draw(page, 0f, n =>
                {
                    window.root.SetActive(false);
                    Read(n, () => { Redraw(); ShowWindow(window); });
                });
            }
            EndPage();
        }

        /// <summary>소식이 하나도 없을 때의 글</summary>
        public static string Nothing { get { return NewsBoard.Failed ? "인터넷에 연결되면 소식이 보여요." : "아직 소식이 없어요."; } }

        /// <summary>소식 칸들을 to에 그리고, 끝난 자리를 돌려줘요</summary>
        public float Draw(RectTransform to, float top, Action<NewsItem> pick)
        {
            foreach (NewsItem n in NewsBoard.Items)
            {
                NewsItem item = n;
                Button card = MakeButton("News", to, null, disabledSprite, null, new Vector2(100f, CardHeight));
                SetSliced(card.GetComponent<Image>(), disabledSprite, 1.8f);
                RectTransform r = card.GetComponent<RectTransform>();
                TopRow(r, top, CardHeight, 0f);
                card.onClick.AddListener(() => pick(item));
                Part(r, PictureOf(n), 132f, new Vector2(0f, 0.5f), new Vector2(28f, 3f));

                Text kind;
                Image tag = MakeTag(r, out kind);
                Anchor(tag.rectTransform, new Vector2(0f, 1f), new Vector2(182f, -26f));
                PaintTag(tag, kind, n);
                Line(r, DayOf(n.from), 29, 26f, 49f, 348f, 90f, TextAnchor.MiddleLeft).color = TextSoft;
                Line(r, n.title, 38, 84f, 58f, 184f, 46f, TextAnchor.MiddleLeft).supportRichText = false;
                string first = n.FirstLine;
                Text more = Line(r, first.Length > 30 ? first.Substring(0, 29) + "…" : first, 30, 142f, 46f, 184f, 46f, TextAnchor.MiddleLeft);
                more.color = TextSoft;
                more.supportRichText = false;
                if (!NewsBoard.IsRead(n)) Dot(r, new Vector2(-38f, -38f));
                top += CardHeight + Gap;
            }
            return top;
        }

        // ---------- 읽기 ----------

        /// <summary>소식 하나를 읽어요. [목록]을 누르면 toList를 불러요</summary>
        public void Read(NewsItem n, Action toList)
        {
            back = toList;
            ShowWindow(reader.w);
            bool go = n.NeedsUpdate;
            store.gameObject.SetActive(go);
            float bottom = go ? 214f : 70f;
            TopRow(paper, 580f, Height - 580f - bottom, 62f);
            TopRow(reader.scroll.viewport, 24f, Height - 580f - bottom - 48f, 46f);
            Write(reader, n);
            reader.day.text = DayOf(n.from);
            reader.body.alignment = TextAnchor.UpperLeft;
            NewsBoard.MarkRead(n);
        }

        private void Write(Sheet s, NewsItem n)
        {
            s.picture.sprite = PictureOf(n);
            PaintTag(s.tag, s.kind, n);
            s.title.text = n.title;
            s.body.text = n.body;
            float h = s.body.preferredHeight + 12f;
            TopRow(s.body.rectTransform, 0f, h, 4f);
            s.scroll.content.sizeDelta = new Vector2(0f, h);
            s.scroll.content.anchoredPosition = Vector2.zero;
            s.scroll.velocity = Vector2.zero;
        }

        // ---------- 중요한 소식 ----------

        protected override void Update()
        {
            base.Update();
            if (NewsBoard.Items.Count == 0) return;
            bool calm = !Hidden && !TitleUI.Showing && !LoadingScreen.Covering && !TutorialState.Running && !TutorialState.Due && !AnyWindowOpen
                && !home.Inside && !home.IsMoving && !editor.IsBusy && !mover.Busy && !mover.InputLocked && !VisitController.Active && !MeadowController.Active;
            quiet = calm ? quiet + Time.unscaledDeltaTime : 0f;
            if (quiet < Quiet) return;
            quiet = 0f;
            NewsItem n = NewsBoard.Urgent(RestMode.On);
            if (n != null) Announce(n);
        }

        private void Announce(NewsItem n)
        {
            ShowWindow(notice.w);
            Write(notice, n);
            float text = notice.scroll.content.sizeDelta.y;
            // 짧은 글은 가운데에, 긴 글은 창을 키우고 왼쪽에 맞춰요. 그래도 길면 넘겨서 읽어요
            notice.body.alignment = text < 330f ? TextAnchor.UpperCenter : TextAnchor.UpperLeft;
            float height = Mathf.Clamp(NoticeText + text + NoticeButton, 1010f, Height);
            Row(notice.w.panel, 30f, height, 30f);
            TopRow(notice.scroll.viewport, NoticeText, height - NoticeText - NoticeButton, 76f);
            ShowWindow(notice.w);           // 창의 높이가 바뀌어서 화면에 다시 맞춰요
            NewsBoard.MarkTold(n);
        }

        // ---------- 도구 ----------

        private Sprite PictureOf(NewsItem n) { return n.kind == "update" ? updateSprite : n.IsRest ? restSprite : infoSprite; }

        private Image MakeTag(RectTransform parent, out Text label)
        {
            Image tag = NewRect("Tag", parent).gameObject.AddComponent<Image>();
            tag.raycastTarget = false;
            tag.rectTransform.sizeDelta = new Vector2(150f, 54f);
            label = MakeText("Label", tag.transform, 29, TextAnchor.MiddleCenter);
            Fill(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(8f, 5f);
            label.rectTransform.offsetMax = new Vector2(-8f, 0f);
            FitText(label, 20);
            return tag;
        }

        private void PaintTag(Image tag, Text label, NewsItem n)
        {
            SetSliced(tag, n.kind == "update" ? buttonSprite : n.IsRest ? pillSprite : disabledSprite, 3.6f);
            label.text = n.kind == "update" ? "업데이트" : n.IsRest ? "점검" : "안내";
        }

        private static Image Part(RectTransform parent, Sprite sprite, float size, Vector2 corner, Vector2 offset)
        {
            Image img = NewRect("Picture", parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            Anchor(img.rectTransform, corner, offset);
            return img;
        }

        /// <summary>아직 읽지 않았다는 작은 점 (오른쪽 위에서부터)</summary>
        public static GameObject Dot(RectTransform parent, Vector2 offset)
        {
            Image img = Part(parent, Round, 24f, Vector2.one, offset);
            img.color = new Color(0.88f, 0.41f, 0.33f);
            return img.gameObject;
        }

        private static Sprite Round
        {
            get
            {
                if (dot != null) return dot;
                const int n = 48;
                Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                Color32[] c = new Color32[n * n];
                for (int i = 0; i < c.Length; i++)
                {
                    float x = i % n - (n - 1) * 0.5f, v = i / n - (n - 1) * 0.5f;
                    c[i] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(n * 0.5f - Mathf.Sqrt(x * x + v * v))));
                }
                t.SetPixels32(c);
                t.Apply(false, true);
                dot = Sprite.Create(t, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f));
                dot.hideFlags = HideFlags.HideAndDontSave;
                return dot;
            }
        }

        private static string DayOf(long unix)
        {
            DateTime day = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime.Date;
            int ago = (DateTime.Now.Date - day).Days;
            return ago <= 0 ? "오늘" : ago == 1 ? "어제" : day.Month + "월 " + day.Day + "일";
        }

        // ---------- 화면 만들기 ----------

        private Sheet MakeSheet(RectTransform canvas, float height, float pictureTop, float tagTop, float titleTop)
        {
            Sheet s = new Sheet();
            s.w = MakeWindow(canvas, "정원 소식", height, () => s.w.root.SetActive(false));
            s.picture = Part(s.w.panel, null, 190f, new Vector2(0.5f, 1f), new Vector2(0f, -pictureTop));
            s.tag = MakeTag(s.w.panel, out s.kind);
            Anchor(s.tag.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -tagTop));
            s.title = MakeText("NewsTitle", s.w.panel, 46, TextAnchor.MiddleCenter);
            TopRow(s.title.rectTransform, titleTop, 66f, 60f);
            FitText(s.title, 30);
            s.title.supportRichText = false;
            return s;
        }

        private void MakeBody(Sheet s, RectTransform parent, int size)
        {
            s.scroll = MakeItemList(parent, 24f, 300f);
            s.scroll.horizontal = false;
            s.scroll.vertical = true;
            s.scroll.scrollSensitivity = 40f;
            RectTransform r = NewRect("Content", s.scroll.viewport);
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = Vector2.zero;
            s.scroll.content = r;
            s.body = MakeText("Body", r, size, TextAnchor.UpperLeft);
            s.body.supportRichText = false;
            FontLook.Lines(s.body, 1.25f);
            TopRow(s.body.rectTransform, 0f, 300f, 4f);
        }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "정원 소식", Height, () => window.root.SetActive(false));
            MakeScroll(window.panel, 70f, Height - PanelTop - 115f - 70f);

            reader = MakeSheet(canvas, Height, 205f, 410f, 486f);
            reader.tag.rectTransform.anchoredPosition += new Vector2(-85f, 0f);
            reader.day = MakeText("Day", reader.w.panel, 30, TextAnchor.MiddleLeft);
            reader.day.color = TextSoft;
            reader.day.rectTransform.sizeDelta = new Vector2(200f, 49f);
            Anchor(reader.day.rectTransform, new Vector2(0.5f, 1f), new Vector2(104f, -410f));
            paper = NewRect("Paper", reader.w.panel);
            SetSliced(paper.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            TopRow(paper, 580f, 620f, 62f);
            MakeBody(reader, paper, 36);
            Button list = MakeButton("ToList", reader.w.panel, "목록", disabledSprite, null, new Vector2(156f, 92f));
            SetSliced(list.GetComponent<Image>(), disabledSprite, 2.4f);
            FontLook.Size(list.GetComponentInChildren<Text>(), 36);
            Anchor(list.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(62f, -93f));
            list.onClick.AddListener(() =>
            {
                reader.w.root.SetActive(false);
                if (back != null) back();
            });
            store = MakeButton("Store", reader.w.panel, "스토어 열기", buttonSprite, null, new Vector2(600f, 128f));
            Anchor(store.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 62f));
            store.onClick.AddListener(() => Application.OpenURL(Store));

            notice = MakeSheet(canvas, 1010f, 190f, 394f, 470f);
            MakeBody(notice, notice.w.panel, 37);
            TopRow(notice.scroll.viewport, NoticeText, 200f, 76f);         // 글의 높이를 재기 전에 너비를 맞춰 둬요
            Button ok = MakeButton("Ok", notice.w.panel, "알겠어요", buttonSprite, null, new Vector2(520f, 128f));
            Anchor(ok.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 62f));
            ok.onClick.AddListener(() => notice.w.root.SetActive(false));
        }
    }
}
