using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 유리 온실 안
    //  - 꽃 두 가지를 고르면 몽이가 어떤 색이 될지 귀띔해요. 이미 만난 꽃이면 이름을 바로 알려 줘요.
    //  - 심은 다음 날 새 색의 씨앗을 받아요. 창을 열 때 먼저 담아 두어서, 게임이 꺼져도 사라지지 않아요.
    //  - [꽃 쪽지]: 정원지기가 남긴 여섯 줄. 만난 꽃은 그림이 바뀌고 처음 만난 짝도 함께 보여요. 남은 수는 적지 않아요.
    public class GreenUI : GardenUIBase
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private Sprite mongiSprite, cardSprite, tapeSprite;

        private const float Height = 1216f, Width = 896f, Gap = 14f, NoteHeight = 1800f;
        private static readonly Color Green = new Color(0.31f, 0.45f, 0.14f);

        private Window window, got, note;
        private GameObject wait;
        private RectTransform waitHolder, body, gotBody, noteBody;
        private GameObject near;
        private Text nearText;
        private readonly List<PlantData> picked = new List<PlantData>();
        private float scrolled;

        protected override int SortingOrder { get { return 13; } }
        protected override int RestingOrder { get { return 7; } }        // 초원의 단추는 산책 지도 아래에

        /// <summary>꽃을 고르거나 씨앗을 받는 중인지. 그동안은 심는 자리의 꽃을 바꾸지 않아요</summary>
        public bool Choosing { get { return window.root.activeSelf || got.root.activeSelf; } }

        private static GreenHouse House { get { return GreenHouse.Instance; } }

        public void ShowNear(bool on)
        {
            if (near.activeSelf != on) near.SetActive(on);
            if (!on) return;
            string label = GreenBook.Ready ? "씨앗 받기" : GreenBook.Planted ? "꽃 보기" : "꽃 심기";
            if (nearText.text != label) nearText.text = label;
        }

        // ---------- 여닫기 ----------

        /// <summary>온실에 들어왔을 때 (GreenHouse가 화면을 가린 동안 불러요)</summary>
        public void Open()
        {
            picked.Clear();
            scrolled = 0f;
            ShowOthers(false);
            if (GreenBook.Ready) ShowGot();
            else if (GreenBook.Planted) ShowWait();
            else ShowPick();
        }

        /// <summary>창을 치우고 다른 화면을 되돌려요</summary>
        public void Done()
        {
            HideAll();
            ShowOthers(true);
        }

        private void HideAll()
        {
            window.root.SetActive(false);
            got.root.SetActive(false);
            note.root.SetActive(false);
            wait.SetActive(false);
        }

        private void Close()
        {
            if (GreenHouse.Busy) return;
            if (House != null) House.GoOut(); else Done();
        }

        private static RectTransform Fresh(RectTransform old, RectTransform panel)
        {
            if (old != null)
            {
                old.gameObject.SetActive(false);
                Destroy(old.gameObject);
            }
            RectTransform page = NewRect("Page", panel);
            Fill(page);
            return page;
        }

        // ---------- 꽃 고르기 ----------

        private void ShowPick()
        {
            HideAll();
            Redraw();
            ShowWindow(window);
        }

        private void Redraw()
        {
            body = Fresh(body, window.panel);
            window.panel.Find("Close").SetAsLastSibling();
            for (int i = 0; i < 2; i++)
            {
                RectTransform slot = NewRect("Slot", body);
                slot.sizeDelta = new Vector2(280f, 210f);
                Anchor(slot, new Vector2(0.5f, 1f), new Vector2(i == 0 ? -190f : 190f, -196f));
                SetSliced(slot.gameObject.AddComponent<Image>(), disabledSprite, 2f);
                if (i < picked.Count) Picture(slot, picked[i].GetHarvestSprite(), new Vector2(160f, 156f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f));
            }
            Text plus = Words(body, "+", 70, 244f, 110f, TextSoft);
            plus.rectTransform.offsetMin = new Vector2(400f, plus.rectTransform.offsetMin.y);
            plus.rectTransform.offsetMax = new Vector2(-400f, plus.rectTransform.offsetMax.y);
            Hint();

            Button memo = MakeButton("Note", body, "꽃 쪽지", disabledSprite, null, new Vector2(178f, 92f));
            SetSliced(memo.GetComponent<Image>(), disabledSprite, 2.4f);
            FontLook.Size(memo.GetComponentInChildren<Text>(), 35);
            Anchor(memo.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(44f, -88f));
            memo.onClick.AddListener(ShowNote);

            List<PlantData> have = new List<PlantData>();
            foreach (PlantData p in plants.Types) if (GreenBook.CanPlant(p) && plants.Seeds.GetItem(p.harvestItemId) > 0) have.Add(p);
            const int columns = 4;
            const float wide = (Width - Gap * (columns - 1)) / columns, tall = 214f;
            if (have.Count == 0) Words(body, "바구니에 꽃이 없어요.\n정원에서 꽃을 거두면 나란히 심을 수 있어요.", 36, 690f, 140f, TextSoft);
            else
            {
                ScrollRect scroll = MakeItemList(body, 196f, 448f);
                scroll.horizontal = false;
                scroll.vertical = true;
                RectTransform page = NewRect("Content", scroll.viewport);
                page.anchorMin = new Vector2(0f, 1f);
                page.anchorMax = Vector2.one;
                page.pivot = new Vector2(0.5f, 1f);
                page.sizeDelta = new Vector2(0f, Mathf.Ceil(have.Count / (float)columns) * (tall + Gap));
                page.anchoredPosition = new Vector2(0f, scrolled);
                scroll.content = page;
                for (int i = 0; i < have.Count; i++)
                {
                    PlantData p = have[i];
                    Button b = MakeButton("Item_" + p.id, page, null, disabledSprite, null, new Vector2(wide, tall));
                    SetSliced(b.GetComponent<Image>(), picked.Contains(p) ? buttonSprite : disabledSprite, 2.2f);
                    b.transition = Selectable.Transition.None;
                    Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(i % columns * (wide + Gap), -(i / columns) * (tall + Gap)));
                    Picture(b.GetComponent<RectTransform>(), p.GetHarvestSprite(), new Vector2(146f, 118f), new Vector2(0.5f, 1f), new Vector2(0f, -22f));
                    Text t = MakeText("Name", b.transform, 32, TextAnchor.MiddleCenter);
                    t.text = p.displayName + " " + plants.Seeds.GetItem(p.harvestItemId);
                    Row(t.rectTransform, 22f, 50f, 8f);
                    FitText(t, 18);
                    b.onClick.AddListener(() =>
                    {
                        if (GreenHouse.Busy) return;
                        scrolled = page.anchoredPosition.y;
                        if (!picked.Remove(p))
                        {
                            if (picked.Count >= 2) picked.RemoveAt(1);
                            picked.Add(p);
                        }
                        AudioManager.Play(SfxId.Equip);
                        if (House != null) House.Try(picked.Count > 0 ? picked[0] : null, picked.Count > 1 ? picked[1] : null);
                        Redraw();
                    });
                }
            }
            Button go = Big(body, picked.Count < 2 ? "두 가지를 골라 주세요" : "나란히 심기");
            go.interactable = picked.Count == 2;
            if (!go.interactable) SetSliced(go.GetComponent<Image>(), disabledSprite, 1.6f);
            go.onClick.AddListener(Plant);
        }

        // 고른 짝에서 무엇이 나올지: 처음 보는 꽃은 색만, 만난 꽃은 이름까지
        private void Hint()
        {
            RectTransform card = NewRect("Hint", body);
            TopRow(card, 422f, 136f, 62f);
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.9f);
            MixInfo m = picked.Count == 2 ? GreenBook.Of(picked[0].id, picked[1].id) : null;
            PlantData p = m != null ? GreenBook.Plant(plants.Types, m.id) : null;
            bool known = p != null && GreenBook.Met(m.id) != null;
            Picture(card, known ? p.GetHarvestSprite() : mongiSprite, new Vector2(104f, 104f), new Vector2(0f, 0.5f), new Vector2(26f, 3f));
            string first = m == null ? "서로 다른 꽃 두 가지를 골라 보세요." : known ? p.displayName + " 씨앗이 맺혀요." : m.hint;
            string second = m == null ? "어떤 짝이든 새 씨앗이 맺혀요." : known ? "전에 만난 꽃이에요." : "무슨 꽃이 될지는 내일 만나 봐요.";
            Line(card, first, 38, 20f, 54f, TextDark, 150f);
            Line(card, second, 30, 72f, 44f, TextSoft, 150f);
        }

        private void Plant()
        {
            if (GreenHouse.Busy || picked.Count < 2) return;
            if (!GreenBook.Put(picked[0], picked[1], plants.Seeds)) { picked.Clear(); if (House != null) House.ShowBeds(); Redraw(); return; }
            picked.Clear();
            AudioManager.Play(SfxId.Harvest);
            if (House != null)
            {
                House.ShowBeds();
                House.Shine();
            }
            ShowWait();
        }

        // ---------- 기다리기 ----------

        private void ShowWait()
        {
            HideAll();
            wait.SetActive(true);
        }

        private void BuildWait(RectTransform canvas)
        {
            RectTransform root = NewRect("Wait", canvas);
            Fill(root);
            wait = root.gameObject;
            root.gameObject.AddComponent<Image>().color = Color.clear;      // 뒤의 초원이 눌리지 않게
            waitHolder = NewRect("Safe", root);
            KeepSafe(waitHolder);
            RectTransform card = NewRect("Card", waitHolder);
            TopRow(card, 60f, 220f, 60f);
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.7f);
            Picture(card, mongiSprite, new Vector2(170f, 170f), new Vector2(0f, 0.5f), new Vector2(46f, 3f));
            Line(card, "둘이 나란히 있으니 좋아 보여요.", 40, 40f, 64f, TextDark, 240f);
            Line(card, "하룻밤 자고 나면 씨앗이 맺힐 거예요.", 32, 108f, 50f, TextSoft, 240f);
            Button go = MakeButton("Later", waitHolder, "내일 또 올게", buttonSprite, null, new Vector2(500f, 126f));
            Anchor(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 84f));
            go.onClick.AddListener(Close);
            wait.SetActive(false);
            TrackWindow(wait, Close);
        }

        // ---------- 씨앗 받기 ----------

        private void ShowGot()
        {
            HideAll();
            bool first;
            string a = GreenBook.First, b = GreenBook.Second;
            MixInfo m = GreenBook.Take(plants.Seeds, out first);
            PlantData p = m != null ? GreenBook.Plant(plants.Types, m.id) : null;
            if (p == null) { ShowPick(); return; }
            gotBody = Fresh(gotBody, got.panel);
            Picture(gotBody, p.GetHarvestSprite(), new Vector2(350f, 360f), new Vector2(0.5f, 1f), new Vector2(-60f, -84f));
            Picture(gotBody, p.GetSeedSprite(), new Vector2(150f, 175f), new Vector2(0.5f, 1f), new Vector2(190f, -262f));
            FitText(Words(gotBody, p.displayName, 56, 470f, 84f, TextDark), 34);
            PlantData main = GreenBook.Plant(plants.Types, m.of), friend = GreenBook.Plant(plants.Types, a == m.of ? b : a);
            if (main != null && friend != null) FitText(Words(gotBody, friend.displayName + "의 빛깔이 " + main.displayName + "에게 번졌어요.", 37, 562f, 60f, TextSoft), 24);
            FitText(Words(gotBody, "씨앗 " + GreenBook.SeedCount + "개를 얻었어요. 정원에 심어 보세요.", 37, 628f, 60f, TextSoft), 24);
            if (first) FitText(Words(gotBody, "처음 만난 꽃이에요. 도감에 담았어요.", 35, 698f, 56f, Green), 24);
            Button go = Big(gotBody, "고마워");
            go.onClick.AddListener(Thanks);
            ShowWindow(got);
            AudioManager.Play(first ? SfxId.Discover : SfxId.Success);
            if (House != null) House.Shine();
        }

        // 받은 뒤에는 자리를 비우고 이어서 심을 수 있어요
        private void Thanks()
        {
            if (GreenHouse.Busy) return;
            if (House != null) House.ShowBeds();
            ShowPick();
        }

        // ---------- 꽃 쪽지 ----------

        private void ShowNote()
        {
            noteBody = Fresh(noteBody, note.panel);
            Image tape = Picture(noteBody, tapeSprite, new Vector2(170f, 60f), new Vector2(0.5f, 1f), new Vector2(0f, 26f));
            tape.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 3f);
            Words(noteBody, "정원지기의 꽃 쪽지", 54, 50f, 84f, TextDark);
            const float tall = 238f;
            for (int i = 0; i < GreenBook.Mixes.Length; i++)
            {
                MixInfo m = GreenBook.Mixes[i];
                MixSave met = GreenBook.Met(m.id);
                PlantData now = GreenBook.Plant(plants.Types, met != null ? m.id : m.of);
                RectTransform row = NewRect("Row_" + m.id, noteBody);
                TopRow(row, 150f + i * tall, tall, 50f);
                if (i > 0)
                {
                    Image line = NewRect("Line", row).gameObject.AddComponent<Image>();
                    line.color = new Color(0.87f, 0.78f, 0.63f);
                    line.raycastTarget = false;
                    TopRow(line.rectTransform, 0f, 3f, 0f);
                }
                if (now != null) Picture(row, now.GetHarvestSprite(), new Vector2(180f, 196f), new Vector2(0f, 0.5f), new Vector2(6f, 0f));
                Text t = MakeText("Text", row, 40, TextAnchor.MiddleLeft);
                t.text = m.note;
                TopRow(t.rectTransform, met != null ? 20f : 56f, 126f, 0f);
                t.rectTransform.offsetMin = new Vector2(222f, t.rectTransform.offsetMin.y);
                FitText(t, 26);
                if (met == null || now == null) continue;
                Text name = MakeText("Name", row, 34, TextAnchor.MiddleLeft);
                name.text = now.displayName;
                name.color = Green;
                TopRow(name.rectTransform, 156f, 60f, 0f);
                name.rectTransform.offsetMin = new Vector2(222f, name.rectTransform.offsetMin.y);
                name.rectTransform.offsetMax = new Vector2(-300f, name.rectTransform.offsetMax.y);
                FitText(name, 22);
                for (int k = 0; k < 2; k++)
                {
                    PlantData p = GreenBook.Plant(plants.Types, k == 0 ? met.a : met.b);
                    RectTransform box = NewRect("Pair", row);
                    box.sizeDelta = new Vector2(104f, 90f);
                    Anchor(box, new Vector2(1f, 1f), new Vector2(k == 0 ? -152f : -10f, -140f));
                    SetSliced(box.gameObject.AddComponent<Image>(), disabledSprite, 3f);
                    if (p != null) Picture(box, p.GetHarvestSprite(), new Vector2(76f, 72f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f));
                }
                Text plus = MakeText("Plus", row, 40, TextAnchor.MiddleCenter);
                plus.text = "+";
                plus.color = TextSoft;
                plus.rectTransform.sizeDelta = new Vector2(38f, 60f);
                Anchor(plus.rectTransform, new Vector2(1f, 1f), new Vector2(-114f, -154f));
            }
            Button fold = Big(noteBody, "접어 두기");
            fold.onClick.AddListener(Fold);
            ShowWindow(note);
            AudioManager.Play(SfxId.PageTurn, 0f, 0.7f);
        }

        private void Fold()
        {
            note.root.SetActive(false);
            AudioManager.Play(SfxId.PageTurn, 0f, 0.5f);
        }

        // ---------- 도구 ----------

        private Text Words(RectTransform parent, string text, int size, float top, float height, Color color)
        {
            Text t = MakeText("Text", parent, size, TextAnchor.MiddleCenter);
            t.text = text;
            t.color = color;
            TopRow(t.rectTransform, top, height, 70f);
            return t;
        }

        private void Line(RectTransform card, string text, int size, float top, float height, Color color, float left)
        {
            Text t = MakeText("Line", card, size, TextAnchor.MiddleLeft);
            t.text = text;
            t.color = color;
            TopRow(t.rectTransform, top, height, 0f);
            t.rectTransform.offsetMin = new Vector2(left, t.rectTransform.offsetMin.y);
            t.rectTransform.offsetMax = new Vector2(-30f, t.rectTransform.offsetMax.y);
            FitText(t, 22);
        }

        private Button Big(RectTransform parent, string label)
        {
            Button b = MakeButton("Go", parent, label, buttonSprite, null, new Vector2(480f, 122f));
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 56f));
            FitText(b.GetComponentInChildren<Text>(), 26);
            return b;
        }

        private static Image Picture(RectTransform parent, Sprite s, Vector2 size, Vector2 corner, Vector2 at)
        {
            Image img = NewRect("Picture", parent).gameObject.AddComponent<Image>();
            img.sprite = s;
            img.enabled = s != null;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            Anchor(img.rectTransform, corner, at);
            return img;
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            BuildWait(canvas);
            window = MakeWindow(canvas, "어떤 꽃을 나란히 심을까요?", Height, Close);
            FontLook.Size(window.title, 44);
            TopRow(window.title.rectTransform, PanelTop, 76f, 226f);
            window.title.rectTransform.offsetMax = new Vector2(-150f, window.title.rectTransform.offsetMax.y);
            FitText(window.title, 28);
            got = MakeWindow(canvas, "", 1000f, Thanks);
            got.panel.Find("Close").gameObject.SetActive(false);
            note = MakeWindow(canvas, "", NoteHeight, Fold);
            note.panel.Find("Close").gameObject.SetActive(false);
            Image paper = note.panel.GetComponent<Image>();
            SetSliced(paper, cardSprite, 2f);
            paper.color = new Color(1f, 0.975f, 0.92f);

            Button open = MakeButton("Near", Safe, "꽃 심기", buttonSprite, null, new Vector2(340f, 132f));
            Anchor(open.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 364f));
            open.onClick.AddListener(() => { if (House != null) House.GoIn(); });
            near = open.gameObject;
            nearText = open.GetComponentInChildren<Text>();
            near.transform.SetAsFirstSibling();
            near.SetActive(false);
        }
    }
}
