using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 찻집 창구
    //  - 거둔 것 두 가지를 고르면 몽이가 차나 간식을 만들어요. 어떤 조합도 실패하지 않아요 (TeaBook).
    //  - 만든 것은 먼저 담아 두어서, 창을 닫아도 사라지지 않아요. 다음에 와서 꺼내 건넬 수 있어요.
    //  - 친구에게는 담아 두었다가 친구 정원의 [선물하기]에서 건네요 (GiftUI).
    public class TeaUI : GardenUIBase
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private Sprite mongiSprite, letterSprite;
        [Tooltip("TeaBook.Menu와 같은 순서의 그림")]
        [SerializeField] private Sprite[] icons = new Sprite[0];

        private const float Height = 1120f, Width = 896f, Gap = 14f;

        private Window window;
        private RectTransform body;
        private GameObject near;
        private readonly List<PlantData> picked = new List<PlantData>();
        private Dish dish;
        private bool first, packed, boiling;
        private float scrolled;

        protected override int SortingOrder { get { return 13; } }
        protected override int RestingOrder { get { return 7; } }        // 초원의 단추는 산책 지도 아래에

        public Sprite IconOf(string id)
        {
            int i = TeaBook.IndexOf(id);
            return i >= 0 && i < icons.Length ? icons[i] : null;
        }

        public void ShowNear(bool on) { if (near.activeSelf != on) near.SetActive(on); }

        /// <summary>창구 창을 열어요 (TeaHouse가 화면을 가린 동안 불러요)</summary>
        public void Open()
        {
            picked.Clear();
            dish = null;
            packed = false;
            scrolled = 0f;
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
            if (boiling || TeaHouse.Busy) return;
            if (TeaHouse.Instance != null) TeaHouse.Instance.GoOut(); else Done();
        }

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
            window.title.text = boiling ? "보글보글 끓이고 있어요" : dish != null ? "" : "무엇을 넣어 볼까요?";
            if (dish != null) DrawDish(); else DrawPick();
        }

        private void DrawPick()
        {
            for (int i = 0; i < 2; i++)
            {
                RectTransform slot = NewRect("Slot", body);
                slot.sizeDelta = new Vector2(280f, 230f);
                Anchor(slot, new Vector2(0.5f, 1f), new Vector2(i == 0 ? -190f : 190f, -192f));
                SetSliced(slot.gameObject.AddComponent<Image>(), disabledSprite, 2f);
                if (i < picked.Count) Picture(slot, picked[i].GetHarvestSprite(), new Vector2(172f, 160f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f));
            }
            Text plus = MakeText("Plus", body, 70, TextAnchor.MiddleCenter);
            plus.text = "+";
            plus.color = TextSoft;
            TopRow(plus.rectTransform, 250f, 110f, 400f);

            // 담아 둔 차와 간식이 먼저, 그다음이 바구니에 있는 재료예요
            List<Dish> kept = new List<Dish>();
            foreach (Dish d in TeaBook.Menu) if (plants.Seeds.GetItem(d.id) > 0) kept.Add(d);
            List<PlantData> have = new List<PlantData>();
            foreach (PlantData p in plants.Types) if (TeaBook.CanUse(p) && plants.Seeds.GetItem(p.harvestItemId) > 0) have.Add(p);
            int total = kept.Count + have.Count;
            if (total == 0)
            {
                Words("바구니가 비어 있어요.\n정원에서 꽃이나 채소를 거두면 차를 끓일 수 있어요.", 36, 560f, 140f, TextSoft);
                return;
            }
            const int columns = 4;
            const float wide = (Width - Gap * (columns - 1)) / columns, tall = 220f;
            ScrollRect scroll = MakeItemList(body, 196f, 468f);
            scroll.horizontal = false;
            scroll.vertical = true;
            RectTransform page = NewRect("Content", scroll.viewport);
            page.anchorMin = new Vector2(0f, 1f);
            page.anchorMax = Vector2.one;
            page.pivot = new Vector2(0.5f, 1f);
            page.sizeDelta = new Vector2(0f, Mathf.Ceil(total / (float)columns) * (tall + Gap));
            page.anchoredPosition = new Vector2(0f, scrolled);
            scroll.content = page;
            for (int i = 0; i < total; i++)
            {
                Dish d = i < kept.Count ? kept[i] : null;
                PlantData p = d == null ? have[i - kept.Count] : null;
                bool on = p != null && picked.Contains(p);
                Button b = MakeButton("Item", page, null, disabledSprite, null, new Vector2(wide, tall));
                SetSliced(b.GetComponent<Image>(), on ? buttonSprite : disabledSprite, 2.2f);
                b.transition = Selectable.Transition.None;
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(i % columns * (wide + Gap), -(i / columns) * (tall + Gap)));
                Picture(b.GetComponent<RectTransform>(), d != null ? IconOf(d.id) : p.GetHarvestSprite(), new Vector2(150f, d != null ? 108f : 122f), new Vector2(0.5f, 1f), new Vector2(0f, d != null ? -18f : -24f));
                Text t = MakeText("Name", b.transform, 32, TextAnchor.MiddleCenter);
                t.text = d != null ? d.name + " " + plants.Seeds.GetItem(d.id) : p.harvestItemName + " " + plants.Seeds.GetItem(p.harvestItemId);
                Row(t.rectTransform, d != null ? 16f : 24f, d != null ? 74f : 50f, 8f);      // 차와 간식은 이름이 길어서 두 줄로
                if (d != null) FontLook.Size(t, 27);
                FitText(t, 18);
                b.onClick.AddListener(() =>
                {
                    if (boiling) return;
                    scrolled = page.anchoredPosition.y;
                    if (d != null) { dish = d; first = packed = false; }
                    else if (!picked.Remove(p))
                    {
                        if (picked.Count >= 2) picked.RemoveAt(1);
                        picked.Add(p);
                    }
                    Redraw();
                });
            }
            Button go = Big(boiling ? "잠깐만요" : picked.Count < 2 ? "두 가지를 골라 주세요" : "차 끓이기");
            go.interactable = picked.Count == 2 && !boiling;
            if (!go.interactable) SetSliced(go.GetComponent<Image>(), disabledSprite, 1.6f);
            go.onClick.AddListener(() => { if (!boiling && picked.Count == 2) StartCoroutine(Brew()); });
        }

        private IEnumerator Brew()
        {
            PlantData a = picked[0], b = picked[1];
            if (plants.Seeds.GetItem(a.harvestItemId) < 1 || plants.Seeds.GetItem(b.harvestItemId) < 1) { Redraw(); yield break; }
            plants.Seeds.TrySpendItem(a.harvestItemId, 1);
            plants.Seeds.TrySpendItem(b.harvestItemId, 1);
            Dish made = TeaBook.Brew(a, b);
            plants.Seeds.AddItem(made.id, 1);           // 먼저 담아 두어서, 게임이 꺼져도 사라지지 않아요
            List<string> met = ProgressStore.Data.metDishes;
            first = !met.Contains(made.id);
            if (first) met.Add(made.id);
            ProgressStore.Save();
            boiling = true;
            Redraw();
            AudioManager.Play(SfxId.Water);
            yield return new WaitForSecondsRealtime(1.3f);
            boiling = false;
            picked.Clear();
            dish = made;
            packed = false;
            AudioManager.Play(first ? SfxId.Discover : SfxId.Success);
            Redraw();
        }

        private void DrawDish()
        {
            Picture(body, IconOf(dish.id), new Vector2(390f, 330f), new Vector2(0.5f, 1f), new Vector2(0f, -88f));
            FitText(Words(dish.name, 52, 424f, 78f, TextDark), 30);
            FitText(Words(dish.about, 36, 502f, 56f, TextSoft), 24);
            int left = plants.Seeds.GetItem(dish.id);
            Text t = Words(packed ? "예쁘게 담아 두었어요. 친구 정원의 [선물하기]에서 건네요." : first ? "처음 만들어 봤어요. 도감 [발견]에 담았어요." : "누구에게 건넬까요?", 36, 594f, 60f, packed || first ? new Color(0.31f, 0.45f, 0.14f) : TextDark);
            FitText(t, 24);

            PetDefinition guest = TeaHouse.Instance != null ? TeaHouse.Instance.GuestToday : null;
            int n = guest != null ? 3 : 2;
            for (int i = 0; i < n; i++)
            {
                int k = guest == null && i == 1 ? 2 : i;
                string who = k == 0 ? "mongi" : k == 1 ? guest.id : "friend";
                Button b = MakeButton("Who_" + who, body, null, disabledSprite, null, new Vector2(262f, 232f));
                SetSliced(b.GetComponent<Image>(), disabledSprite, 2f);
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - (n - 1) * 0.5f) * 282f, -670f));
                Picture(b.GetComponent<RectTransform>(), k == 0 ? mongiSprite : k == 1 ? guest.IconOf(0) : letterSprite, new Vector2(140f, 132f), new Vector2(0.5f, 1f), new Vector2(0f, -26f));
                Text name = MakeText("Name", b.transform, 34, TextAnchor.MiddleCenter);
                name.text = k == 0 ? "몽이" : k == 1 ? guest.displayName : "친구";
                Row(name.rectTransform, 22f, 50f, 8f);
                FitText(name, 22);
                b.onClick.AddListener(() => Give(who));
            }
            Button me = Big(left > 0 ? dish.snack ? "내가 먹기" : "내가 마시기" : "다시 고르기");
            me.onClick.AddListener(() => Give("me"));
        }

        private void Give(string who)
        {
            if (TeaHouse.Busy || boiling) return;
            if (who == "friend") { packed = true; AudioManager.Play(SfxId.Equip); Redraw(); return; }
            if (plants.Seeds.GetItem(dish.id) <= 0) { dish = null; Redraw(); return; }
            if (TeaHouse.Instance != null) TeaHouse.Instance.Serve(dish, who);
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

        private Button Big(string label)
        {
            Button b = MakeButton("Go", body, label, buttonSprite, null, new Vector2(520f, 126f));
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 54f));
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
            Button open = MakeButton("Near", Safe, "차 끓이기", buttonSprite, null, new Vector2(340f, 132f));
            Anchor(open.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 364f));
            open.onClick.AddListener(() => { if (TeaHouse.Instance != null) TeaHouse.Instance.GoIn(); });
            near = open.gameObject;
            near.transform.SetAsFirstSibling();
            near.SetActive(false);
        }
    }
}
