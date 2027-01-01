using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 수확물 바구니: 거둔 꽃과 채소·열매를 모아 두고 나눠요.
    //  - 몽이에게: 고맙다고 인사해요. 하루에 한 번은 보답으로 씨앗을 줘요 (아직 못 만난 식물이 더 잘 나와요).
    //  - 반려동물에게: 채소·열매만. 친구마다 하루 한 번, 조금 더 친해져요. 아주 좋아하는 간식도 있어요.
    //  - 이웃에게 나누기: 햇살을 받아요.
    // 나누지 않아도 괜찮아요. 수확물은 상하지 않고 그대로 있어요.
    public class BasketUI : ListWindowUI
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private MongiTalkUI mongi;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private Sprite mongiSprite;

        private const float Height = 1290f, ListBottom = 566f, Width = 896f, Cell = 232f;
        private const float NewSeedChance = 0.6f;       // 보답 씨앗이 아직 못 만난 식물일 확률
        private const string Hello = "나누고 싶은 곳을 골라 주세요.\n그대로 모아 두어도 괜찮아요.";

        private class Friend
        {
            public Button button;
            public Image face;
            public Text name;
        }

        private Window window;
        private GameObject detail;
        private Image picture;
        private Text title, say, oneText, allText, empty;
        private Button oneButton, allButton;
        private readonly Friend[] friends = new Friend[4];      // 몽이와 반려동물 세 마리까지
        private PlantData picked;

        protected override int SortingOrder { get { return 12; } }

        /// <summary>바구니 그림이 아직 없을 때 메뉴에 대신 보여 줄 그림</summary>
        public Sprite SpareIcon
        {
            get
            {
                PlantData p = plants.TypeOfItem("carrot");
                return p != null ? p.GetHarvestSprite() : null;
            }
        }

        public void Open()
        {
            picked = null;
            page = null;
            foreach (Transform t in scroll.viewport) if (t.name == "Content") Destroy(t.gameObject);     // 맨 위부터 보여 줘요
            Redraw();
            Show(Hello);
            ShowWindow(window);
        }

        private void Close() { window.root.SetActive(false); }

        // ---------- 목록 ----------

        protected override void Redraw()
        {
            List<PlantData> have = new List<PlantData>();
            foreach (PlantData p in plants.Types) if (p != null && p.IsHarvestable && Count(p) > 0) have.Add(p);
            if (picked == null || Count(picked) <= 0) picked = have.Count > 0 ? have[0] : null;

            BeginPage();
            const int columns = 4;
            const float width = (Width - Gap * (columns - 1)) / columns;
            for (int i = 0; i < have.Count; i++)
            {
                PlantData p = have[i];
                Button b = MakeButton("Item_" + p.id, page, null, disabledSprite, null, new Vector2(width, Cell));
                SetSliced(b.GetComponent<Image>(), p == picked ? buttonSprite : disabledSprite, 2.2f);
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { picked = p; Redraw(); Show(Hello); });
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(i % columns * (width + Gap), -(i / columns) * (Cell + Gap)));
                Image icon = Picture(b.transform, p.GetHarvestSprite());
                Row(icon.rectTransform, 76f, 132f, 16f);
                Text t = MakeText("Name", b.transform, 32, TextAnchor.MiddleCenter);
                t.text = p.harvestItemName + " " + Count(p);
                Row(t.rectTransform, 28f, 46f, 10f);
                FitText(t, 20);
            }
            y = Mathf.Ceil(have.Count / (float)columns) * (Cell + Gap);
            EndPage();

            empty.gameObject.SetActive(picked == null);
            detail.SetActive(picked != null);
            if (picked != null) ShowPicked();
        }

        private int Count(PlantData p) { return plants.Seeds.GetItem(p.harvestItemId); }

        private void ShowPicked()
        {
            int n = Count(picked);
            picture.sprite = picked.GetHarvestSprite();
            title.text = picked.harvestItemName + " " + n + "개";
            oneText.text = "1개 나누기 · 햇살 " + picked.ShareSunshine;
            allText.text = "모두 나누기 · 햇살 " + picked.ShareSunshine * n;
            allButton.gameObject.SetActive(n > 1);
            Anchor(oneButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(n > 1 ? -226f : 0f, 62f));

            // 몽이 다음에 반려동물. 꽃은 몽이에게만 줘요
            List<Pet> list = new List<Pet>();
            if (picked.kind == PlantKind.Crop) foreach (Pet p in pets.Pets) if (list.Count < friends.Length - 1) list.Add(p);
            for (int i = 0; i < friends.Length; i++)
            {
                bool on = i <= list.Count;
                friends[i].button.gameObject.SetActive(on);
                if (!on) continue;
                Anchor(friends[i].button.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2((i - list.Count * 0.5f) * 226f, 190f));
                friends[i].button.onClick.RemoveAllListeners();
                friends[i].button.onClick.AddListener(AudioManager.Tap);
                if (i == 0)
                {
                    friends[i].face.sprite = mongiSprite;
                    friends[i].name.text = "몽이에게";
                    friends[i].button.onClick.AddListener(GiveMongi);
                    continue;
                }
                Pet pet = list[i - 1];
                friends[i].face.sprite = pet.Definition.IconOf(pet.Entry.color);
                friends[i].name.text = pets.NameOf(pet.Entry);
                friends[i].button.onClick.AddListener(() => GivePet(pet));
            }
        }

        private void Show(string message) { say.text = message; }

        // ---------- 나누기 ----------

        private void GiveMongi()
        {
            PlantData p = picked;
            if (p == null || !plants.Seeds.TrySpendItem(p.harvestItemId, 1)) return;
            PlantData back = null;
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (ProgressStore.Data.mongiGiftDay != today)
            {
                back = PickSeed();
                if (back != null)
                {
                    ProgressStore.Data.mongiGiftDay = today;
                    plants.Seeds.AddSeeds(back.id, 1);
                }
            }
            ProgressStore.Save();
            Close();                // 창을 닫아야 몽이가 말해요
            mongi.Thank(p.harvestItemName, back);
            if (back != null) messages.Toast("몽이에게 " + back.displayName + " 씨앗 1개를 받았어요.");
        }

        // 보답 씨앗: 꽃과 채소·열매 중에서. 아직 심어 본 적 없는 식물이 더 잘 나와요
        private PlantData PickSeed()
        {
            List<PlantData> all = new List<PlantData>(), fresh = new List<PlantData>();
            foreach (PlantData p in plants.Types)
            {
                if (p == null || !p.IsHarvestable || p.IsSpecial) continue;      // 특별한 씨앗은 거둘 때와 부탁의 답례로만, 온실 꽃은 온실에서만
                all.Add(p);
                if (!ProgressStore.Data.metPlants.Contains(p.id)) fresh.Add(p);
            }
            List<PlantData> from = fresh.Count > 0 && UnityEngine.Random.value < NewSeedChance ? fresh : all;
            return from.Count > 0 ? from[UnityEngine.Random.Range(0, from.Count)] : null;
        }

        private void GivePet(Pet pet)
        {
            PlantData p = picked;
            if (p == null || pet == null) return;
            string name = pets.NameOf(pet.Entry);
            if (!pets.WantsTreat(pet.Entry))
            {
                Show(KoreanJosa.Fill("{name:은는} 오늘 간식을 먹었어요.\n내일 또 나눠 줄 수 있어요.", name));
                return;
            }
            if (!plants.Seeds.TrySpendItem(p.harvestItemId, 1)) return;
            int reward = pets.Treat(pet, p.harvestItemId);
            string text = PetKeeper.Loves(pet.Definition.id, p.harvestItemId) ? "{name:이가} 눈을 반짝여요!\n아주 좋아하는 간식인가 봐요." : "{name:이가} 맛있게 먹었어요!\n조금 더 가까워졌어요.";
            if (reward > 0) text = "{name:과와} 가장 좋은 친구가 됐어요!\n선물로 햇살 " + reward + "을 받았어요.";
            Redraw();
            Show(KoreanJosa.Fill(text, name));
        }

        private void Share(bool all)
        {
            PlantData p = picked;
            if (p == null) return;
            int n = all ? Count(p) : 1;
            if (!plants.Seeds.TrySpendItem(p.harvestItemId, n)) return;
            int sun = p.ShareSunshine * n;
            Sunshine.Add(sun);
            ProgressStore.Save();
            Redraw();
            string text = KoreanJosa.Fill("이웃에게 {name:을를} 나눴어요.", p.harvestItemName) + "\n고맙다며 햇살 " + sun + "을 줬어요.";
            if (picked != null) Show(text);
            else messages.Toast(text);
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "수확물 바구니", Height, Close);
            MakeScroll(window.panel, ListBottom, Height - ListBottom - PanelTop - 100f);
            page = null;
            empty = MakeText("Empty", window.panel, 36, TextAnchor.MiddleCenter);
            empty.text = "아직 거둔 것이 없어요.\n다 자란 식물을 거두면 여기에 모여요.";
            Fill(empty.rectTransform);

            RectTransform d = NewRect("Detail", window.panel);
            Row(d, 0f, ListBottom, 0f);
            detail = d.gameObject;
            picture = Picture(d, null);
            picture.rectTransform.sizeDelta = new Vector2(150f, 150f);
            Anchor(picture.rectTransform, new Vector2(0f, 0f), new Vector2(76f, 392f));
            title = MakeText("Title", d, 40, TextAnchor.MiddleLeft);
            Row(title.rectTransform, 486f, 56f, 0f);
            title.rectTransform.offsetMin = new Vector2(250f, title.rectTransform.offsetMin.y);
            title.rectTransform.offsetMax = new Vector2(-70f, title.rectTransform.offsetMax.y);
            FitText(title, 26);
            say = MakeText("Say", d, 32, TextAnchor.MiddleLeft);
            say.color = TextSoft;
            Row(say.rectTransform, 386f, 100f, 0f);
            say.rectTransform.offsetMin = new Vector2(250f, say.rectTransform.offsetMin.y);
            say.rectTransform.offsetMax = new Vector2(-70f, say.rectTransform.offsetMax.y);
            FitText(say, 22);
            say.text = Hello;

            for (int i = 0; i < friends.Length; i++)
            {
                Button b = MakeButton("Friend_" + i, d, null, pillSprite, null, new Vector2(214f, 188f));
                SetSliced(b.GetComponent<Image>(), disabledSprite, 2.2f);
                Friend f = new Friend { button = b, face = Picture(b.transform, null), name = MakeText("Name", b.transform, 30, TextAnchor.MiddleCenter) };
                Row(f.face.rectTransform, 64f, 106f, 16f);
                Row(f.name.rectTransform, 22f, 42f, 10f);
                FitText(f.name, 20);
                friends[i] = f;
            }

            oneButton = Wide(d, "One", out oneText, () => Share(false));
            allButton = Wide(d, "All", out allText, () => Share(true));
            Anchor(allButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(226f, 62f));
            window.panel.Find("Close").SetAsLastSibling();
        }

        private Button Wide(RectTransform parent, string name, out Text label, UnityEngine.Events.UnityAction act)
        {
            Button b = MakeButton(name, parent, " ", buttonSprite, null, new Vector2(438f, 114f));
            SetSliced(b.GetComponent<Image>(), buttonSprite, 2f);
            b.onClick.AddListener(act);
            label = b.GetComponentInChildren<Text>();
            FontLook.Size(label, 36);
            label.rectTransform.offsetMin = new Vector2(20f, 8f);
            label.rectTransform.offsetMax = new Vector2(-20f, 0f);
            FitText(label, 24);
            return b;
        }

        private static Image Picture(Transform parent, Sprite sprite)
        {
            Image img = NewRect("Picture", parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }
    }
}
