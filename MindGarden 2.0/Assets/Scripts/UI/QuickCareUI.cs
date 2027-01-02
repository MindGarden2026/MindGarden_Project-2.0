using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 나무 메뉴판 바로 위의 단추: [모두 거두기], [다시 심기], [모두 물 주기]
    //  - 돌볼 밭이 두 칸 이상일 때만 나타나요. 한 칸이면 그 밭을 누르면 되니까요.
    //  - [다시 심기]는 방금 거둔 자리에 같은 씨앗을 심어요. 한 칸이어도 나와요.
    //  - 자리가 좁아서 두 개까지만 보여요. 앞의 것이 먼저예요.
    public class QuickCareUI : GardenUIBase
    {
        [SerializeField] private PlotInteraction care;

        private const int Shown = 2;
        private const float Width = 344f, Gap = 14f;

        private class Pill
        {
            public GameObject root;
            public RectTransform rect;
            public Text label;
        }

        private Pill harvest, again, water;
        private float timer;

        /// <summary>단추가 하나라도 보이는지. 안내 문구가 그 위로 올라가요</summary>
        public static bool Showing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Showing = false; }

        private void OnDisable() { Showing = false; }

        protected override void Update()
        {
            base.Update();
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = 0.25f;
            Refresh();
        }

        private void Refresh()
        {
            bool can = care.CanCare;
            if (can) care.CountPlots();
            int left = Shown;
            bool a = Take(can && care.ReadyCount > 1, ref left);
            bool b = Take(can && care.AgainCount > 0, ref left);
            bool c = Take(can && care.ThirstyCount > 1, ref left);
            int count = Shown - left, at = 0;
            Place(harvest, a, "모두 거두기", care.ReadyCount, count, ref at);
            Place(again, b, "다시 심기", care.AgainCount, count, ref at);
            Place(water, c, "모두 물 주기", care.ThirstyCount, count, ref at);
            Showing = count > 0;
        }

        private static bool Take(bool want, ref int left)
        {
            if (!want || left <= 0) return false;
            left--;
            return true;
        }

        private static void Place(Pill p, bool on, string text, int number, int count, ref int at)
        {
            if (p.root.activeSelf != on) p.root.SetActive(on);
            if (!on) return;
            p.label.text = text + " " + number;
            p.rect.anchoredPosition = new Vector2((at - (count - 1) * 0.5f) * (Width + Gap), 306f);
            at++;
        }

        protected override void Build(RectTransform canvas)
        {
            harvest = Make("HarvestAll", buttonSprite, () => care.HarvestAll());
            again = Make("PlantAgain", buttonSprite, () => care.PlantAgain());
            water = Make("WaterAll", pillSprite, () => care.WaterAll());
        }

        private Pill Make(string name, Sprite sprite, UnityEngine.Events.UnityAction act)
        {
            Button b = MakeButton(name, Safe, " ", sprite, null, new Vector2(Width, 98f));
            SetSliced(b.GetComponent<Image>(), sprite, 2.1f);
            b.onClick.AddListener(() => { act(); timer = 0f; });
            Pill p = new Pill { root = b.gameObject, rect = b.GetComponent<RectTransform>(), label = b.GetComponentInChildren<Text>() };
            Anchor(p.rect, new Vector2(0.5f, 0f), Vector2.zero);
            FontLook.Size(p.label, 38);
            p.label.rectTransform.offsetMin = new Vector2(22f, 8f);
            p.label.rectTransform.offsetMax = new Vector2(-22f, 0f);
            FitText(p.label, 26);
            p.root.SetActive(false);
            return p;
        }
    }
}
