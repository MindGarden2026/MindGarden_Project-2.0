using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 도감 (1.0과 같은 규칙)
    //  - [식물] 심어 본 식물만 보여요. 누르면 소개, 자라는 모습 4단계, 씨앗과 수확물을 볼 수 있어요.
    //  - [친구들] 함께 지내 본 반려동물 종류와 정원에 들른 손님만 보여요. 호감도는 여기 나오지 않아요.
    //  - [발견] 산책길에서 주워 본 물건과 연못에서 만난 물고기, 찻집에서 만들어 본 차와 간식만 보여요.
    //  - [물건] 가지고 있는 정원 가구, 방 가구, 꾸미기만 보여요.
    //  - [특별한 식물] 씨앗을 만난 것만 보여요. 남은 것이 있으면 몽이가 어디서 만날지 귀띔해 줘요.
    //  - [온실에서 만난 꽃] 온실에서 씨앗을 얻은 꽃만 보여요. 누르면 처음 만난 짝도 볼 수 있어요.
    //  - "다 모아야 한다"는 부담이 없도록 모은 개수(3/18), 완성 보상, 빈칸은 만들지 않아요. 만나면 조용히 생겨요.
    public class CodexUI : GardenUIBase
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private ShopKeeper keeper;
        [SerializeField] private WalkFinds finds;
        [SerializeField] private GardenGuests guests;
        [SerializeField] private PondFish fish;
        [SerializeField] private TeaUI tea;
        [SerializeField] private DinerUI diner;

        private static readonly string[] TabNames = { "식물", "친구들", "발견", "물건" };
        private static readonly string[] KindNames = { "꽃", "채소·열매", "나무" };     // PlantKind 순서
        private static readonly string[] StageNames = { "씨앗", "새싹", "성장", "완성" };
        private static readonly string[] EmptyTexts =
        {
            "아직 도감이 비어 있어요.\n씨앗을 심으면 이곳에 천천히 채워져요.",
            "아직 만난 친구가 없어요.\n[반려동물]에서 만나거나, 정원에 놀러 오기도 해요.",
            "아직 주운 것이 없어요.\n산책길에서 반짝이는 것을 만나 보세요.",
            "아직 가진 물건이 없어요.",
        };

        private const float Height = 1520f, Width = 896f, Gap = 14f;

        private Window window;
        private readonly Image[] tabs = new Image[TabNames.Length];
        private GameObject listView, detailView;
        private ScrollRect scroll;
        private Text empty;
        private RectTransform page;     // 지금 탭의 내용. 탭을 바꿀 때마다 새로 채워요
        private float y;                // 위에서부터 채워 내려온 거리

        // 식물 한 가지 보기
        private Image picture, seedPicture, harvestPicture;
        private readonly Image[] stages = new Image[PlantData.StageCount];
        private Text facts, about, harvestName, treeText;
        private const float PairHeight = 268f;
        private RectTransform lower, pairView;
        private readonly Image[] pairPictures = new Image[2];
        private Text pairName;

        protected override int SortingOrder { get { return 18; } }

        public void Open()
        {
            SelectTab(0);
            ShowWindow(window);
        }

        private void Close() { window.root.SetActive(false); }

        private void SelectTab(int index)
        {
            ShowList();
            for (int i = 0; i < tabs.Length; i++) SetSliced(tabs[i], i == index ? buttonSprite : disabledSprite, 2.4f);

            if (page != null)
            {
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
            }
            page = NewRect("Content", scroll.viewport);
            page.anchorMin = new Vector2(0f, 1f);
            page.anchorMax = Vector2.one;
            page.pivot = new Vector2(0.5f, 1f);
            y = 0f;
            if (index == 0) FillPlants();
            else if (index == 1) FillPets();
            else if (index == 2) FillFinds();
            else FillItems();
            page.sizeDelta = new Vector2(0f, y);
            page.anchoredPosition = Vector2.zero;
            scroll.StopMovement();
            scroll.content = page;
            empty.text = EmptyTexts[index];
            empty.gameObject.SetActive(y <= 0f);
        }

        // ---------- 식물 ----------

        private void FillPlants()
        {
            List<string> met = ProgressStore.Data.metPlants;
            FillRare(met.Count > 0);
            List<PlantData> mixes = new List<PlantData>();
            foreach (PlantData p in plants.Types) if (p != null && p.IsMix && GreenBook.Met(p.id) != null) mixes.Add(p);
            if (mixes.Count > 0)
            {
                Header("온실에서 만난 꽃");
                PlantGrid(mixes);
            }
            for (int k = 0; k < KindNames.Length; k++)
            {
                List<PlantData> list = new List<PlantData>();
                foreach (PlantData p in plants.Types)
                    if (p != null && !p.IsSpecial && (int)p.kind == k && met.Contains(p.id)) list.Add(p);
                if (list.Count == 0) continue;
                Header(KindNames[k]);
                PlantGrid(list);
            }
        }

        private void PlantGrid(List<PlantData> list)
        {
            Grid(list.Count, 3, 304f, (i, size) =>
            {
                PlantData p = list[i];
                Button b = MakeButton("Plant_" + p.id, page, null, disabledSprite, null, size);
                b.onClick.AddListener(() => ShowPlant(p));
                Fill(b.transform, p.GetSprite(PlantData.StageCount - 1), p.displayName, 76f, 200f, 38);
                return b.GetComponent<RectTransform>();
            });
        }

        [SerializeField] private Sprite mongiSprite;

        // 만난 특별한 식물과, 아직 못 만난 것 하나의 귀띔 (날마다 바뀌어요)
        private void FillRare(bool started)
        {
            if (!started) return;
            List<PlantData> found = new List<PlantData>(), left = new List<PlantData>();
            foreach (PlantData p in plants.Types) if (p != null && p.IsRare) (RareSeeds.Met(p) ? found : left).Add(p);
            if (found.Count + left.Count == 0) return;
            Header("특별한 식물");
            if (found.Count > 0) PlantGrid(found);
            if (left.Count == 0) return;
            y -= found.Count > 0 ? 14f : 0f;
            RectTransform card = NewRect("Hint", page);
            TopRow(card, y, 160f, 0f);
            y += 160f + Gap + 14f;
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            Image face = MakeImage("Mongi", card);
            face.sprite = mongiSprite;
            face.rectTransform.sizeDelta = new Vector2(112f, 112f);
            Anchor(face.rectTransform, new Vector2(0f, 0.5f), new Vector2(34f, 3f));
            Text t = MakeText("Text", card, 35, TextAnchor.MiddleLeft);
            t.text = left[System.DateTime.Now.DayOfYear % left.Count].rareHint;
            Fill(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(172f, 18f);
            t.rectTransform.offsetMax = new Vector2(-32f, -14f);
            FitText(t, 24);
        }

        private void ShowPlant(PlantData p)
        {
            window.title.text = p.displayName;
            picture.sprite = p.GetSprite(PlantData.StageCount - 1);
            facts.text = (p.IsRare ? "특별한 " : p.IsMix ? "온실에서 만난 " : "") + KindNames[(int)p.kind] + " · 자라는 데 약 " + Mathf.Max(1, Mathf.RoundToInt(p.hoursToComplete)) + "시간 · 햇살 " + p.HarvestSunshine;
            about.text = p.description.Replace(". ", ".\n");     // 한 문장씩 줄을 바꿔요
            for (int i = 0; i < stages.Length; i++) stages[i].sprite = p.GetSprite(i);
            seedPicture.sprite = p.seedPicture != null ? p.seedPicture : p.GetSeedSprite();

            // 나무는 거두지 않아서 수확물 대신 안내를 보여요
            bool harvest = p.IsHarvestable;
            harvestPicture.gameObject.SetActive(harvest);
            harvestName.gameObject.SetActive(harvest);
            treeText.gameObject.SetActive(!harvest);
            if (harvest)
            {
                harvestPicture.sprite = p.GetHarvestSprite();
                harvestName.text = p.harvestItemName;
            }
            ShowPair(p.IsMix ? GreenBook.Met(p.id) : null);
            listView.SetActive(false);
            detailView.SetActive(true);
        }

        // 온실 꽃: 처음 만난 짝을 보여 주고, 그만큼 창을 늘려요
        private void ShowPair(MixSave pair)
        {
            pairView.gameObject.SetActive(pair != null);
            Row(window.panel, 30f, pair != null ? Height + PairHeight : Height, 30f);
            lower.offsetMin = lower.offsetMax = new Vector2(0f, pair != null ? -PairHeight : 0f);
            if (pair != null)
            {
                PlantData a = GreenBook.Plant(plants.Types, pair.a), b = GreenBook.Plant(plants.Types, pair.b);
                pairPictures[0].sprite = a != null ? a.GetHarvestSprite() : null;
                pairPictures[1].sprite = b != null ? b.GetHarvestSprite() : null;
                pairName.text = a != null && b != null ? KoreanJosa.Fill("{name:과와} ", a.displayName) + b.displayName : "";
            }
            if (window.root.activeSelf) ShowWindow(window);      // 낮은 화면에서는 창을 다시 맞춰요
        }

        private void ShowList()
        {
            if (pairView != null) ShowPair(null);
            window.title.text = "도감";
            detailView.SetActive(false);
            listView.SetActive(true);
        }

        // ---------- 친구들 ----------

        private void FillPets()
        {
            List<string> met = ProgressStore.Data.metPets;
            List<PetDefinition> came = guests.Met();
            bool titled = came.Count == 0;          // 손님이 없으면 나눌 것이 없어서 제목도 없어요
            foreach (PetDefinition d in pets.Catalog.pets)
            {
                if (d == null || !met.Contains(d.id)) continue;
                if (!titled) Header("함께 지낸 친구");
                titled = true;
                List<string> names = new List<string>();
                int color = 0;
                foreach (PetEntry e in keeper.Shop.Data.pets)
                {
                    if (e.defId != d.id) continue;
                    if (names.Count == 0) color = e.color;      // 처음 만난 친구의 털 색
                    names.Add(pets.NameOf(e));
                }

                FriendCard(d, color, names.Count > 0 ? "함께 지내는 친구: " + string.Join(", ", names) : "");
            }
            if (came.Count == 0) return;
            if (y > 0f) y += 14f;
            Header("정원에 들른 손님");
            foreach (PetDefinition d in came) FriendCard(d, 0, GardenGuests.InfoOf(d.id).likes);
        }

        private void FriendCard(PetDefinition d, int color, string more)
        {
            RectTransform card = NewRect("Pet_" + d.id, page);
            TopRow(card, y, 264f, 0f);
            y += 264f + Gap;
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            Image icon = MakeImage("Icon", card);
            icon.sprite = d.IconOf(color);
            RectTransform r = icon.rectTransform;
            r.sizeDelta = new Vector2(208f, 208f);
            Anchor(r, new Vector2(0f, 0.5f), new Vector2(32f, 4f));
            CardLine(card, d.displayName, 44, 34f, 62f);
            CardLine(card, d.profileText, 34, 100f, 56f);
            if (more.Length > 0) CardLine(card, more, 30, 162f, 60f);
        }

        private void CardLine(Transform card, string text, int size, float top, float height)
        {
            Text t = MakeText("Line", card, size, TextAnchor.MiddleLeft);
            t.text = text;
            TopRow(t.rectTransform, top, height, 0f);
            t.rectTransform.offsetMin = new Vector2(268f, t.rectTransform.offsetMin.y);
            t.rectTransform.offsetMax = new Vector2(-32f, t.rectTransform.offsetMax.y);
            FitText(t, 24);
        }

        // ---------- 발견 ----------

        private void FillFinds()
        {
            FindGroup("초원에서", false);
            FindGroup("바닷가에서", true);
            bool titled = false;
            for (int i = 0; i < DreamBook.Fish.Length; i++)
            {
                FishInfo f = DreamBook.Fish[i];
                if (!ProgressStore.Data.metFish.Contains(f.id)) continue;
                if (!titled) Header("연못에서");
                titled = true;
                FindCard("Fish_" + f.id, fish.IconOf(i), f.name, f.about);
            }
            if (titled) y += 14f;
            titled = false;
            foreach (Dish d in TeaBook.Menu)
            {
                if (!ProgressStore.Data.metDishes.Contains(d.id)) continue;
                if (!titled) Header("찻집에서");
                titled = true;
                FindCard(d.id, tea.IconOf(d.id), d.name, d.about);
            }
            if (titled) y += 14f;
            titled = false;
            foreach (MealInfo m in DinerBook.Menu)
            {
                if (!ProgressStore.Data.metMeals.Contains(m.id)) continue;
                if (!titled) Header("식당에서");
                titled = true;
                FindCard(m.id, diner.IconOf(m), m.name, m.about);
            }
        }

        private void FindCard(string id, Sprite picture, string title, string text)
        {
            RectTransform card = NewRect(id, page);
            TopRow(card, y, 236f, 0f);
            y += 236f + Gap;
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            Image icon = MakeImage("Icon", card);
            icon.sprite = picture;
            icon.rectTransform.sizeDelta = new Vector2(176f, 176f);
            Anchor(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(46f, 4f));
            CardLine(card, title, 42, 30f, 60f);
            CardLine(card, text, 32, 92f, 110f);
        }

        private void FindGroup(string title, bool beach)
        {
            List<string> met = ProgressStore.Data.metFinds;
            bool titled = false;
            for (int i = 0; i < WalkFinds.Book.Length; i++)
            {
                FindInfo f = WalkFinds.Book[i];
                if (f.beach != beach || !met.Contains(f.id)) continue;
                if (!titled) Header(title);
                titled = true;
                FindCard("Find_" + f.id, finds.IconOf(i), f.name, f.about);
            }
            if (titled) y += 14f;
        }

        // ---------- 물건 ----------

        private void FillItems()
        {
            PlayerShop shop = keeper.Shop;
            List<ShopItem> garden = new List<ShopItem>(), room = new List<ShopItem>(), covers = new List<ShopItem>(), wear = new List<ShopItem>(), mongi = new List<ShopItem>();
            foreach (ShopItem item in keeper.Catalog.items)
            {
                if (item == null || string.IsNullOrEmpty(item.id)) continue;
                if (item.kind == ShopItemKind.Avatar)
                {
                    // 피부색과 머리 색은 물건이 아니라서 빼요
                    if (item.slot != AvatarSlot.Skin && item.slot != AvatarSlot.HairColor && shop.IsOwned(item.id)) wear.Add(item);
                }
                else if (item.kind == ShopItemKind.Mongi)
                {
                    if (shop.IsOwned(item.id)) mongi.Add(item);
                }
                else if (item.kind == ShopItemKind.Wallpaper || item.kind == ShopItemKind.Floor)
                {
                    if (shop.IsOwned(item.id)) covers.Add(item);
                }
                else if (shop.FurnitureOwnedCount(item.id) > 0 || shop.FurniturePlacedCount(item.id) > 0)
                    (item.kind == ShopItemKind.Furniture ? garden : room).Add(item);
            }
            garden.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            room.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            covers.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : a.sortOrder.CompareTo(b.sortOrder));
            wear.Sort((a, b) => a.slot != b.slot ? a.slot.CompareTo(b.slot) : a.sortOrder.CompareTo(b.sortOrder));
            mongi.Sort((a, b) => a.mongiSlot != b.mongiSlot ? a.mongiSlot.CompareTo(b.mongiSlot) : a.sortOrder.CompareTo(b.sortOrder));
            Section("정원 가구", garden);
            Section("방 가구", room);
            Section("벽지와 바닥", covers);
            Section("꾸미기", wear);
            Section("몽이 꾸미기", mongi);
        }

        private void Section(string title, List<ShopItem> list)
        {
            if (list.Count == 0) return;
            Header(title);
            Grid(list.Count, 4, 236f, (i, size) =>
            {
                RectTransform r = NewRect("Item_" + list[i].id, page);
                r.sizeDelta = size;
                SetSliced(r.gameObject.AddComponent<Image>(), disabledSprite, 2.2f);
                Fill(r, list[i].IconOrLayer, list[i].displayName, 64f, 146f, 30);
                return r;
            });
        }

        // ---------- 목록 채우기 ----------

        private void Header(string title)
        {
            Text t = MakeText("Header", page, 38, TextAnchor.MiddleLeft);
            t.text = title;
            TopRow(t.rectTransform, y, 66f, 10f);
            y += 74f;
        }

        // 칸을 columns개씩 줄지어 놓아요. make는 칸 하나를 만들어 돌려줘요
        private void Grid(int count, int columns, float height, System.Func<int, Vector2, RectTransform> make)
        {
            float width = (Width - Gap * (columns - 1)) / columns;
            for (int i = 0; i < count; i++)
            {
                RectTransform r = make(i, new Vector2(width, height));
                Anchor(r, new Vector2(0f, 1f), new Vector2(i % columns * (width + Gap), -y - i / columns * (height + Gap)));
            }
            y += Mathf.Ceil(count / (float)columns) * (height + Gap) + 14f;
        }

        // 그림과 이름
        private void Fill(Transform cell, Sprite sprite, string label, float bottom, float height, int size)
        {
            Image icon = MakeImage("Icon", cell);
            icon.sprite = sprite;
            Row(icon.rectTransform, bottom, height, 18f);
            Text t = MakeText("Name", cell, size, TextAnchor.MiddleCenter);
            t.text = label;
            Row(t.rectTransform, 34f, bottom - 32f, 14f);
            FitText(t, 22);
        }

        private static Image MakeImage(string name, Transform parent)
        {
            Image img = NewRect(name, parent).gameObject.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "도감", Height, Close);
            RectTransform list = NewRect("ListView", window.panel), detail = NewRect("DetailView", window.panel);
            Fill(list);
            Fill(detail);
            listView = list.gameObject;
            detailView = detail.gameObject;
            BuildList(list);
            BuildDetail(detail);
            window.panel.Find("Close").SetAsLastSibling();
            ShowList();
        }

        private void BuildList(RectTransform p)
        {
            const float tabStep = 226f;
            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                Button t = MakeButton("Tab_" + i, p, TabNames[i], disabledSprite, null, new Vector2(tabStep - 12f, 90f));
                Anchor(t.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - (TabNames.Length - 1) * 0.5f) * tabStep, -PanelTop - 104f));
                t.transition = Selectable.Transition.None;
                FontLook.Size(t.GetComponentInChildren<Text>(), 36);
                t.onClick.AddListener(() => SelectTab(index));
                tabs[i] = t.GetComponent<Image>();
            }

            scroll = MakeItemList(p, 62f, Height - PanelTop - 214f - 62f);
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 40f;
            empty = MakeText("Empty", scroll.viewport, 36, TextAnchor.MiddleCenter);
            Fill(empty.rectTransform);
        }

        private void BuildDetail(RectTransform p)
        {
            Button back = MakeButton("Back", p, "목록", disabledSprite, null, new Vector2(156f, 92f));
            SetSliced(back.GetComponent<Image>(), disabledSprite, 2.4f);
            FontLook.Size(back.GetComponentInChildren<Text>(), 36);
            Anchor(back.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(62f, -PanelTop - 2f));
            back.onClick.AddListener(ShowList);

            picture = MakeImage("Picture", p);
            TopRow(picture.rectTransform, 190f, 400f, 62f);
            facts = MakeText("Facts", p, 32, TextAnchor.MiddleCenter);
            facts.color = TextSoft;
            TopRow(facts.rectTransform, 602f, 48f, 62f);
            about = MakeText("About", p, 38, TextAnchor.MiddleCenter);
            TopRow(about.rectTransform, 656f, 130f, 80f);
            FitText(about, 28);

            pairView = NewRect("Pair", p);
            Fill(pairView);
            Label(pairView, "나란히 심은 꽃", 800f);
            RectTransform card = NewRect("Card", pairView);
            TopRow(card, 862f, 190f, 62f);
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.9f);
            for (int i = 0; i < 2; i++)
            {
                pairPictures[i] = MakeImage("Flower", card);
                pairPictures[i].rectTransform.sizeDelta = new Vector2(140f, 140f);
                Anchor(pairPictures[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(64f + i * 226f, 4f));
            }
            Text plus = MakeText("Plus", card, 60, TextAnchor.MiddleCenter);
            plus.text = "+";
            plus.color = TextSoft;
            plus.rectTransform.sizeDelta = new Vector2(70f, 90f);
            Anchor(plus.rectTransform, new Vector2(0f, 0.5f), new Vector2(212f, 4f));
            pairName = MakeText("Name", card, 38, TextAnchor.MiddleLeft);
            Text small = MakeText("Small", card, 30, TextAnchor.MiddleLeft);
            small.text = "처음 만난 짝이에요";
            small.color = TextSoft;
            foreach (Text t in new[] { pairName, small })
            {
                TopRow(t.rectTransform, t == pairName ? 36f : 98f, 56f, 0f);
                t.rectTransform.offsetMin = new Vector2(468f, t.rectTransform.offsetMin.y);
                t.rectTransform.offsetMax = new Vector2(-28f, t.rectTransform.offsetMax.y);
                FitText(t, 22);
            }
            pairView.gameObject.SetActive(false);

            lower = NewRect("Lower", p);
            Fill(lower);
            p = lower;
            Label(p, "자라는 모습", 800f);
            const float w = (Width - Gap * 3f) / 4f;
            for (int i = 0; i < stages.Length; i++)
            {
                stages[i] = Box(p, "Stage_" + i, i * (w + Gap), 862f, w, 262f);
                BoxName(stages[i], StageNames[i]);
            }

            Label(p, "씨앗과 수확물", 1140f);
            const float half = (Width - Gap) / 2f;
            seedPicture = Box(p, "Seed", 0f, 1202f, half, 252f);
            BoxName(seedPicture, "씨앗");
            harvestPicture = Box(p, "Harvest", half + Gap, 1202f, half, 252f);
            harvestName = BoxName(harvestPicture, "");
            treeText = MakeText("Tree", harvestPicture.transform.parent, 34, TextAnchor.MiddleCenter);
            treeText.text = "다 자라면 거두지 않고\n정원으로 옮겨 심어요";
            Fill(treeText.rectTransform);
        }

        private void Label(RectTransform p, string text, float top)
        {
            Text t = MakeText("Label", p, 36, TextAnchor.MiddleLeft);
            t.text = text;
            TopRow(t.rectTransform, top, 56f, 72f);
        }

        // 그림 칸 하나 (left: 목록 왼쪽 끝에서부터, top: 패널 위에서부터)
        private Image Box(RectTransform p, string name, float left, float top, float width, float height)
        {
            RectTransform r = NewRect(name, p);
            r.sizeDelta = new Vector2(width, height);
            Anchor(r, new Vector2(0f, 1f), new Vector2(62f + left, -top));
            Image back = r.gameObject.AddComponent<Image>();
            SetSliced(back, disabledSprite, 2.2f);
            back.raycastTarget = false;
            Image img = MakeImage("Picture", r);
            Row(img.rectTransform, 66f, height - 88f, 16f);
            return img;
        }

        private Text BoxName(Image picture, string text)
        {
            Text t = MakeText("Name", picture.transform.parent, 32, TextAnchor.MiddleCenter);
            t.text = text;
            Row(t.rectTransform, 22f, 44f, 12f);
            FitText(t, 22);
            return t;
        }
    }
}
