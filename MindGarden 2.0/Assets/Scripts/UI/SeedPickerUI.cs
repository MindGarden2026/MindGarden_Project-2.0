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

        private class Card
        {
            public PlantData plant;
            public Button button;
            public Text count;
            public CanvasGroup icon;
        }

        private readonly List<Card> cards = new List<Card>();
        private GameObject window;
        private RectTransform holder;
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
                c.count.text = n > 0 ? "씨앗 " + n + "개" : "씨앗 없음";
                c.button.interactable = n > 0;
                c.icon.alpha = n > 0 ? 1f : 0.4f;
            }
            toastTime = 0f;
            holder.anchorMin = Safe.anchorMin;      // 화면 아래 홈 바에 가리지 않게
            holder.anchorMax = Safe.anchorMax;
            window.SetActive(true);
        }

        public void Close()
        {
            plot = null;
            window.SetActive(false);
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

            // 창 바깥: 누르면 닫혀요
            RectTransform root = NewRect("Window", canvas);
            Fill(root);
            window = root.gameObject;
            RectTransform shade = NewRect("Outside", root);
            Fill(shade);
            Image si = shade.gameObject.AddComponent<Image>();
            si.color = new Color(0.1f, 0.2f, 0.1f, 0.18f);
            Button sb = shade.gameObject.AddComponent<Button>();
            sb.transition = Selectable.Transition.None;
            sb.onClick.AddListener(Close);

            holder = NewRect("Safe", root);
            Fill(holder);
            RectTransform panel = MakePanel("Panel", 800f);
            panel.SetParent(holder, false);

            Text title = MakeText("Title", panel, 48, TextAnchor.MiddleCenter);
            title.text = "무엇을 심을까요?";
            TopRow(title.rectTransform, PanelTop + 4f, 72f, 170f);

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

            Button close = MakeButton("Close", panel, null, null, null, new Vector2(110f, 110f));
            close.GetComponent<Image>().sprite = closeSprite;
            close.GetComponent<Image>().type = Image.Type.Simple;
            Anchor(close.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-34f, -84f));
            close.onClick.AddListener(Close);

            int n = plants.Types.Length;
            for (int i = 0; i < n; i++)
            {
                PlantData p = plants.Types[i];
                if (p == null) continue;
                Button b = MakeButton("Seed_" + p.id, panel, null, buttonSprite, disabledSprite, new Vector2(286f, 460f));
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2((i - (n - 1) * 0.5f) * 306f, 62f));
                b.onClick.AddListener(() => Pick(p));

                RectTransform icon = NewRect("Icon", b.transform);
                Row(icon, 212f, 220f, 35f);
                Image img = icon.gameObject.AddComponent<Image>();
                img.sprite = p.GetSeedSprite();
                img.preserveAspect = true;
                img.raycastTarget = false;
                CanvasGroup g = icon.gameObject.AddComponent<CanvasGroup>();
                g.blocksRaycasts = false;

                Text name = MakeText("Name", b.transform, 42, TextAnchor.MiddleCenter);
                name.text = p.displayName;
                Row(name.rectTransform, 148f, 62f, 20f);
                FitText(name, 26);
                Text count = MakeText("Count", b.transform, 34, TextAnchor.MiddleCenter);
                Row(count.rectTransform, 94f, 52f, 20f);
                Text time = MakeText("Time", b.transform, 30, TextAnchor.MiddleCenter);
                time.text = "약 " + Mathf.RoundToInt(p.hoursToComplete) + "시간";
                Row(time.rectTransform, 44f, 46f, 20f);

                cards.Add(new Card { plant = p, button = b, count = count, icon = g });
            }
            window.SetActive(false);
        }
    }
}
