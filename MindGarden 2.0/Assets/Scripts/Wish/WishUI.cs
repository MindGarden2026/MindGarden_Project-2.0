using System;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 몽이의 부탁 창과, 몽이 머리 위에 뜨는 클로버 말풍선
    //  - 새 부탁이 왔거나 다 들어준 부탁이 있으면 클로버가 살랑거려요. 하는 중이면 작게 떠 있어요. 다 들어주면 사라져요.
    //  - 맨 위 칸에서 꿈 수첩을 펼쳐요 (DreamUI).
    //  - 정원에서만 보여요. 몽이가 말하는 중이거나 창이 열려 있으면 비켜 줘요. [쉬어 가기]를 켜면 뜨지 않아요.
    public class WishUI : ListWindowUI
    {
        [SerializeField] private MongiWishes wishes;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private MongiTalkUI talk;
        [SerializeField] private HomeController home;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private AvatarUI avatar;
        [SerializeField] private PhotoUI photo;
        [SerializeField] private BreatheUI breathe;
        [SerializeField] private ComfortCardUI cards;
        [SerializeField] private FriendsUI friends;
        [SerializeField] private SeedShopUI shop;
        [SerializeField] private RareSeedUI rare;
        [SerializeField] private DreamUI dreams;
        [SerializeField] private DreamStory dreamStory;
        [SerializeField] private Sprite noteSprite, fishSprite;
        [SerializeField] private FishBookUI fishBook;
        [SerializeField] private Sprite bubbleSprite, mongiSprite, sunSprite;
        [SerializeField] private Sprite[] icons = new Sprite[0];

        /// <summary>icons의 순서 (WishBook의 icon)</summary>
        public static readonly string[] IconNames = { "Cloud", "Clover", "Flower", "Heart", "Leaf", "Letter", "Moon", "Rainbow", "Star", "Sun", "Tea", "Umbrella", "Hud_Avatar", "Hud_Basket", "Hud_Breathe", "Hud_Cards", "Hud_Decor", "Hud_Drop", "Hud_Friends", "Hud_Garden", "Hud_Pets", "Hud_Photo", "Hud_Walk" };

        private const float Height = 1500f, Size = 168f;
        private const string Hello = "오늘 해 보면 좋을 일이에요.\n안 해도 괜찮아요. 천천히요!";
        private static readonly string[] Thanks =
        {
            "고마워요! 덕분에 참 좋은 날이에요.", "와, 정말 들어주셨네요! 기뻐요.", "제 마음이 폭신폭신해졌어요.",
            "다음엔 제가 도와드릴게요!", "오래오래 기억할게요.", "역시 같이 하니까 좋아요.",
        };
        private static readonly Color Green = new Color(0.31f, 0.45f, 0.14f);

        private Window window;
        private Text say;
        private RectTransform canvasRect, bubble, picture;
        private Camera cam;
        private float shown, look;
        private bool alert, any;
        private PlantData gift;     // 창을 닫으면 보여 줄 특별한 씨앗

        protected override int SortingOrder { get { return 12; } }

        private void OnEnable() { wishes.Changed += OnChanged; }
        private void OnDisable() { wishes.Changed -= OnChanged; }
        private void Start() { cam = Camera.main; }
        private void OnChanged() { if (window != null && window.root.activeSelf) Redraw(); }

        public void Open()
        {
            say.text = Hello;
            Redraw();
            page.anchoredPosition = Vector2.zero;
            ShowWindow(window);
            wishes.Seen();
        }

        private void Close()
        {
            window.root.SetActive(false);
            if (gift == null) return;
            rare.OpenGift(gift, mongi.Body.center);
            gift = null;
        }

        // ---------- 창 ----------

        protected override void Redraw()
        {
            BeginPage();
            if (MongiDreams.Waiting || MongiDreams.Found) DreamCard();
            if (FishLog.Any) FishCard();
            foreach (WishSave w in wishes.Today)
            {
                WishInfo i = WishBook.Find(w.id);
                if (i == null) continue;
                if (w.done) DoneCard(i);
                else WishCard(w, i);
            }
            if (wishes.CanAsk)
            {
                RectTransform c = Card(236f);
                Line(c, "오늘 부탁을 모두 들어줬어요!", 38, 26f, 58f, 40f, 40f, TextAnchor.MiddleCenter);
                Line(c, "더 하고 싶으면 하나 더 부탁해도 될까요?", 31, 82f, 48f, 40f, 40f, TextAnchor.MiddleCenter).color = TextSoft;
                Small(c, "하나 더 들어 볼래요", new Vector2(400f, 88f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), buttonSprite).onClick.AddListener(wishes.AskMore);
            }
            else if (!wishes.AnyLeft) Message("오늘 부탁은 모두 끝났어요.\n내일 또 만나요!");
            Text t = MakeText("Tomorrow", page, 30, TextAnchor.MiddleCenter);
            t.color = TextSoft;
            t.text = wishes.AnyLeft ? "내일이면 새로운 부탁이 생겨요" : "";
            TopRow(t.rectTransform, y + 4f, 50f, 20f);
            y += 60f;
            EndPage();
        }

        // 꿈 수첩: 처음에는 몽이가 찾아낸 이야기로, 그다음부터는 수첩을 펼쳐요
        private void DreamCard()
        {
            bool found = MongiDreams.Found;
            RectTransform c = Card(178f);
            Pic(c, noteSprite, 136f, new Vector2(0f, 0.5f), new Vector2(36f, 3f));
            Line(c, found ? "꿈 수첩" : "몽이가 무언가 찾았대요!", 39, 32f, 58f, 196f, 300f, TextAnchor.MiddleLeft);
            Line(c, found ? "하나씩, 천천히 이뤄요" : "땅속에서 나왔어요", 31, 92f, 50f, 196f, 300f, TextAnchor.MiddleLeft).color = TextSoft;
            Small(c, found ? "펼쳐 보기" : "보러 가기", new Vector2(250f, 96f), new Vector2(1f, 0.5f), new Vector2(-28f, 3f), buttonSprite).onClick.AddListener(() =>
            {
                Close();
                if (MongiDreams.Found) dreams.Open(); else dreamStory.PlayFound();
            });
        }

        // 낚시 수첩: 바다에서 한 마리라도 만난 뒤부터 보여요
        private void FishCard()
        {
            RectTransform c = Card(156f);
            Pic(c, fishSprite, 112f, new Vector2(0f, 0.5f), new Vector2(48f, 3f));
            Line(c, "낚시 수첩", 39, 22f, 58f, 196f, 300f, TextAnchor.MiddleLeft);
            Line(c, "바다에서 만난 친구들", 31, 82f, 50f, 196f, 300f, TextAnchor.MiddleLeft).color = TextSoft;
            Small(c, "펼쳐 보기", new Vector2(250f, 96f), new Vector2(1f, 0.5f), new Vector2(-28f, 3f), buttonSprite).onClick.AddListener(() => { Close(); fishBook.Open(); });
        }

        private void DoneCard(WishInfo i)
        {
            RectTransform c = Card(132f);
            Icon(c, i, 92f, new Vector2(48f, 3f)).color = new Color(1f, 1f, 1f, 0.75f);
            Line(c, i.title, 34, 18f, 54f, 172f, 40f, TextAnchor.MiddleLeft).color = TextSoft;
            Line(c, "들어줬어요. 고마워요!", 30, 70f, 46f, 172f, 40f, TextAnchor.MiddleLeft).color = Green;
        }

        private void WishCard(WishSave w, WishInfo i)
        {
            bool give = i.group == WishGroup.Give, ready = give ? wishes.Have(i) >= i.count : MongiWishes.IsReady(w);
            RectTransform c = Card(316f);
            Icon(c, i, 150f, new Vector2(36f, 52f));
            Line(c, i.title, 39, 20f, 60f, 216f, 34f, TextAnchor.MiddleLeft);
            Line(c, i.says[Mathf.Clamp(w.say, 0, i.says.Length - 1)], 31, 80f, 50f, 216f, 34f, TextAnchor.MiddleLeft).color = TextSoft;
            string state = give ? (wishes.Have(i) > 0 ? i.state + " " + wishes.Have(i) + "개 있어요" : "아직 바구니에 없어요")
                : ready ? "다 들어주셨어요!" : i.count > 1 && !i.IsTime && w.count > 0 ? "지금까지 " + w.count + "번 했어요" : i.state;
            Line(c, state, 31, 132f, 50f, 216f, 190f, TextAnchor.MiddleLeft).color = Green;
            Image sun = Pic(c, sunSprite, 50f, new Vector2(1f, 1f), new Vector2(-112f, -132f));
            sun.name = "Sun";
            Line(c, "+" + i.sun, 34, 132f, 50f, 0f, 36f, TextAnchor.MiddleRight);

            if (ready)
            {
                Bottom(c, give ? "나눠 주기" : "햇살 받기", 318f, -28f, buttonSprite, () => Take(w));
                if (give) Bottom(c, "다른 부탁", 262f, -360f, disabledSprite, () => wishes.Swap(w));
                return;
            }
            string go = Go(i.act);
            if (go != null) Bottom(c, go, 318f, -28f, buttonSprite, () => Act(i.act));
            Bottom(c, "다른 부탁", 262f, go != null ? -360f : -28f, disabledSprite, () => wishes.Swap(w));
            if (go == null && !give && i.count > 1) Bar(c, Mathf.Clamp01(w.count / (float)i.count));
        }

        private void Bar(RectTransform c, float k)
        {
            RectTransform back = NewRect("Bar", c);
            back.sizeDelta = new Vector2(470f, 44f);
            Anchor(back, Vector2.zero, new Vector2(40f, 48f));
            SetSliced(back.gameObject.AddComponent<Image>(), disabledSprite, 4.6f);
            if (k <= 0f) return;
            RectTransform fill = NewRect("Fill", back);
            fill.sizeDelta = new Vector2(Mathf.Max(56f, 470f * k), 44f);
            Anchor(fill, new Vector2(0f, 0.5f), Vector2.zero);
            SetSliced(fill.gameObject.AddComponent<Image>(), buttonSprite, 4.6f);
        }

        private void Bottom(RectTransform c, string text, float width, float x, Sprite sprite, UnityEngine.Events.UnityAction act)
        {
            Small(c, text, new Vector2(width, 90f), new Vector2(1f, 0f), new Vector2(x, 28f), sprite).onClick.AddListener(act);
        }

        private Image Icon(RectTransform c, WishInfo i, float size, Vector2 at)
        {
            Sprite s = null;
            if (i.icon.StartsWith("item:", StringComparison.Ordinal))
            {
                PlantData p = plants.TypeOfItem(i.Item);
                if (p != null) s = p.GetHarvestSprite();
            }
            else
            {
                int k = Array.IndexOf(IconNames, i.icon);
                if (k >= 0 && k < icons.Length) s = icons[k];
            }
            return Pic(c, s, size, new Vector2(0f, 0.5f), at);
        }

        private static Image Pic(RectTransform c, Sprite s, float size, Vector2 corner, Vector2 at)
        {
            Image img = NewRect("Icon", c).gameObject.AddComponent<Image>();
            img.sprite = s;
            img.enabled = s != null;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            Anchor(img.rectTransform, corner, at);
            return img;
        }

        private void Take(WishSave w)
        {
            PlantData seed;
            if (!wishes.Finish(w, out seed)) return;
            if (seed != null)
            {
                gift = seed;
                say.text = "늘 부탁을 들어줘서 고마워요!\n아껴 둔 씨앗을 드리고 싶어요.";
            }
            else say.text = Thanks[UnityEngine.Random.Range(0, Thanks.Length)];
        }

        private static string Go(WishAct act)
        {
            switch (act)
            {
                case WishAct.Walk: return "산책 가기";
                case WishAct.Dress: return "꾸미러 가기";
                case WishAct.Photo: return "사진 찍기";
                case WishAct.Breathe: return "숨 고르기";
                case WishAct.Card: return "카드 펼치기";
                case WishAct.Friends: return "친구 보기";
                case WishAct.Shop: return "씨앗 가게";
                default: return null;
            }
        }

        private void Act(WishAct act)
        {
            Close();
            switch (act)
            {
                case WishAct.Walk: MeadowController.Instance.AskGo(); break;
                case WishAct.Dress: avatar.Open(); break;
                case WishAct.Photo: photo.Open(); break;
                case WishAct.Breathe: breathe.Open(); break;
                case WishAct.Card: cards.Open(); break;
                case WishAct.Friends: friends.Open(); break;
                case WishAct.Shop: shop.Open(); break;
            }
        }

        // ---------- 클로버 말풍선 ----------

        private void LateUpdate()
        {
            look -= Time.unscaledDeltaTime;
            if (look <= 0f)
            {
                look = 0.25f;
                alert = wishes.Fresh || wishes.AnyReady || MongiDreams.Waiting;
                any = alert || wishes.AnyLeft;
            }
            bool want = cam != null && wishes.CanTalk && !RestMode.On && any && !AnyWindowOpen && !Hidden && !talk.Talking
                && !TitleUI.Showing && !MeadowController.Active && !VisitController.Active && !home.Inside && !home.IsMoving && !editor.IsBusy;
            Vector2 at = Vector2.zero;
            if (want)
            {
                Bounds b = mongi.Body;
                Vector3 s = cam.WorldToScreenPoint(new Vector3(b.center.x, b.max.y + 0.03f, b.center.z));
                want = s.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, s, null, out at);
                Rect r = canvasRect.rect;
                want = want && at.x > r.xMin + 40f && at.x < r.xMax - 40f && at.y > r.yMin + 240f && at.y < r.yMax - Size;
            }
            shown = Mathf.MoveTowards(shown, want ? 1f : 0f, Time.unscaledDeltaTime * (want ? 3f : 8f));
            if (bubble.gameObject.activeSelf != shown > 0f) bubble.gameObject.SetActive(shown > 0f);
            if (shown <= 0f) return;
            if (want) bubble.anchoredPosition = at;
            float bob = 0f, beat = 0f;
            if (!Accessibility.ReduceMotion)
            {
                float t = Time.unscaledTime;
                bob = Mathf.Sin(t * 2.2f) * (alert ? 8f : 3f);
                float k = Mathf.Repeat(t, 2.8f);
                if (alert && k < 0.6f) beat = Mathf.Abs(Mathf.Sin(k / 0.6f * Mathf.PI * 2f)) * 0.1f;
            }
            float size = (Mathf.SmoothStep(0f, 1f, shown) + Mathf.Sin(shown * Mathf.PI) * 0.12f) * (alert ? 1f + beat : 0.74f);
            picture.localScale = new Vector3(size, size, 1f);
            picture.anchoredPosition = new Vector2(0f, bob);
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            // 말풍선은 정원 단추들보다 아래에 그려요
            GameObject under = new GameObject("WishBubble", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            under.transform.SetParent(transform, false);
            Canvas u = under.GetComponent<Canvas>();
            u.renderMode = RenderMode.ScreenSpaceOverlay;
            u.sortingOrder = -1;
            CanvasScaler scaler = under.GetComponent<CanvasScaler>(), mine = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = mine.uiScaleMode;
            scaler.referenceResolution = mine.referenceResolution;
            scaler.screenMatchMode = mine.screenMatchMode;
            canvasRect = under.GetComponent<RectTransform>();
            Button b = MakeButton("Clover", canvasRect, null, null, null, new Vector2(Size, Size));
            b.GetComponent<Image>().color = Color.clear;
            b.transition = Selectable.Transition.None;
            bubble = b.GetComponent<RectTransform>();
            bubble.anchorMin = bubble.anchorMax = new Vector2(0.5f, 0.5f);
            bubble.pivot = new Vector2(0.5f, 0f);
            b.onClick.AddListener(Open);
            picture = NewRect("Picture", bubble);
            picture.anchorMin = picture.anchorMax = picture.pivot = new Vector2(0.5f, 0f);
            picture.sizeDelta = new Vector2(Size, Size);
            Image img = picture.gameObject.AddComponent<Image>();
            img.sprite = bubbleSprite;
            img.raycastTarget = false;
            bubble.gameObject.SetActive(false);

            window = MakeWindow(canvas, "몽이의 부탁", Height, Close);
            Pic(window.panel, mongiSprite, 140f, new Vector2(0f, 1f), new Vector2(64f, -198f)).name = "Mongi";
            RectTransform box = NewRect("Say", window.panel);
            TopRow(box, 204f, 128f, 0f);
            box.offsetMin = new Vector2(222f, box.offsetMin.y);
            box.offsetMax = new Vector2(-62f, box.offsetMax.y);
            SetSliced(box.gameObject.AddComponent<Image>(), disabledSprite, 2f);
            say = MakeText("Text", box, 34, TextAnchor.MiddleLeft);
            Fill(say.rectTransform);
            say.rectTransform.offsetMin = new Vector2(40f, 12f);
            say.rectTransform.offsetMax = new Vector2(-30f, -8f);
            FitText(say, 24);
            MakeScroll(window.panel, 62f, Height - 352f - 62f);
            window.panel.Find("Close").SetAsLastSibling();
        }
    }
}
