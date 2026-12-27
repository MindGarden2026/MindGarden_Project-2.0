using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 밭 위의 작은 표시.
    //  - 다 자란 밭: 거둘 열매나 꽃 그림 (나무는 새싹 그림)
    //  - 물이 마른 밭: 작은 물방울
    //  - [설정 > 화면과 소리 > 밭 표시]에서 끌 수 있어요. 터치를 막지 않아요.
    public class PlotMarksUI : GardenUIBase
    {
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private HomeController home;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private Sprite treeSprite;
        [Tooltip("비어 있으면 물방울 표시는 나오지 않아요")]
        [SerializeField] private Sprite dropSprite;

        private const string Key = "plot_marks";

        public static bool On
        {
            get { return PlayerPrefs.GetInt(Key, 1) == 1; }
            set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        private class Mark
        {
            public RectTransform rect;
            public Image back, icon;
            public Vector3 at;
            public bool ready;
        }

        private readonly List<Mark> marks = new List<Mark>();
        private RectTransform canvasRect;
        private Camera cam;
        private int used;
        private float timer;

        protected override int SortingOrder { get { return -2; } }      // 다른 화면은 모두 이 위에 그려요

        private void Start() { cam = Camera.main; }

        private void LateUpdate()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer <= 0f)
            {
                timer = 0.3f;
                Count();
            }
            for (int i = 0; i < used; i++) Place(marks[i], i);
        }

        // 표시할 밭을 새로 세요
        private void Count()
        {
            int n = 0;
            if (On && cam != null && !TutorialState.Running && !MeadowController.Active && !VisitController.Active && !home.Inside && !editor.IsBusy)
            {
                foreach (GardenPlots.Plot p in plots.All)
                {
                    bool tree = plants.IsGrownTree(p), ready = tree || plants.IsReady(p);
                    if (!ready && (dropSprite == null || !plants.IsThirsty(p))) continue;
                    if (n == marks.Count) marks.Add(Make());
                    Mark m = marks[n++];
                    int stage;
                    PlantData plant = plants.PlantAt(p, out stage);
                    m.ready = ready;
                    m.at = GardenPlots.CellCenter(p.cell) + Vector3.up * (Mathf.Max(0.12f, plants.HeightAt(p)) + (ready ? 0.1f : 0.06f));
                    m.back.enabled = ready;
                    m.icon.sprite = !ready ? dropSprite : tree || plant.GetHarvestSprite() == null ? treeSprite : plant.GetHarvestSprite();
                    float side = ready ? 0.17f : 0f;
                    m.icon.rectTransform.anchorMin = new Vector2(side, side + (ready ? 0.03f : 0f));
                    m.icon.rectTransform.anchorMax = new Vector2(1f - side, 1f - side + (ready ? 0.03f : 0f));
                }
            }
            for (int i = n; i < marks.Count; i++) if (marks[i].rect.gameObject.activeSelf) marks[i].rect.gameObject.SetActive(false);
            used = n;
        }

        // 카메라가 움직여도 밭 위에 붙어 있고, 멀리서 보면 같이 작아져요
        private void Place(Mark m, int index)
        {
            Vector3 s = cam.WorldToScreenPoint(m.at);
            Vector2 local = Vector2.zero;
            bool show = s.z > 0.1f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, s, null, out local);
            if (m.rect.gameObject.activeSelf != show) m.rect.gameObject.SetActive(show);
            if (!show) return;
            float meter = canvasRect.rect.height / (2f * s.z * Mathf.Tan(cam.fieldOfView * 0.5f * 0.0174533f));     // 1미터가 화면에서 차지하는 크기
            float size = m.ready ? Mathf.Clamp(meter * 0.36f, 52f, 104f) : Mathf.Clamp(meter * 0.2f, 30f, 58f);
            m.rect.sizeDelta = new Vector2(size, size);
            float bob = m.ready && !Accessibility.ReduceMotion ? 4f * Mathf.Sin(Time.unscaledTime * 2.2f + index * 0.7f) : 0f;
            m.rect.anchoredPosition = local + new Vector2(0f, bob);
        }

        protected override void Build(RectTransform canvas) { canvasRect = canvas; }

        private Mark Make()
        {
            RectTransform r = NewRect("Mark", canvasRect);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.pivot = new Vector2(0.5f, 0f);
            Mark m = new Mark { rect = r, back = r.gameObject.AddComponent<Image>() };
            SetSliced(m.back, disabledSprite, 3f);
            m.back.raycastTarget = false;
            m.icon = NewRect("Icon", r).gameObject.AddComponent<Image>();
            m.icon.rectTransform.offsetMin = m.icon.rectTransform.offsetMax = Vector2.zero;
            m.icon.preserveAspect = true;
            m.icon.raycastTarget = false;
            return m;
        }
    }
}
