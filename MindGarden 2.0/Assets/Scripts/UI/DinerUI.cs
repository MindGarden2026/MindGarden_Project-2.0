using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 식당의 부엌
    //  - [오늘의 손님] → 재료와 요리법 고르기 → 누구에게 낼지. 손님이 없으면 바로 재료를 골라요.
    //  - 어떻게 골라도 맛있는 요리가 돼요 (DinerBook). 채소는 넣지 않아도 돼요.
    //  - 만든 요리는 먼저 적어 두어서, 창을 닫거나 게임이 꺼져도 사라지지 않아요 (ProgressData.meal).
    public class DinerUI : GardenUIBase
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private FishBookUI fishBook;
        [SerializeField] private Sprite mongiSprite;
        [Tooltip("DinerBook.Menu와 같은 순서의 그림")]
        [SerializeField] private Sprite[] icons = new Sprite[0];

        private const float Height = 1180f, Cell = 214f, Step = 228f;

        private enum Page { Guests, Pick, Done }

        private Window window;
        private RectTransform body;
        private GameObject near;
        private Page now;
        private CatchInfo fish;
        private PlantData veg;
        private Cook how = Cook.Grill;
        private bool first;
        private float fishAt, vegAt;

        protected override int SortingOrder { get { return 13; } }
        protected override int RestingOrder { get { return 7; } }        // 초원의 단추는 산책 지도 아래에

        /// <summary>요리하는 중인지 (불판에서 김이 더 나요)</summary>
        public bool Cooking { get; private set; }

        public Sprite IconOf(MealInfo m)
        {
            int i = DinerBook.IndexOf(m);
            return i >= 0 && i < icons.Length ? icons[i] : null;
        }

        public void ShowNear(bool on) { if (near.activeSelf != on) near.SetActive(on); }

        private static MealSave Ready { get { MealSave m = ProgressStore.Data.meal; return m != null && !string.IsNullOrEmpty(m.fish) && CatchBook.Find(m.fish) != null ? m : null; } }

        /// <summary>부엌 창을 열어요 (SeaDiner가 화면을 가린 동안 불러요)</summary>
        public void Open()
        {
            fish = null;
            veg = null;
            first = false;
            fishAt = vegAt = 0f;
            now = Ready != null ? Page.Done : SeaDiner.Instance.GuestsToday().Count > 0 ? Page.Guests : Page.Pick;
            Redraw();
            ShowOthers(false);
            ShowWindow(window);
        }

        /// <summary>창을 치우고 다른 화면을 되돌려요</summary>
        public void Done()
        {
            if (!window.root.activeSelf) return;
            window.root.SetActive(false);
            ShowOthers(true);
        }

        private void Close()
        {
            if (Cooking || SeaDiner.Busy) return;
            if (SeaDiner.Instance != null) SeaDiner.Instance.GoOut(); else Done();
        }

        private void OnDisable() { Cooking = false; }

        // ---------- 그리기 ----------

        private void Redraw()
        {
            if (body != null)
            {
                body.gameObject.SetActive(false);
                Destroy(body.gameObject);
            }
            body = NewRect("Page", window.panel);
            Fill(body);
            window.panel.Find("Close").SetAsLastSibling();
            window.title.text = Cooking ? Sounds[(int)how] : now == Page.Guests ? "오늘의 손님" : now == Page.Pick ? "무엇을 만들까요?" : "";
            if (now == Page.Guests) DrawGuests(); else if (now == Page.Pick) DrawPick(); else DrawDone();
        }

        private static readonly string[] Sounds = { "지글지글 굽고 있어요", "보글보글 끓이고 있어요", "폭폭 찌고 있어요", "바삭바삭 튀기고 있어요" };

        private void DrawGuests()
        {
            List<DinerGuest> list = SeaDiner.Instance.GuestsToday();
            for (int i = 0; i < list.Count; i++)
            {
                RectTransform r = NewRect("Guest", body);
                TopRow(r, 214f + i * 204f, 186f, 62f);
                Image back = r.gameObject.AddComponent<Image>();
                SetSliced(back, disabledSprite, 2f);
                back.raycastTarget = false;
                Picture(r, list[i].kind.IconOf(0), new Vector2(138f, 138f), new Vector2(0f, 0.5f), new Vector2(30f, 3f));
                Text name = MakeText("Name", r, 40, TextAnchor.MiddleLeft), say = MakeText("Say", r, 35, TextAnchor.MiddleLeft);
                name.text = list[i].kind.displayName;
                say.text = "\"" + list[i].wish.say + "\"";
                say.color = TextSoft;
                foreach (Text t in new[] { name, say })
                {
                    TopRow(t.rectTransform, t == name ? 30f : 92f, 60f, 0f);
                    t.rectTransform.offsetMin = new Vector2(192f, t.rectTransform.offsetMin.y);
                    t.rectTransform.offsetMax = new Vector2(-30f, t.rectTransform.offsetMax.y);
                    FitText(t, 24);
                }
            }
            Row(Words("아무 요리나 내주어도 기뻐해요.\n손님을 받지 않아도 괜찮아요.", 33, 0f, 10f, TextSoft).rectTransform, 200f, 104f, 80f);
            Big("요리 시작하기", true).onClick.AddListener(() => { now = Page.Pick; Redraw(); });
        }

        private void DrawPick()
        {
            List<CatchInfo> sea = new List<CatchInfo>();
            foreach (CatchInfo c in CatchBook.All) if (plants.Seeds.GetItem(CatchBook.ItemOf(c)) > 0) sea.Add(c);
            List<PlantData> land = new List<PlantData>();
            foreach (string id in DinerBook.Vegetables)
                foreach (PlantData p in plants.Types) if (p != null && p.id == id && plants.Seeds.GetItem(p.harvestItemId) > 0) land.Add(p);
            if (sea.Count == 0)
            {
                Words("바다에서 담아 온 재료가 없어요.\n선착장 끝이나 배에서 낚시를 하고\n[바구니에 담기]를 누르면 요리할 수 있어요.", 37, 440f, 230f, TextSoft);
                return;
            }
            if (fish != null && !sea.Contains(fish)) fish = null;
            if (veg != null && !land.Contains(veg)) veg = null;

            Label("바다에서", 204f);
            RectTransform a = Strip(250f, sea.Count, fishAt, x => fishAt = x);
            for (int i = 0; i < sea.Count; i++)
            {
                CatchInfo c = sea[i];
                Item(a, i, fishBook.PictureOf(c), c.name + " " + plants.Seeds.GetItem(CatchBook.ItemOf(c)), c == fish, () => fish = c == fish ? null : c);
            }
            Label(land.Count > 0 ? "밭에서 (안 넣어도 돼요)" : "밭에서", 480f);
            if (land.Count == 0) Words("채소가 없어도 요리할 수 있어요.", 34, 580f, 60f, TextSoft);
            else
            {
                RectTransform b = Strip(526f, land.Count, vegAt, x => vegAt = x);
                for (int i = 0; i < land.Count; i++)
                {
                    PlantData p = land[i];
                    Item(b, i, p.GetHarvestSprite(), p.harvestItemName + " " + plants.Seeds.GetItem(p.harvestItemId), p == veg, () => veg = p == veg ? null : p);
                }
            }
            Label("어떻게", 756f);
            for (int i = 0; i < 4; i++)
            {
                Cook k = (Cook)i;
                Button b = MakeButton("How_" + i, body, DinerBook.CookNames[i], k == how ? buttonSprite : disabledSprite, null, new Vector2(Cell, 104f));
                SetSliced(b.GetComponent<Image>(), k == how ? buttonSprite : disabledSprite, 2f);
                b.transition = Selectable.Transition.None;
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - 1.5f) * Step, -804f));
                b.onClick.AddListener(() => { if (Cooking) return; how = k; Redraw(); });
            }
            Row(Words("어떻게 골라도 맛있는 요리가 돼요.", 33, 0f, 10f, TextSoft).rectTransform, 190f, 56f, 80f);
            Big(Cooking ? "잠깐만요" : fish == null ? "바다 재료를 골라 주세요" : "요리하기", fish != null && !Cooking).onClick.AddListener(() => { if (!Cooking && fish != null) StartCoroutine(Make()); });
        }

        private void Label(string text, float top)
        {
            Text t = MakeText("Label", body, 34, TextAnchor.MiddleLeft);
            t.text = text;
            t.color = TextSoft;
            TopRow(t.rectTransform, top, 46f, 72f);
        }

        // 옆으로 넘기는 재료 한 줄
        private RectTransform Strip(float top, int count, float at, Action<float> moved)
        {
            ScrollRect scroll = MakeItemList(body, Height - top - 216f, 216f);
            RectTransform page = NewRect("Content", scroll.viewport);
            page.anchorMin = new Vector2(0f, 0f);
            page.anchorMax = new Vector2(0f, 1f);
            page.pivot = new Vector2(0f, 0.5f);
            page.sizeDelta = new Vector2(count * Step, 0f);
            page.anchoredPosition = new Vector2(at, 0f);
            scroll.content = page;
            scroll.onValueChanged.AddListener(v => moved(page.anchoredPosition.x));
            return page;
        }

        private void Item(RectTransform page, int i, Sprite picture, string name, bool on, Action pick)
        {
            Button b = MakeButton("Item", page, null, disabledSprite, null, new Vector2(Cell, 206f));
            SetSliced(b.GetComponent<Image>(), on ? buttonSprite : disabledSprite, 2.2f);
            b.transition = Selectable.Transition.None;
            RectTransform r = b.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f);
            r.anchoredPosition = new Vector2(i * Step + 7f, 0f);
            Picture(r, picture, new Vector2(164f, 112f), new Vector2(0.5f, 1f), new Vector2(0f, -24f));
            Text t = MakeText("Name", r, 32, TextAnchor.MiddleCenter);
            t.text = name;
            Row(t.rectTransform, 20f, 48f, 8f);
            FitText(t, 20);
            b.onClick.AddListener(() =>
            {
                if (Cooking) return;
                pick();
                Redraw();
            });
        }

        private IEnumerator Make()
        {
            if (!plants.Seeds.TrySpendItem(CatchBook.ItemOf(fish), 1)) { Redraw(); yield break; }
            if (veg != null && !plants.Seeds.TrySpendItem(veg.harvestItemId, 1)) veg = null;
            MealSave made = new MealSave { fish = fish.id, veg = veg != null ? veg.id : "", how = (int)how };
            ProgressStore.Data.meal = made;             // 먼저 적어 두어서, 게임이 꺼져도 사라지지 않아요
            MealInfo info = DinerBook.Make(fish, made.veg, how);
            List<string> met = ProgressStore.Data.metMeals;
            first = !met.Contains(info.id);
            if (first) met.Add(info.id);
            ProgressStore.Save();
            Cooking = true;
            Redraw();
            AudioManager.Play(how == Cook.Grill || how == Cook.Fry ? SfxId.Sizzle : SfxId.Simmer);
            yield return new WaitForSecondsRealtime(2f);
            Cooking = false;
            fish = null;
            veg = null;
            now = Page.Done;
            AudioManager.Play(first ? SfxId.Discover : SfxId.Success);
            Redraw();
        }

        private void DrawDone()
        {
            MealSave m = Ready;
            if (m == null) { now = Page.Pick; Redraw(); return; }
            CatchInfo c = CatchBook.Find(m.fish);
            PlantData v = null;
            foreach (PlantData p in plants.Types) if (p != null && p.id == m.veg) v = p;
            MealInfo info = DinerBook.Make(c, m.veg, (Cook)m.how);
            Picture(body, IconOf(info), new Vector2(470f, 372f), new Vector2(0.5f, 1f), new Vector2(0f, -84f));
            FitText(Words(DinerBook.NameOf(info, c, v != null ? v.harvestItemName : ""), 52, 474f, 78f, TextDark), 30);
            FitText(Words(info.about, 36, 552f, 56f, TextSoft), 24);
            FitText(Words(first ? "처음 만들어 봤어요. 도감 [발견]에 담았어요." : "누구에게 낼까요?", 36, 634f, 60f, first ? new Color(0.31f, 0.45f, 0.14f) : TextDark), 24);

            List<DinerGuest> list = SeaDiner.Instance.GuestsToday();
            int n = list.Count + 1;
            float wide = n > 3 ? 216f : 262f;
            for (int i = 0; i < n; i++)
            {
                DinerGuest g = i < list.Count ? list[i] : null;
                Button b = MakeButton("Who_" + i, body, null, disabledSprite, null, new Vector2(wide, 232f));
                SetSliced(b.GetComponent<Image>(), disabledSprite, 2f);
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - (n - 1) * 0.5f) * (wide + 18f), -712f));
                Picture(b.GetComponent<RectTransform>(), g != null ? g.kind.IconOf(0) : mongiSprite, new Vector2(140f, 128f), new Vector2(0.5f, 1f), new Vector2(0f, -26f));
                Text name = MakeText("Name", b.transform, 34, TextAnchor.MiddleCenter);
                name.text = g != null ? g.kind.displayName : "몽이랑 나";
                Row(name.rectTransform, 24f, 50f, 8f);
                FitText(name, 22);
                b.onClick.AddListener(() => { if (!SeaDiner.Busy) SeaDiner.Instance.Serve(m, g); });
            }
            string line = "바다를 보며 천천히 먹어요.";
            foreach (DinerGuest g in list) if (DinerBook.Fits(g.wish, m) && (g.wish.how >= 0 || g.wish.veg != null)) { line = KoreanJosa.Fill("{name:이가} 먹고 싶어 하던 요리예요!", g.kind.displayName); break; }
            Row(FitWords(line), 100f, 56f, 80f);
        }

        private RectTransform FitWords(string text)
        {
            Text t = Words(text, 34, 0f, 10f, TextSoft);
            FitText(t, 24);
            return t.rectTransform;
        }

        // ---------- 도구 ----------

        private Text Words(string text, int size, float top, float height, Color color)
        {
            Text t = MakeText("Text", body, size, TextAnchor.MiddleCenter);
            t.text = text;
            t.color = color;
            TopRow(t.rectTransform, top, height, 80f);
            return t;
        }

        private Button Big(string label, bool on)
        {
            Button b = MakeButton("Go", body, label, buttonSprite, null, new Vector2(520f, 126f));
            SetSliced(b.GetComponent<Image>(), on ? buttonSprite : disabledSprite, 1.6f);
            b.interactable = on;
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 56f));
            FitText(b.GetComponentInChildren<Text>(), 26);
            return b;
        }

        private static void Picture(RectTransform parent, Sprite s, Vector2 size, Vector2 corner, Vector2 at)
        {
            Image img = NewRect("Picture", parent).gameObject.AddComponent<Image>();
            img.sprite = s;
            img.enabled = s != null;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            Anchor(img.rectTransform, corner, at);
        }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "", Height, Close);
            Button open = MakeButton("Near", Safe, "요리하기", buttonSprite, null, new Vector2(340f, 132f));
            Anchor(open.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 364f));
            open.onClick.AddListener(() => { if (SeaDiner.Instance != null) SeaDiner.Instance.GoIn(); });
            near = open.gameObject;
            near.transform.SetAsFirstSibling();
            near.SetActive(false);
        }
    }
}
