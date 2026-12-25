using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 씨앗 가게 (1.0과 같은 규칙)
    //  - 칸을 누르면 햇살로 씨앗을 바로 1개 사요. 확인 창은 없어요.
    //  - 햇살이 모자라면 안내만 나오고 아무것도 줄지 않아요.
    //  - 값이 0인 식물은 진열하지 않아요 (PlantData의 Seed Price).
    // 여는 곳: 왼쪽 아래 [씨앗 가게], 씨앗 고르기 창의 [씨앗 사기]
    public class SeedShopUI : GardenUIBase
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private Sprite sunSprite;

        private const string Guide = "누르면 씨앗을 1개 사요";

        private class Item
        {
            public PlantData plant;
            public PlantCard card;
            public CanvasGroup price;
        }

        private readonly List<Item> items = new List<Item>();
        private Window window;
        private Text message;
        private Action onClosed;

        protected override int SortingOrder { get { return 12; } }

        /// <summary>가게를 열어요. closed는 닫힌 뒤에 불러요 (씨앗 고르기 창으로 돌아갈 때).</summary>
        public void Open(Action closed = null)
        {
            onClosed = closed;
            message.text = Guide;
            Refresh();
            ShowWindow(window);
        }

        private void Close()
        {
            window.root.SetActive(false);
            Action act = onClosed;
            onClosed = null;
            if (act != null) act();
        }

        private void Buy(PlantData plant)
        {
            message.text = plants.TryBuySeed(plant)
                ? plant.displayName + " 씨앗을 1개 샀어요"
                : "아직 햇살이 부족해요. 물을 주거나 수확하면 모여요";
            Refresh();
        }

        private void Refresh()
        {
            foreach (Item i in items)
            {
                i.card.line.text = "가진 씨앗 " + plants.Seeds.GetSeeds(i.plant.id) + "개";
                i.price.alpha = Sunshine.Amount >= i.plant.seedPrice ? 1f : 0.45f;
            }
        }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "씨앗 가게", 800f, Close);
            message = MakeText("Message", window.panel, 32, TextAnchor.MiddleCenter);
            TopRow(message.rectTransform, PanelTop + 86f, 50f, 60f);
            FitText(message, 24);

            List<PlantData> sold = new List<PlantData>();
            foreach (PlantData p in plants.Types) if (p != null && p.seedPrice > 0) sold.Add(p);
            for (int i = 0; i < sold.Count; i++)
            {
                PlantData p = sold[i];
                Item item = new Item { plant = p, card = MakePlantCard(window.panel, p, i, sold.Count, 62f) };
                item.card.button.onClick.AddListener(() => Buy(p));

                // 맨 아랫줄: 해 그림 + 가격
                RectTransform price = NewRect("Price", item.card.button.transform);
                Row(price, 36f, 56f, 20f);
                item.price = price.gameObject.AddComponent<CanvasGroup>();
                item.price.blocksRaycasts = false;
                RectTransform sun = NewRect("Sun", price);
                sun.anchorMin = sun.anchorMax = new Vector2(0.5f, 0.5f);
                sun.sizeDelta = new Vector2(54f, 54f);
                sun.anchoredPosition = new Vector2(-28f, 0f);
                Image si = sun.gameObject.AddComponent<Image>();
                si.sprite = sunSprite;
                si.raycastTarget = false;
                Text cost = MakeText("Cost", price, 42, TextAnchor.MiddleLeft);
                cost.text = p.seedPrice.ToString();
                Fill(cost.rectTransform);
                cost.rectTransform.offsetMin = new Vector2(132f, 0f);
                items.Add(item);
            }
        }
    }
}
