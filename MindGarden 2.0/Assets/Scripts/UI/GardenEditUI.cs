using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MindGarden
{
    // 정원 가꾸기 버튼과 안내 화면. 켜질 때 스스로 화면을 만들어요.
    //  - 그림은 UI 키트(MG_UI_Kit) 조각을 써요. 인스펙터에서 다른 그림으로 바꿀 수 있어요.
    public class GardenEditUI : MonoBehaviour
    {
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private Font font;
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private Sprite pressedSprite;
        [SerializeField] private Sprite disabledSprite;
        [SerializeField] private Sprite pillSprite;

        private static readonly Color TextDark = new Color(0.22f, 0.35f, 0.13f);

        private RectTransform safe;
        private Rect lastSafe;
        private GameObject openButton, editPanel;
        private Text title, hint;
        private Button removeButton;

        private void Awake()
        {
            Build();
        }

        private void OnEnable()
        {
            if (editor != null) editor.StateChanged += Refresh;
        }

        private void OnDisable()
        {
            if (editor != null) editor.StateChanged -= Refresh;
        }

        private void Start()
        {
            Refresh();
        }

        private void Update()
        {
            if (Screen.safeArea != lastSafe) FitSafeArea();
        }

        private void Refresh()
        {
            if (editor == null || safe == null) return;
            openButton.SetActive(!editor.IsActive);
            editPanel.SetActive(editor.IsActive);
            if (!editor.IsActive) return;

            GardenPlots p = editor.Plots;
            title.text = "밭 " + p.Count + " / " + p.MaxPlots;

            bool selected = editor.Selected != null;
            bool planted = selected && p.HasPlant(editor.Selected);
            removeButton.interactable = selected && !planted;

            if (planted) hint.text = "식물이 자라는 밭이에요. 수확한 뒤에 옮길 수 있어요.";
            else if (selected) hint.text = "옮길 칸을 누르거나 거둬 주세요.";
            else if (p.Count >= p.MaxPlots) hint.text = "밭을 모두 놓았어요. 밭을 누르면 옮길 수 있어요.";
            else if (p.Count == 0) hint.text = "밝은 칸을 누르면 밭이 놓여요.";
            else hint.text = "밝은 칸에 더 놓거나, 밭을 눌러 옮겨 보세요.";
        }

        // ---------- 화면 만들기 ----------

        private void Build()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }

            GameObject canvasGo = new GameObject("GardenCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0f;     // 세로 화면: 너비 기준

            safe = NewRect("SafeArea", canvasGo.transform);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            FitSafeArea();

            // 평소: 오른쪽 아래 [정원 가꾸기]
            Button open = MakeButton("Open", safe, "정원 가꾸기", pillSprite, null, new Vector2(340f, 132f));
            Anchor(open.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-40f, 60f));
            open.onClick.AddListener(() => editor.Enter());
            openButton = open.gameObject;

            // 가꾸는 중: 아래 패널
            RectTransform panel = NewRect("EditPanel", safe);
            panel.anchorMin = new Vector2(0f, 0f);
            panel.anchorMax = new Vector2(1f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            panel.offsetMin = new Vector2(30f, 30f);
            panel.offsetMax = new Vector2(-30f, 430f);
            Image bg = panel.gameObject.AddComponent<Image>();
            SetSliced(bg, panelSprite, 1.6f);
            editPanel = panel.gameObject;

            title = MakeText("Title", panel, 48, TextAnchor.MiddleCenter);
            Row(title.rectTransform, 300f, 70f, 120f);
            hint = MakeText("Hint", panel, 36, TextAnchor.MiddleCenter);
            Row(hint.rectTransform, 210f, 90f, 80f);

            removeButton = MakeButton("Remove", panel, "거두기", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(removeButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(80f, 60f));
            removeButton.onClick.AddListener(() => editor.RemoveSelected());

            Button done = MakeButton("Done", panel, "완료", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(done.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-80f, 60f));
            done.onClick.AddListener(() => editor.Exit());
        }

        private void FitSafeArea()
        {
            lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            safe.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
            safe.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.GetComponent<RectTransform>();
        }

        private static void Anchor(RectTransform r, Vector2 corner, Vector2 offset)
        {
            r.anchorMin = r.anchorMax = r.pivot = corner;
            r.anchoredPosition = offset;
        }

        // 패널 안의 가로 한 줄 (bottom: 아래에서부터 높이, side: 양옆 여백)
        private static void Row(RectTransform r, float bottom, float height, float side)
        {
            r.anchorMin = new Vector2(0f, 0f);
            r.anchorMax = new Vector2(1f, 0f);
            r.offsetMin = new Vector2(side, bottom);
            r.offsetMax = new Vector2(-side, bottom + height);
        }

        private static void SetSliced(Image img, Sprite sprite, float scale)
        {
            img.sprite = sprite;
            if (sprite == null) return;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = scale;    // 클수록 모서리가 작아져요
        }

        private Text MakeText(string name, Transform parent, int size, TextAnchor align)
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

        private Button MakeButton(string name, Transform parent, string label, Sprite sprite, Sprite disabled, Vector2 size)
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
            Text t = MakeText("Label", r, 42, TextAnchor.MiddleCenter);
            t.text = label;
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(0f, 8f);
            t.rectTransform.offsetMax = Vector2.zero;
            return b;
        }
    }
}
