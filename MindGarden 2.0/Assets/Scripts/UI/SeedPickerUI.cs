using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 빈 밭에 심을 씨앗을 고르는 창 + 잠깐 떴다 사라지는 안내 문구
    //  - 가지고 있는 씨앗만 보여요. 없는 종류는 [씨앗 사기]로 만나러 가요.
    //  - 빈 밭이 여러 칸이면 [빈 밭 모두]로 같은 씨앗을 한꺼번에 심을 수 있어요. 창을 열 때마다 [이 밭만]으로 돌아와요.
    //  - 창 바깥을 누르거나 닫기를 누르면 심지 않고 닫혀요.
    public class SeedPickerUI : SeedWindowUI
    {
        [SerializeField] private SeedShopUI shop;

        private Window window;
        private Text guide;
        private GameObject buyButton;
        private Button oneButton, allButton;
        private List<GardenPlots.Plot> empties = new List<GardenPlots.Plot>();
        private bool everywhere;
        private CanvasGroup toastFade;
        private Text toastText;
        private float toastTime;
        private GardenPlots.Plot plot;

        protected override int SortingOrder { get { return 10; } }

        public void Open(GardenPlots.Plot target)
        {
            plot = target;
            foreach (SeedCard c in Cards) c.line.text = "씨앗 " + plants.Seeds.GetSeeds(c.plant.id) + "개";
            // 튜토리얼에서는 민들레만 보여 줘요
            Arrange(p => plants.Seeds.GetSeeds(p.id) > 0 && (!TutorialState.Running || p.id == TutorialState.FirstPlant));
            buyButton.SetActive(!TutorialState.Running);
            empties = plants.EmptyPlots();
            bool many = empties.Count > 1 && !TutorialState.Running;
            oneButton.gameObject.SetActive(many);
            allButton.gameObject.SetActive(many);
            allButton.GetComponentInChildren<Text>().text = "빈 밭 모두 " + empties.Count;
            Anchor(buyButton.GetComponent<RectTransform>(), new Vector2(many ? 1f : 0.5f, 0f), new Vector2(many ? -72f : 0f, 62f));
            SetEverywhere(false);
            toastTime = 0f;
            ShowWindow(window);

            // 지난번에 보던 종류부터. 거기에 씨앗이 없으면 씨앗이 있는 종류를 보여 줘요
            PlantKind kind = Kind;
            if (!HasAny(kind))
                foreach (PlantKind k in System.Enum.GetValues(typeof(PlantKind)))
                    if (HasAny(k)) { kind = k; break; }
            SelectKind(kind);
        }

        public void Close()
        {
            plot = null;
            window.root.SetActive(false);
        }

        private void SetEverywhere(bool all)
        {
            everywhere = all;
            SetSliced(oneButton.GetComponent<Image>(), all ? disabledSprite : buttonSprite, 2f);
            SetSliced(allButton.GetComponent<Image>(), all ? buttonSprite : disabledSprite, 2f);
            OnKindChanged();
        }

        protected override void OnKindChanged()
        {
            guide.text = everywhere ? "고른 씨앗을 있는 만큼 빈 밭에 심어요" : Kind == PlantKind.Tree ? "나무는 다 자라면 정원으로 옮겨 심어요" : "심고 싶은 씨앗을 골라 주세요";
        }

        // 가게에 다녀오면 다시 이 밭의 씨앗을 골라요
        private void GoShopping()
        {
            GardenPlots.Plot target = plot;
            Close();
            shop.Open(Kind, () =>
            {
                SelectKind(shop.Kind);      // 가게에서 보던 종류를 이어서 보여 줘요
                Open(target);
            });
        }

        public void Toast(string message)
        {
            toastText.text = message;
            // 산책 중에는 조이스틱을 가리지 않게 더 위에 띄워요
            ((RectTransform)toastFade.transform).anchoredPosition = new Vector2(0f, MeadowController.Active ? 500f : QuickCareUI.Showing ? 416f : 302f);
            toastTime = Mathf.Max(2.2f, message.Length * 0.09f);    // 긴 문구는 더 오래 보여요
        }

        protected override void Update()
        {
            base.Update();
            toastTime = Mathf.Max(0f, toastTime - Time.unscaledDeltaTime);
            toastFade.alpha = Mathf.Clamp01(toastTime * 3f);
        }

        private void Pick(PlantData plant)
        {
            GardenPlots.Plot target = plot;
            Close();
            if (everywhere)
            {
                empties.Remove(target);     // 눌렀던 밭부터
                empties.Insert(0, target);
                List<PlantData> what = new List<PlantData>();
                foreach (GardenPlots.Plot p in empties) what.Add(plant);
                int n = plants.PlantMany(empties, what);
                if (n > 0) Toast(plant.displayName + " 씨앗 " + n + "개를 심었어요." + (n < empties.Count ? "\n씨앗이 더 생기면 나머지 밭에도 심어 보세요." : ""));
                return;
            }
            if (plants.TryPlant(target, plant)) Toast(plant.displayName + (plant.IsHarvestable ? " 씨앗을 심었어요." : " 씨앗을 심었어요.\n다 자라면 정원으로 옮겨 심을 수 있어요."));
        }

        protected override void Build(RectTransform canvas)
        {
            // 안내 문구
            RectTransform toast = NewRect("Toast", Safe);
            toast.sizeDelta = new Vector2(860f, 156f);
            Anchor(toast, new Vector2(0.5f, 0f), new Vector2(0f, 230f));
            Image tb = toast.gameObject.AddComponent<Image>();
            SetSliced(tb, disabledSprite, 1.8f);
            tb.raycastTarget = false;
            toastFade = toast.gameObject.AddComponent<CanvasGroup>();
            toastFade.blocksRaycasts = false;
            toastFade.alpha = 0f;
            // 어느 창이 열려 있어도 그 위에 보이게
            Canvas above = toast.gameObject.AddComponent<Canvas>();
            above.overrideSorting = true;
            above.sortingOrder = 40;
            toastText = MakeText("Text", toast, 38, TextAnchor.MiddleCenter);
            Fill(toastText.rectTransform);
            toastText.rectTransform.offsetMin = new Vector2(44f, 14f);
            toastText.rectTransform.offsetMax = new Vector2(-44f, -8f);
            FitText(toastText, 26);

            window = MakeWindow(canvas, "무엇을 심을까요?", 1046f, Close);
            guide = MakeText("Guide", window.panel, 32, TextAnchor.MiddleCenter);
            TopRow(guide.rectTransform, PanelTop + 204f, 50f, 60f);
            FitText(guide, 24);
            BuildSeedList(window.panel, PanelTop + 104f, 198f, "아직 이 종류의 씨앗이 없어요.\n[씨앗 사기]에서 만나 볼 수 있어요.");

            Button buy = MakeButton("Buy", window.panel, "씨앗 사기", pillSprite, null, new Vector2(280f, 118f));
            Anchor(buy.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 62f));
            buy.onClick.AddListener(GoShopping);
            buyButton = buy.gameObject;
            oneButton = MakeButton("One", window.panel, "이 밭만", buttonSprite, null, new Vector2(262f, 118f));
            Anchor(oneButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(72f, 62f));
            oneButton.onClick.AddListener(() => SetEverywhere(false));
            allButton = MakeButton("All", window.panel, "빈 밭 모두", disabledSprite, null, new Vector2(306f, 118f));
            Anchor(allButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(342f, 62f));
            allButton.onClick.AddListener(() => SetEverywhere(true));
            foreach (Button b in new[] { oneButton, allButton, buy })
            {
                Text t = b.GetComponentInChildren<Text>();
                FontLook.Size(t, 38);
                t.rectTransform.offsetMin = new Vector2(16f, 8f);
                t.rectTransform.offsetMax = new Vector2(-16f, 0f);
                FitText(t, 26);
            }

            foreach (PlantData plant in plants.Types)
            {
                if (plant == null) continue;
                PlantData p = plant;
                SeedCard c = AddCard(p, () => Pick(p));
                Text time = MakeText("Time", c.button.transform, 30, TextAnchor.MiddleCenter);
                time.text = "약 " + Mathf.RoundToInt(p.hoursToComplete) + "시간 · 햇살 " + p.HarvestSunshine;
                Row(time.rectTransform, 44f, 46f, 14f);
                FitText(time, 20);
            }
            Arrange(p => false);
            SelectKind(PlantKind.Flower);
        }
    }
}
