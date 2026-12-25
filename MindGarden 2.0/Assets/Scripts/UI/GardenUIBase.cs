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

        protected static readonly Color TextDark = new Color(0.2f, 0.32f, 0.12f);

        protected RectTransform Safe { get; private set; }
        private Rect lastSafe;

        /// <summary>화면 만들기 (Awake에서 한 번)</summary>
        protected abstract void Build(RectTransform canvas);

        protected virtual int SortingOrder { get { return 0; } }

        protected virtual void Awake()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            GameObject go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0f;     // 세로 화면: 너비 기준

            Safe = NewRect("SafeArea", go.transform);
            FitSafeArea();
            Build(go.GetComponent<RectTransform>());
        }

        protected virtual void Update()
        {
            if (Screen.safeArea != lastSafe) FitSafeArea();
        }

        private void FitSafeArea()
        {
            lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Safe.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
            Safe.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
            Safe.offsetMin = Safe.offsetMax = Vector2.zero;
        }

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
            t.resizeTextMinSize = smallest;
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
            Row(panel, 30f, height, 30f);
            SetSliced(panel.gameObject.AddComponent<Image>(), panelSprite, 1.6f);
            return panel;
        }

        protected Text MakeText(string name, Transform parent, int size, TextAnchor align)
        {
            Text t = NewRect(name, parent).gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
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
