using System;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    /// <summary>튜토리얼 말풍선 하나에 담을 것</summary>
    public class TutorialView
    {
        public string text;
        public string progress;         // "3 / 12"
        public float top;               // 위에서부터 내려온 거리
        public float keep = 44f;        // 아래에 꼭 비워 둘 높이
        public bool dim;                // 주위를 어둡게 하고 다른 곳은 못 누르게
        public string next;             // 오른쪽 버튼 글자 (없으면 숨겨요)
        public string pass;             // 왼쪽 버튼 글자 (없으면 숨겨요)
        public string[] spots;          // 밝게 비출 화면 조각 (GardenUIBase.Spots의 이름)
        public Func<GardenPlots.Plot> plot;     // 테두리를 두를 밭
        public Func<Rect?> area;        // 테두리를 두를 화면 자리 (픽셀). 추억 나무 안내가 써요
        public bool through;            // 어둡게 하되, 뒤의 것을 누를 수 있게
        public bool plain;              // [건너뛰기] 없이
    }

    // 튜토리얼 화면. 무엇을 보여 줄지는 TutorialGuide가 정해요.
    //  - 이야기: 아래쪽 종이에 글을 보여 주고, 뒤로는 정원이 보여요.
    //  - 말풍선: 몽이 얼굴과 짧은 안내. 직접 해 보는 동안에는 말풍선 바깥을 그대로 누를 수 있어요.
    public class TutorialUI : GardenUIBase
    {
        [SerializeField] private Sprite face;

        public event Action Next, Pass, Skip;

        private RectTransform canvasRect, bubble, ring;
        private readonly RectTransform[] shades = new RectTransform[4];
        private GameObject blocker, story, skip;
        private Image blockerImage;
        private Text body, count, nextText, passText, storyText, storyCount, storyNext;
        private GameObject nextButton, passButton;
        private Image ringImage;
        private Texture2D ringTexture;
        private Sprite ringSprite;
        private TutorialView view;
        private Camera cam;

        private const float BodyTop = 126f, Side = Edge, StoryBottom = 80f;

        protected override int SortingOrder { get { return 50; } }

        private void OnDestroy()
        {
            if (ringSprite != null) Destroy(ringSprite);
            if (ringTexture != null) Destroy(ringTexture);
        }

        /// <summary>튜토리얼 말고 다른 화면 중에 남겨 둘 것만 보여 줘요</summary>
        public void ShowOnly(Func<GardenUIBase, bool> keep)
        {
            ShowSelf();         // 잔치처럼 화면을 비운 채로 이야기가 시작되기도 해요
            ShowOthersIf(keep);
        }

        public void Story(string text, string next, string progress)
        {
            Hide();
            storyText.text = text;
            storyNext.text = next;
            storyCount.text = progress;
            story.SetActive(true);
        }

        public void Say(TutorialView v)
        {
            Hide();
            view = v;
            count.text = v.progress;
            nextButton.SetActive(v.next != null);
            nextText.text = v.next;
            passButton.SetActive(v.pass != null);
            passText.text = v.pass;
            blocker.SetActive(v.dim);
            blockerImage.raycastTarget = !v.through;
            skip.SetActive(!v.plain);
            bubble.gameObject.SetActive(true);
            body.text = "";
            SetText(v.text);
            Place();
        }

        public void SetText(string text)
        {
            if (view == null || body.text == text) return;
            body.text = text;
            Resize();
        }

        public void Hide()
        {
            view = null;
            story.SetActive(false);
            bubble.gameObject.SetActive(false);
            blocker.SetActive(false);
            ring.gameObject.SetActive(false);
        }

        // 글 길이에 맞춰 말풍선 높이를 정하고, 아래에 비춰 줄 곳을 가리지 않게 놓아요
        private void Resize()
        {
            float width = Safe.rect.width - (Side + 50f) * 2f;
            float text = body.cachedTextGeneratorForLayout.GetPreferredHeight(body.text, body.GetGenerationSettings(new Vector2(width, 0f))) / body.pixelsPerUnit;
            float height = BodyTop + text + (view.next != null || view.pass != null ? 172f : 50f);
            float top = Mathf.Clamp(view.top, Edge, Mathf.Max(Edge, Safe.rect.height - height - view.keep));
            TopRow(bubble, top, height, Side);
        }

        private void LateUpdate()
        {
            if (view != null) Place();
        }

        // ---------- 비춰 주는 곳 ----------

        private void Place()
        {
            Rect r;
            bool on = view.area != null ? FindArea(out r) : view.spots != null && view.spots.Length > 0 ? FindSpots(out r) : FindPlot(out r);
            ring.gameObject.SetActive(on);
            if (on)
            {
                float beat = Accessibility.ReduceMotion ? 0f : 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.6f);
                ring.anchoredPosition = r.center;
                ring.sizeDelta = r.size + Vector2.one * (28f + 14f * beat);
                ringImage.color = new Color(1f, 1f, 1f, 1f - 0.3f * beat);
            }
            if (!view.dim) return;

            // 비춰 주는 곳만 빼고 어둡게 (네 조각으로 둘러싸요)
            Rect all = canvasRect.rect;
            if (!on) r = new Rect(all.xMin, all.yMin, 0f, 0f);
            Shade(0, all.xMin, all.yMin, all.xMax, r.yMin);
            Shade(1, all.xMin, r.yMax, all.xMax, all.yMax);
            Shade(2, all.xMin, r.yMin, r.xMin, r.yMax);
            Shade(3, r.xMax, r.yMin, all.xMax, r.yMax);
        }

        private void Shade(int i, float x0, float y0, float x1, float y1)
        {
            shades[i].sizeDelta = new Vector2(Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0));
            shades[i].anchoredPosition = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
        }

        private static readonly Vector3[] corners = new Vector3[4];

        private bool FindSpots(out Rect area)
        {
            area = new Rect();
            bool any = false;
            foreach (string name in view.spots)
            {
                RectTransform t;
                if (!Spots.TryGetValue(name, out t) || t == null || !t.gameObject.activeInHierarchy) continue;
                t.GetWorldCorners(corners);
                foreach (Vector3 c in corners) Grow(ref area, canvasRect.InverseTransformPoint(c), ref any);
            }
            // 화면 밖으로 나가지 않게
            Rect all = canvasRect.rect;
            area = Rect.MinMaxRect(Mathf.Max(area.xMin, all.xMin + 8f), Mathf.Max(area.yMin, all.yMin + 8f), Mathf.Min(area.xMax, all.xMax - 8f), Mathf.Min(area.yMax, all.yMax - 8f));
            return any;
        }

        private bool FindArea(out Rect area)
        {
            area = new Rect();
            Rect? px = view.area();
            if (!px.HasValue) return false;
            bool any = false;
            foreach (Vector2 c in new[] { px.Value.min, px.Value.max })
            {
                Vector2 local;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, c, null, out local)) return false;
                Grow(ref area, local, ref any);
            }
            Rect all = canvasRect.rect;
            area = Rect.MinMaxRect(Mathf.Max(area.xMin, all.xMin + 24f), Mathf.Max(area.yMin, all.yMin + 24f), Mathf.Min(area.xMax, all.xMax - 24f), Mathf.Min(area.yMax, all.yMax - 24f));
            return true;
        }

        private bool FindPlot(out Rect area)
        {
            area = new Rect();
            GardenPlots.Plot p = view.plot != null ? view.plot() : null;
            if (p == null) return false;
            if (cam == null) cam = Camera.main;
            bool any = false;
            Vector3 c = GardenPlots.CellCenter(p.cell);
            for (int i = 0; i < 4; i++)
            {
                Vector3 s = cam.WorldToScreenPoint(c + new Vector3(i % 2 - 0.5f, 0.1f, i / 2 - 0.5f));
                Vector2 local;
                if (s.z <= 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, s, null, out local)) return false;
                Grow(ref area, local, ref any);
            }
            return true;
        }

        private static void Grow(ref Rect r, Vector2 p, ref bool any)
        {
            r = any ? Rect.MinMaxRect(Mathf.Min(r.xMin, p.x), Mathf.Min(r.yMin, p.y), Mathf.Max(r.xMax, p.x), Mathf.Max(r.yMax, p.y)) : new Rect(p, Vector2.zero);
            any = true;
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            canvasRect = canvas;

            // 다른 곳을 누르지 못하게 덮는 막과 어두운 조각 (막은 보이지 않아요)
            RectTransform cover = NewRect("Blocker", canvas);
            cover.SetAsFirstSibling();
            Fill(cover);
            blockerImage = cover.gameObject.AddComponent<Image>();
            blockerImage.color = Color.clear;
            blocker = cover.gameObject;
            for (int i = 0; i < shades.Length; i++)
            {
                shades[i] = NewRect("Shade_" + i, cover);
                Image dark = shades[i].gameObject.AddComponent<Image>();
                dark.color = new Color(0.10f, 0.09f, 0.05f, 0.5f);
                dark.raycastTarget = false;
            }

            ring = NewRect("Ring", canvas);
            ring.SetSiblingIndex(1);
            ringImage = ring.gameObject.AddComponent<Image>();
            ringImage.sprite = MakeRing();
            ringImage.type = Image.Type.Sliced;
            ringImage.fillCenter = false;
            ringImage.raycastTarget = false;

            BuildBubble();
            BuildStory();
            Hide();
        }

        private void BuildBubble()
        {
            bubble = NewRect("Bubble", Safe);
            SetSliced(bubble.gameObject.AddComponent<Image>(), disabledSprite, 1.6f);

            Image icon = NewRect("Face", bubble).gameObject.AddComponent<Image>();
            icon.sprite = face;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.rectTransform.sizeDelta = new Vector2(92f, 92f);
            Anchor(icon.rectTransform, new Vector2(0f, 1f), new Vector2(38f, -24f));

            Text name = MakeText("Name", bubble, 38, TextAnchor.MiddleLeft);
            name.text = "몽이";
            TopRow(name.rectTransform, 40f, 60f, 0f);
            name.rectTransform.offsetMin = new Vector2(146f, name.rectTransform.offsetMin.y);
            count = MakeText("Count", bubble, 30, TextAnchor.MiddleLeft);
            count.color = TextSoft;
            TopRow(count.rectTransform, 42f, 60f, 0f);
            count.rectTransform.offsetMin = new Vector2(246f, count.rectTransform.offsetMin.y);
            skip = MakeSkip(bubble, new Vector2(-32f, -32f));

            body = MakeText("Body", bubble, 40, TextAnchor.UpperLeft);
            FontLook.Lines(body, 1.12f);
            Fill(body.rectTransform);
            body.rectTransform.offsetMin = new Vector2(50f, 0f);
            body.rectTransform.offsetMax = new Vector2(-50f, -BodyTop);

            Button p = MakeButton("Pass", bubble, " ", pillSprite, null, new Vector2(300f, 112f));
            Anchor(p.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(44f, 36f));
            passText = p.GetComponentInChildren<Text>();
            FontLook.Size(passText, 38);
            p.onClick.AddListener(() => { if (Pass != null) Pass(); });
            passButton = p.gameObject;

            Button n = MakeButton("Next", bubble, " ", buttonSprite, null, new Vector2(380f, 112f));
            Anchor(n.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-44f, 36f));
            nextText = n.GetComponentInChildren<Text>();
            FontLook.Size(nextText, 40);
            n.onClick.AddListener(() => { if (Next != null) Next(); });
            nextButton = n.gameObject;
        }

        private void BuildStory()
        {
            RectTransform root = NewRect("Story", Safe);
            Fill(root);
            story = root.gameObject;
            RectTransform touch = NewRect("Cover", root);
            Fill(touch);
            touch.gameObject.AddComponent<Image>().color = Color.clear;     // 뒤의 정원은 누르지 못하게
            MakeSkip(root, new Vector2(-Edge, -52f));

            RectTransform paper = MakePanel("Paper", 690f);
            paper.SetParent(root, false);
            SizePanel(paper, 690f, StoryBottom);
            storyText = MakeText("Text", paper, 42, TextAnchor.MiddleCenter);
            FontLook.Lines(storyText, 1.12f);
            TopRow(storyText.rectTransform, PanelTop, 405f, 70f);
            FitText(storyText, 30);

            storyCount = MakeText("Count", paper, 30, TextAnchor.MiddleLeft);
            storyCount.color = TextSoft;
            Row(storyCount.rectTransform, 86f, 60f, 90f);
            Button n = MakeButton("Next", paper, " ", buttonSprite, null, new Vector2(380f, 122f));
            Anchor(n.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 58f));
            storyNext = n.GetComponentInChildren<Text>();
            n.onClick.AddListener(() => { if (Next != null) Next(); });
        }

        private GameObject MakeSkip(RectTransform parent, Vector2 offset)
        {
            Button b = MakeButton("Skip", parent, "건너뛰기", pillSprite, null, new Vector2(214f, 80f));
            SetSliced(b.GetComponent<Image>(), pillSprite, 2.6f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(1f, 1f), offset);
            FontLook.Size(b.GetComponentInChildren<Text>(), 32);
            b.onClick.AddListener(() => { if (Skip != null) Skip(); });
            return b.gameObject;
        }

        // 모서리가 둥근 따뜻한 빛 테두리
        private Sprite MakeRing()
        {
            const int size = 96;
            const float half = size * 0.5f, inset = 14f, radius = 26f;
            ringTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            ringTexture.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - inset - radius), qy = Mathf.Abs(y + 0.5f - half) - (half - inset - radius);
                    float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float line = Mathf.Clamp01(4.5f - Mathf.Abs(d)), glow = 0.45f * Mathf.Clamp01(1f - Mathf.Abs(d) / 13f);
                    float a = Mathf.Max(line, glow);
                    px[y * size + x] = new Color(1f, Mathf.Lerp(0.80f, 0.95f, line), Mathf.Lerp(0.35f, 0.66f, line), a);
                }
            ringTexture.SetPixels32(px);
            ringTexture.Apply(false, true);
            ringSprite = Sprite.Create(ringTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * 44f);
            return ringSprite;
        }
    }
}
