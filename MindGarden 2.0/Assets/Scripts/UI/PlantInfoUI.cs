using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGarden
{
    // 밭이나 나무를 꾹 눌렀을 때 그 위에 떠오르는 작은 정보 창 (1.0과 같은 규칙)
    //  - 이름, 단계, 진행 막대만 보여 줘요. 기다림이 부담되지 않게 남은 시간은 숫자로 적지 않아요.
    //  - 화면을 다시 누르거나 몇 초 지나면 사라져요. 터치를 막지 않아요.
    public class PlantInfoUI : GardenUIBase
    {
        [SerializeField] private float showSeconds = 3f;

        private static readonly string[] StageTexts = { "씨앗", "새싹", "자라는 중", "다 자랐어요" };
        private static readonly Vector2 Size = new Vector2(540f, 236f);

        private RectTransform canvasRect, card, fill;
        private GameObject bar;
        private Text title, stageText;
        private Camera cam;
        private Vector3 anchor;
        private float hideAt, shown, goal;

        protected override int SortingOrder { get { return 5; } }

        public void ShowPlant(PlantData plant, int stage, float progress, Vector3 above)
        {
            string text = StageTexts[Mathf.Clamp(stage, 0, StageTexts.Length - 1)];
            if (stage >= PlantData.StageCount - 1)
                text += plant.IsHarvestable ? " · 눌러서 거둬 보세요" : " · 눌러서 옮겨 심어 보세요";
            Open(plant.displayName, text, progress, above);
        }

        public void ShowEmpty(Vector3 above) { Open("빈 밭", "눌러서 씨앗을 심어 보세요", -1f, above); }

        public void ShowTree(PlantData plant, Vector3 above)
        {
            Open(plant.displayName, "정원에 뿌리내린 나무예요", -1f, above);
        }

        // progress가 0보다 작으면 막대를 숨겨요
        private void Open(string name, string text, float progress, Vector3 above)
        {
            cam = Camera.main;
            if (cam == null) return;
            title.text = name;
            stageText.text = text;
            bar.SetActive(progress >= 0f);
            goal = Mathf.Clamp01(progress);
            shown = 0f;             // 창이 뜰 때마다 0에서 슬며시 차올라요
            SetBar();
            anchor = above;
            hideAt = Time.unscaledTime + showSeconds;
            card.gameObject.SetActive(true);
            Place();
        }

        protected override void Update()
        {
            base.Update();
            if (!card.gameObject.activeSelf) return;

            Pointer p = Pointer.current;
            if ((p != null && p.press.wasPressedThisFrame) || Time.unscaledTime >= hideAt)
            {
                card.gameObject.SetActive(false);
                return;
            }
            Place();
            shown = Mathf.Lerp(shown, goal, 1f - Mathf.Exp(-3.5f * Time.unscaledDeltaTime));
            SetBar();
        }

        private void SetBar()
        {
            fill.gameObject.SetActive(shown > 0.005f);
            fill.anchorMax = new Vector2(Mathf.Max(shown, 0.06f), 1f);
        }

        // 카메라가 움직여도 밭 위에 붙어 있고, 화면 밖으로 나가지 않아요
        private void Place()
        {
            Vector2 local;
            Vector2 screen = cam.WorldToScreenPoint(anchor);
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out local)) return;
            Rect r = canvasRect.rect;
            local.x = Mathf.Clamp(local.x, r.xMin + Size.x * 0.5f + Edge, r.xMax - Size.x * 0.5f - Edge);
            local.y = Mathf.Clamp(local.y, r.yMin + 200f, r.yMax - Size.y - 160f);
            card.anchoredPosition = local;
        }

        protected override void Build(RectTransform canvas)
        {
            canvasRect = canvas;
            card = NewRect("Card", canvas);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0f);
            card.sizeDelta = Size;
            Image bg = card.gameObject.AddComponent<Image>();
            SetSliced(bg, panelSprite, 3f);     // 작은 창이라 테두리도 작게
            bg.raycastTarget = false;

            title = MakeText("Name", card, 42, TextAnchor.MiddleCenter);
            TopRow(title.rectTransform, 50f, 62f, 60f);
            FitText(title, 28);
            stageText = MakeText("Stage", card, 32, TextAnchor.MiddleCenter);
            TopRow(stageText.rectTransform, 112f, 50f, 36f);
            FitText(stageText, 24);

            RectTransform track = NewRect("Bar", card);
            Row(track, 34f, 30f, 60f);
            Image ti = track.gameObject.AddComponent<Image>();
            SetSliced(ti, disabledSprite, 7f);
            ti.raycastTarget = false;
            bar = track.gameObject;
            fill = NewRect("Fill", track);
            Fill(fill);
            Image fi = fill.gameObject.AddComponent<Image>();
            SetSliced(fi, buttonSprite, 7f);
            fi.raycastTarget = false;

            card.gameObject.SetActive(false);
        }
    }
}
