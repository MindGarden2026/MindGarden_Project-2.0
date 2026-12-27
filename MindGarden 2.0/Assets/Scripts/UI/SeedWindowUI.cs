using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 씨앗 봉투가 놓인 창의 공통 부분: 종류 고르기(꽃, 채소·열매, 나무)와 옆으로 넘기는 봉투 목록
    // 씨앗 가게(SeedShopUI)와 씨앗 고르기(SeedPickerUI)가 같이 써요.
    public abstract class SeedWindowUI : GardenUIBase
    {
        [SerializeField] protected GardenPlants plants;

        protected class SeedCard
        {
            public PlantData plant;
            public Button button;
            public Text line;       // 이름 아래 한 줄
        }

        private static readonly string[] KindNames = { "꽃", "채소·열매", "나무" };     // PlantKind 순서

        private const float ListWidth = 896f, CardWidth = 262f, CardStep = 274f, CardHeight = 460f;

        private readonly List<SeedCard> cards = new List<SeedCard>();
        private readonly RectTransform[] pages = new RectTransform[KindNames.Length];
        private readonly Image[] tabs = new Image[KindNames.Length];
        private readonly int[] shown = new int[KindNames.Length];
        private ScrollRect scroll;
        private Text empty;

        protected List<SeedCard> Cards { get { return cards; } }

        /// <summary>지금 보고 있는 종류</summary>
        public PlantKind Kind { get; private set; }

        /// <summary>종류를 바꿨을 때 (안내 문구 바꾸기)</summary>
        protected virtual void OnKindChanged() { }

        /// <summary>이 종류에 보이는 봉투가 있는지</summary>
        protected bool HasAny(PlantKind kind) { return shown[(int)kind] > 0; }

        protected void SelectKind(PlantKind kind)
        {
            Kind = kind;
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].gameObject.SetActive(i == (int)kind);
                SetSliced(tabs[i], i == (int)kind ? buttonSprite : disabledSprite, 2.4f);
            }
            scroll.StopMovement();
            scroll.content = pages[(int)kind];
            scroll.content.anchoredPosition = Vector2.zero;
            empty.gameObject.SetActive(shown[(int)kind] == 0);
            OnKindChanged();
        }

        // 종류 버튼 한 줄과 목록 (top: 위에서부터 종류 버튼까지, bottom: 아래에서부터 목록까지)
        protected void BuildSeedList(RectTransform panel, float top, float bottom, string emptyText)
        {
            const float tabStep = 288f;
            for (int i = 0; i < KindNames.Length; i++)
            {
                PlantKind kind = (PlantKind)i;
                Button t = MakeButton("Kind_" + kind, panel, KindNames[i], disabledSprite, null, new Vector2(tabStep - 12f, 90f));
                Anchor(t.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - (KindNames.Length - 1) * 0.5f) * tabStep, -top));
                t.transition = Selectable.Transition.None;
                FontLook.Size(t.GetComponentInChildren<Text>(), 38);
                t.onClick.AddListener(() => SelectKind(kind));
                tabs[i] = t.GetComponent<Image>();
            }

            scroll = MakeItemList(panel, bottom, CardHeight);
            empty = MakeText("Empty", scroll.viewport, 36, TextAnchor.MiddleCenter);
            empty.text = emptyText;
            Fill(empty.rectTransform);
            for (int i = 0; i < pages.Length; i++) pages[i] = MakeItemPage(scroll, 1);
        }

        protected SeedCard AddCard(PlantData p, UnityEngine.Events.UnityAction act)
        {
            SeedCard c = new SeedCard { plant = p };
            c.button = MakeButton("Seed_" + p.id, pages[(int)p.kind], null, buttonSprite, disabledSprite, new Vector2(CardWidth, CardHeight));
            RectTransform r = c.button.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f);
            c.button.onClick.AddListener(act);

            RectTransform icon = NewRect("Icon", c.button.transform);
            Row(icon, 206f, 228f, 16f);
            Image img = icon.gameObject.AddComponent<Image>();
            img.sprite = p.GetSeedSprite();
            img.preserveAspect = true;
            img.raycastTarget = false;

            Text name = MakeText("Name", c.button.transform, 42, TextAnchor.MiddleCenter);
            name.text = p.displayName;
            Row(name.rectTransform, 148f, 60f, 16f);
            FitText(name, 26);
            c.line = MakeText("Line", c.button.transform, 34, TextAnchor.MiddleCenter);
            Row(c.line.rectTransform, 94f, 52f, 14f);
            FitText(c.line, 24);
            cards.Add(c);
            return c;
        }

        /// <summary>보여 줄 봉투만 왼쪽부터 다시 놓아요. 몇 개 없으면 가운데로 모아요.</summary>
        protected void Arrange(System.Predicate<PlantData> show)
        {
            for (int k = 0; k < pages.Length; k++)
            {
                List<SeedCard> list = new List<SeedCard>();
                foreach (SeedCard c in cards)
                {
                    if ((int)c.plant.kind != k) continue;
                    bool on = show(c.plant);
                    c.button.gameObject.SetActive(on);
                    if (on) list.Add(c);
                }
                shown[k] = list.Count;
                float need = Mathf.Max(0f, list.Count * CardStep - (CardStep - CardWidth));
                float start = Mathf.Max(0f, (ListWidth - need) * 0.5f);
                pages[k].sizeDelta = new Vector2(Mathf.Max(ListWidth, need), 0f);
                for (int i = 0; i < list.Count; i++)
                    list[i].button.GetComponent<RectTransform>().anchoredPosition = new Vector2(start + i * CardStep, 0f);
            }
        }
    }
}
