using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MindGarden
{
    // 정원 화면 UI들이 같이 쓰는 도구: 캔버스, 글자, 버튼, 패널 만들기.
    // 그림은 UI 키트(MG_UI_Kit) 조각이고, 인스펙터에서 바꿀 수 있어요.
    public abstract class GardenUIBase : MonoBehaviour
    {
        [Header("글꼴과 그림")]
        [SerializeField] protected Font font;
        [SerializeField] protected Sprite panelSprite;
        [SerializeField] protected Sprite buttonSprite;
        [SerializeField] protected Sprite pressedSprite;
        [SerializeField] protected Sprite disabledSprite;
        [SerializeField] protected Sprite pillSprite;
        [SerializeField] protected Sprite closeSprite;

        /// <summary>글자색 (짙은 나무색). 종이, 나무, 연두 바탕 모두에서 또렷해요</summary>
        protected static readonly Color TextDark = new Color(0.25f, 0.14f, 0.07f);
        /// <summary>작은 설명 글자색</summary>
        protected static readonly Color TextSoft = new Color(0.40f, 0.25f, 0.13f);

        /// <summary>화면 가장자리에서 띄우는 여백. 단추와 창이 모두 이 줄에 맞아요</summary>
        protected const float Edge = 44f;
        // 창 그림의 너비는 1020이에요. 안의 배치를 그대로 두고 통째로 조금 줄여서 양옆 여백을 Edge로 맞춰요
        private const float PanelSide = 30f, PanelScale = (1080f - Edge * 2f) / (1080f - PanelSide * 2f);

        protected RectTransform Safe { get; private set; }
        private Rect lastSafe;
        private Canvas screen;

        /// <summary>화면 만들기 (Awake에서 한 번)</summary>
        protected abstract void Build(RectTransform canvas);

        protected virtual int SortingOrder { get { return 0; } }
        /// <summary>내 창이 닫혀 있을 때의 차례. 늘 떠 있는 표시가 다른 창 위로 올라오지 않게 낮춰요</summary>
        protected virtual int RestingOrder { get { return SortingOrder; } }
        /// <summary>다른 화면이 화면을 비워도 감추지 않아요 (잠금 화면)</summary>
        protected virtual bool AlwaysShown { get { return false; } }

        protected virtual void Awake()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
                // 화면이 촘촘한 휴대폰에서 손가락이 살짝 밀려도 "누르기"로 받아 줘요 (약 2mm)
                es.GetComponent<EventSystem>().pixelDragThreshold = Mathf.Max(10, Mathf.RoundToInt(Screen.dpi * 0.08f));
            }

            GameObject go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            screen = canvas;
            canvas.sortingOrder = RestingOrder;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;   // 휴대폰은 너비 기준, 태블릿처럼 넓적하면 높이 기준

            Safe = NewRect("SafeArea", go.transform);
            FitSafeArea();
            Build(go.GetComponent<RectTransform>());
        }

        protected virtual void Update()
        {
            if (Screen.safeArea != lastSafe) FitSafeArea();
            if (writing != null) FollowKeyboard();
            if (RestingOrder != SortingOrder)
            {
                int order = OwnWindowOpen ? SortingOrder : RestingOrder;
                if (screen.sortingOrder != order) screen.sortingOrder = order;
            }
        }

        private bool OwnWindowOpen
        {
            get
            {
                foreach (OpenWindow w in windows)
                    if (w.owner == this && w.root != null && w.root.activeInHierarchy) return true;
                return false;
            }
        }

        // ---------- 자판 ----------

        private Window writing;         // 글을 적는 창
        private float lift, liftHold;

        /// <summary>글을 적는 창으로 정해요. 자판이 올라오면 창 전체가 자판 위로 올라가요.</summary>
        protected void KeepAboveKeyboard(Window w) { writing = w; }

        private void FollowKeyboard()
        {
            if (!writing.root.activeSelf)
            {
                if (lift > 0f) { lift = 0f; Lift(writing); }
                return;
            }
            float height = ((RectTransform)writing.root.transform).rect.height;
            float want = Mathf.Max(0f, (KeyboardArea.Share - Safe.anchorMin.y) * height);
            if (want < lift)
            {
                // 버튼을 누르면 자판이 먼저 내려가요. 누르는 동안 창이 움직이면 버튼이 빗나가서, 손을 뗀 뒤에 내려요
                if (UnityEngine.InputSystem.Pointer.current != null && UnityEngine.InputSystem.Pointer.current.press.isPressed) liftHold = 0.15f;
                liftHold -= Time.unscaledDeltaTime;
                if (liftHold > 0f) return;
            }
            else liftHold = 0.15f;
            if (Mathf.Approximately(want, lift)) return;
            lift = Mathf.Lerp(lift, want, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
            if (Mathf.Abs(want - lift) < 1f) lift = want;
            Lift(writing);
        }

        private void Lift(Window w)
        {
            CopySafe(w.holder);
            w.holder.offsetMin += new Vector2(0f, lift);
            FitWindow(w);
        }

        private void FitSafeArea()
        {
            lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Safe.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
            Safe.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
            // 태블릿이나 펼친 휴대폰에서는 휴대폰 너비만큼만 가운데에 써요 (버튼과 창이 옆으로 퍼지지 않게)
            float scale = Mathf.Min(Screen.width / 1080f, Screen.height / 1920f);
            float spare = Mathf.Max(0f, (lastSafe.width / scale - 1080f) * 0.5f);
            Safe.offsetMin = new Vector2(spare, 0f);
            Safe.offsetMax = new Vector2(-spare, 0f);
            foreach (RectTransform h in holders) CopySafe(h);
            if (writing != null && lift > 0f) Lift(writing);
        }

        private readonly List<RectTransform> holders = new List<RectTransform>();

        /// <summary>창의 자리를 안전 영역에 맞춰요. 화면 크기가 바뀌면 다시 맞춰 줘요</summary>
        protected void KeepSafe(RectTransform holder)
        {
            holders.Add(holder);
            CopySafe(holder);
        }

        private void CopySafe(RectTransform r)
        {
            if (r == null) return;
            r.anchorMin = Safe.anchorMin;
            r.anchorMax = Safe.anchorMax;
            r.offsetMin = Safe.offsetMin;
            r.offsetMax = Safe.offsetMax;
        }

        /// <summary>나를 뺀 다른 정원 화면을 모두 감추거나 다시 보여 줘요 (숨 고르기처럼 화면을 비울 때)</summary>
        protected void ShowOthers(bool visible)
        {
            foreach (GardenUIBase ui in FindObjectsByType<GardenUIBase>(FindObjectsInactive.Exclude))
                if (ui != this && ui.screen != null && !ui.AlwaysShown) ui.screen.enabled = visible;
        }

        /// <summary>다른 화면이 나를 감춰 두었어도 다시 보이게 해요</summary>
        protected void ShowSelf() { if (screen != null) screen.enabled = true; }

        /// <summary>나를 뺀 다른 정원 화면 중에 show가 참인 것만 보여 줘요 (튜토리얼)</summary>
        protected void ShowOthersIf(System.Func<GardenUIBase, bool> show)
        {
            foreach (GardenUIBase ui in FindObjectsByType<GardenUIBase>(FindObjectsInactive.Exclude))
                if (ui != this && ui.screen != null && !ui.AlwaysShown) ui.screen.enabled = show(ui);
        }

        /// <summary>튜토리얼이 비춰 줄 화면 조각들 (이름 → 자리)</summary>
        protected static readonly Dictionary<string, RectTransform> Spots = new Dictionary<string, RectTransform>();

        /// <summary>다른 화면이 나를 감춰 둔 동안 (숨 고르기 중)</summary>
        protected bool Hidden { get { return screen == null || !screen.enabled; } }

        private class OpenWindow
        {
            public GameObject root;
            public GardenUIBase owner;
            public System.Action close;
        }

        private static readonly List<OpenWindow> windows = new List<OpenWindow>();

        /// <summary>어느 화면이든 창이 하나라도 열려 있는지. 창을 직접 만드는 화면은 TrackWindow로 알려 주세요.</summary>
        public static bool AnyWindowOpen
        {
            get
            {
                for (int i = windows.Count - 1; i >= 0; i--)
                {
                    if (windows[i].root == null) windows.RemoveAt(i);
                    else if (windows[i].root.activeInHierarchy) return true;
                }
                return false;
            }
        }

        /// <summary>휴대폰의 뒤로 가기: 맨 위에 열린 창을 닫아요. 열린 창이 없으면 false</summary>
        public static bool CloseTopWindow()
        {
            OpenWindow top = null;
            foreach (OpenWindow w in windows)
            {
                if (w.root == null || !w.root.activeInHierarchy || w.owner.Hidden) continue;
                if (top == null || w.owner.SortingOrder > top.owner.SortingOrder
                    || (w.owner.SortingOrder == top.owner.SortingOrder && w.root.transform.GetSiblingIndex() > top.root.transform.GetSiblingIndex())) top = w;
            }
            if (top == null) return false;
            if (top.close != null) top.close();
            return true;
        }

        /// <summary>close: 뒤로 가기를 눌렀을 때 창을 닫는 방법</summary>
        protected void TrackWindow(GameObject root, System.Action close) { windows.Add(new OpenWindow { root = root, owner = this, close = close }); }

        // ---------- 도구 ----------

        protected static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        protected static void Anchor(RectTransform r, Vector2 corner, Vector2 offset)
        {
            r.anchorMin = r.anchorMax = r.pivot = corner;
            r.anchoredPosition = offset;
        }

        protected static void Fill(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        // 가로 한 줄 (bottom: 아래에서부터 높이, side: 양옆 여백)
        protected static void Row(RectTransform r, float bottom, float height, float side)
        {
            r.anchorMin = new Vector2(0f, 0f);
            r.anchorMax = new Vector2(1f, 0f);
            r.offsetMin = new Vector2(side, bottom);
            r.offsetMax = new Vector2(-side, bottom + height);
        }

        /// <summary>
        /// 패널 그림은 위쪽 95 정도가 꽃 장식과 테두리예요. 글자는 이 아래부터 놓아야 겹치지 않아요.
        /// </summary>
        protected const float PanelTop = 95f;

        // 가로 한 줄 (top: 위에서부터 내려온 거리, side: 양옆 여백)
        protected static void TopRow(RectTransform r, float top, float height, float side)
        {
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = new Vector2(1f, 1f);
            r.offsetMin = new Vector2(side, -top - height);
            r.offsetMax = new Vector2(-side, -top);
        }

        // 글자가 칸보다 길면 넘치지 않고 작아져요
        protected static void FitText(Text t, int smallest)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = FontLook.Scaled(t.font, smallest);
            t.resizeTextMaxSize = t.fontSize;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        protected static void SetSliced(Image img, Sprite sprite, float scale)
        {
            img.sprite = sprite;
            if (sprite == null) return;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = scale;    // 클수록 모서리가 작아져요
        }

        protected RectTransform MakePanel(string name, float height)
        {
            RectTransform panel = NewRect(name, Safe);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.localScale = new Vector3(PanelScale, PanelScale, 1f);
            SizePanel(panel, height);
            SetSliced(panel.gameObject.AddComponent<Image>(), panelSprite, 1.6f);
            return panel;
        }

        /// <summary>창의 높이를 정해요 (bottom: 아래 여백)</summary>
        protected static void SizePanel(RectTransform panel, float height, float bottom = Edge) { Row(panel, bottom, height, PanelSide); }

        /// <summary>화면을 덮는 창 하나</summary>
        protected class Window
        {
            public GameObject root;
            public RectTransform holder;
            public RectTransform panel;
            public Text title;
        }

        /// <summary>제목과 닫기 버튼이 있는 아래쪽 창. 창 바깥을 눌러도 닫혀요. 처음에는 꺼져 있어요.</summary>
        protected Window MakeWindow(RectTransform canvas, string titleText, float height, UnityEngine.Events.UnityAction close)
        {
            Window w = new Window();
            RectTransform root = NewRect("Window", canvas);
            Fill(root);
            w.root = root.gameObject;

            RectTransform shade = NewRect("Outside", root);
            Fill(shade);
            shade.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.2f, 0.1f, 0.18f);
            Button outside = shade.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(() =>
            {
                if (w == writing && lift > 0f) return;      // 자판이 올라와 있으면 바깥을 눌러도 자판만 내려가요 (적던 글을 잃지 않게)
                close();
            });

            w.holder = NewRect("Safe", root);
            w.holder.pivot = new Vector2(0.5f, 0f);
            KeepSafe(w.holder);
            w.panel = MakePanel("Panel", height);
            w.panel.SetParent(w.holder, false);

            Text title = MakeText("Title", w.panel, 48, TextAnchor.MiddleCenter);
            title.text = titleText;
            w.title = title;
            TopRow(title.rectTransform, PanelTop + 4f, 72f, 170f);

            Button x = MakeButton("Close", w.panel, null, null, null, new Vector2(110f, 110f));
            x.GetComponent<Image>().sprite = closeSprite;
            x.GetComponent<Image>().type = Image.Type.Simple;
            Anchor(x.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-34f, -84f));
            x.onClick.AddListener(close);

            w.root.SetActive(false);
            TrackWindow(w.root, () => close());
            return w;
        }

        /// <summary>창을 보여 줘요 (화면 아래 홈 바에 가리지 않게 맞춰서)</summary>
        protected void ShowWindow(Window w)
        {
            w.root.SetActive(true);
            screen.sortingOrder = SortingOrder;
            FitWindow(w);
        }

        // 태블릿처럼 낮은 화면이나 자판이 큰 휴대폰에서는 창이 잘리지 않게 줄여요
        private static void FitWindow(Window w)
        {
            float need = w.panel.offsetMin.y + (w.panel.offsetMax.y - w.panel.offsetMin.y) * w.panel.localScale.y + 30f, have = w.holder.rect.height;
            float k = have > 1f ? Mathf.Min(1f, have / need) : 1f;
            w.holder.localScale = new Vector3(k, k, 1f);
        }

        /// <summary>옆으로 넘기는 물건 목록의 칸 하나</summary>
        protected class ItemCard
        {
            public ShopItem item;
            public Image back;
            public Text line;
            public GameObject sun;
        }

        private const float ItemStep = 246f;

        // 옆으로 넘기는 목록 (bottom: 패널 아래에서부터 높이)
        protected static ScrollRect MakeItemList(RectTransform panel, float bottom, float height = 326f)
        {
            RectTransform view = NewRect("List", panel);
            Row(view, bottom, height, 62f);
            Image touch = view.gameObject.AddComponent<Image>();
            touch.color = Color.clear;          // 빈 곳을 잡고도 넘길 수 있게
            RectMask2D mask = view.gameObject.AddComponent<RectMask2D>();
            ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            ListFade.Add(scroll, mask);
            return scroll;
        }

        // 목록 안의 한 쪽 (count칸)
        protected static RectTransform MakeItemPage(ScrollRect scroll, int count)
        {
            RectTransform content = NewRect("Content", scroll.viewport);
            content.anchorMin = new Vector2(0f, 0f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 0.5f);
            content.sizeDelta = new Vector2(count * ItemStep + 4f, 0f);
            content.anchoredPosition = Vector2.zero;
            scroll.content = content;
            return content;
        }

        protected ItemCard MakeItemCard(RectTransform page, ShopItem item, int index, Sprite sunSprite, UnityEngine.Events.UnityAction act)
        {
            Button b = MakeButton("Item_" + item.id, page, null, disabledSprite, null, new Vector2(232f, 316f));
            RectTransform r = b.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(index * ItemStep + 4f, 0f);
            b.transition = Selectable.Transition.None;      // 칸 색은 "고른 것" 표시로 써요
            b.onClick.AddListener(act);

            RectTransform icon = NewRect("Icon", b.transform);
            Row(icon, 124f, 168f, 24f);
            Image img = icon.gameObject.AddComponent<Image>();
            img.sprite = item.icon;
            img.preserveAspect = true;
            img.raycastTarget = false;

            Text name = MakeText("Name", b.transform, 32, TextAnchor.MiddleCenter);
            name.text = item.displayName;
            Row(name.rectTransform, 76f, 48f, 14f);
            FitText(name, 22);

            ItemCard c = new ItemCard { item = item, back = b.GetComponent<Image>() };
            c.line = MakeText("Line", b.transform, 30, TextAnchor.MiddleCenter);
            Row(c.line.rectTransform, 32f, 44f, 8f);
            FitText(c.line, 22);
            RectTransform sun = NewRect("Sun", b.transform);
            sun.anchorMin = sun.anchorMax = new Vector2(0.5f, 0f);
            sun.sizeDelta = new Vector2(40f, 40f);
            sun.anchoredPosition = new Vector2(-28f, 54f);
            Image si = sun.gameObject.AddComponent<Image>();
            si.sprite = sunSprite;
            si.raycastTarget = false;
            c.sun = sun.gameObject;
            return c;
        }

        // 칸 맨 아랫줄. price면 앞에 해 그림이 붙어요
        protected static void SetCardLine(ItemCard c, string text, bool price)
        {
            c.line.text = text;
            c.sun.SetActive(price);
            c.line.rectTransform.offsetMin = new Vector2(price ? 52f : 8f, c.line.rectTransform.offsetMin.y);
        }

        protected Text MakeText(string name, Transform parent, int size, TextAnchor align)
        {
            Text t = NewRect(name, parent).gameObject.AddComponent<Text>();
            FontLook.Use(t, font);
            FontLook.Size(t, size);
            t.alignment = align;
            t.color = TextDark;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        protected Button MakeButton(string name, Transform parent, string label, Sprite sprite, Sprite disabled, Vector2 size)
        {
            RectTransform r = NewRect(name, parent);
            r.sizeDelta = size;
            Image img = r.gameObject.AddComponent<Image>();
            SetSliced(img, sprite, 1.6f);
            Button b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(AudioManager.Tap);
            if (disabled != null)
            {
                b.transition = Selectable.Transition.SpriteSwap;
                b.spriteState = new SpriteState { pressedSprite = pressedSprite, disabledSprite = disabled };
            }
            if (!string.IsNullOrEmpty(label))
            {
                Text t = MakeText("Label", r, 42, TextAnchor.MiddleCenter);
                t.text = label;
                Fill(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(0f, 8f);
            }
            return b;
        }
    }
}
