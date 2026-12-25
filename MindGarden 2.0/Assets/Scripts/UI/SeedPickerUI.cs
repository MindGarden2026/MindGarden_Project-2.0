using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 빈 밭에 심을 씨앗을 고르는 창 + 잠깐 떴다 사라지는 안내 문구
    //  - 창 바깥을 누르거나 닫기를 누르면 심지 않고 닫혀요.
    public class SeedPickerUI : GardenUIBase
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private SeedShopUI shop;

        private class Card
        {
            public PlantData plant;
            public PlantCard view;
        }

        private readonly List<Card> cards = new List<Card>();
        private Window window;
        private CanvasGroup toastFade;
        private Text toastText;
        private float toastTime;
        private GardenPlots.Plot plot;

        protected override int SortingOrder { get { return 10; } }

        public void Open(GardenPlots.Plot target)
        {
            plot = target;
            foreach (Card c in cards)
            {
                int n = plants.Seeds.GetSeeds(c.plant.id);
                c.view.line.text = n > 0 ? "씨앗 " + n + "개" : "씨앗 없음";
                c.view.button.interactable = n > 0;
                c.view.icon.alpha = n > 0 ? 1f : 0.4f;
            }
            toastTime = 0f;
            ShowWindow(window);
        }

        public void Close()
        {
            plot = null;
            window.root.SetActive(false);
        }

        // 가게에 다녀오면 다시 이 밭의 씨앗을 골라요
        private void GoShopping()
        {
            GardenPlots.Plot target = plot;
            Close();
            shop.Open(() => Open(target));
        }

        public void Toast(string message)
        {
            toastText.text = message;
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
            toastText = MakeText("Text", toast, 38, TextAnchor.MiddleCenter);
            Fill(toastText.rectTransform);
            toastText.rectTransform.offsetMin = new Vector2(44f, 14f);
            toastText.rectTransform.offsetMax = new Vector2(-44f, -8f);
            FitText(toastText, 26);

            window = MakeWindow(canvas, "무엇을 심을까요?", 940f, Close);
            RectTransform panel = window.panel;

            // 거두지 않는 식물(나무) 안내
            string treeNames = "";
            foreach (PlantData t in plants.Types)
                if (t != null && !t.IsHarvestable) treeNames += (treeNames == "" ? "" : ", ") + t.displayName;
            if (treeNames != "")
            {
                Text note = MakeText("Note", panel, 32, TextAnchor.MiddleCenter);
                note.text = treeNames + ": 다 자라면 정원으로 옮겨 심어요";
                TopRow(note.rectTransform, PanelTop + 86f, 50f, 170f);
                FitText(note, 24);
            }

            Button buy = MakeButton("Buy", panel, "씨앗 사기", pillSprite, null, new Vector2(340f, 118f));
            Anchor(buy.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 62f));
            buy.onClick.AddListener(GoShopping);

            int n = plants.Types.Length;
            for (int i = 0; i < n; i++)
            {
                PlantData p = plants.Types[i];
                if (p == null) continue;
                PlantCard c = MakePlantCard(panel, p, i, n, 198f);
                c.button.onClick.AddListener(() => Pick(p));
                Text time = MakeText("Time", c.button.transform, 30, TextAnchor.MiddleCenter);
                time.text = "약 " + Mathf.RoundToInt(p.hoursToComplete) + "시간";
                Row(time.rectTransform, 44f, 46f, 20f);
                cards.Add(new Card { plant = p, view = c });
            }
        }
    }
}
