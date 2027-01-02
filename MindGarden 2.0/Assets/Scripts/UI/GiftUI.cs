using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 선물 (친구 정원): 바구니의 수확물이나 찻집에서 담아 둔 차와 간식 한 종류를 3개까지 친구의 우편함에 넣어요.
    //  - 친구 한 명에게 하루에 한 번. 답례를 바라거나 재촉하는 표시는 만들지 않아요.
    //  - 넣기 전에 바구니에서 먼저 빼고, 넣지 못했으면 그대로 돌려놓아요.
    public class GiftUI : ListWindowUI
    {
        [SerializeField] private VisitController visit;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private GuestbookUI book;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private TeaUI tea;

        // 선물할 수 있는 것 한 가지
        private class Thing
        {
            public string id, name;
            public Sprite picture;
        }

        private const float Height = 1330f, ListBottom = 590f, Width = 896f, Cell = 232f;

        private Window window;
        private Text ask, note, empty, sendText;
        private Button send;
        private GameObject amount;
        private readonly Button[] counts = new Button[GuestbookServer.MostGift];
        private Thing picked;
        private int count = 1;
        private bool working;

        protected override int SortingOrder { get { return 13; } }

        public void Open()
        {
            if (!VisitController.Active || visit.IsMoving) return;
            picked = null;
            count = 1;
            ask.text = visit.FriendName + "에게 무엇을 줄까요?";
            page = null;
            foreach (Transform t in scroll.viewport) if (t.name == "Content") Destroy(t.gameObject);     // 맨 위부터 보여 줘요
            Redraw();
            Say(GuestbookServer.GaveToday(visit.FriendId) ? "오늘은 이미 선물했어요. 내일 또 줄 수 있어요." : "친구 한 명에게 하루에 한 번 줄 수 있어요. 답례는 하지 않아도 돼요.");
            ShowWindow(window);
        }

        private void Close() { if (!working) window.root.SetActive(false); }

        private void Say(string text) { note.text = text; }

        private int Have(Thing p) { return plants.Seeds.GetItem(p.id); }

        // ---------- 다시 그리기 ----------

        protected override void Redraw()
        {
            List<Thing> have = new List<Thing>();
            if (CloudGarden.NewPolicy) foreach (Dish d in TeaBook.Menu) have.Add(new Thing { id = d.id, name = d.name, picture = tea.IconOf(d.id) });
            foreach (PlantData p in plants.Types) if (p != null && p.IsHarvestable) have.Add(new Thing { id = p.harvestItemId, name = p.harvestItemName, picture = p.GetHarvestSprite() });
            have.RemoveAll(x => Have(x) <= 0);
            picked = picked != null ? have.Find(x => x.id == picked.id) : null;
            if (picked == null && have.Count > 0) picked = have[0];
            if (picked != null) count = Mathf.Clamp(count, 1, Mathf.Min(GuestbookServer.MostGift, Have(picked)));

            BeginPage();
            const int columns = 4;
            const float width = (Width - Gap * (columns - 1)) / columns;
            for (int i = 0; i < have.Count; i++)
            {
                Thing p = have[i];
                Button b = MakeButton("Item_" + p.id, page, null, disabledSprite, null, new Vector2(width, Cell));
                SetSliced(b.GetComponent<Image>(), p == picked ? buttonSprite : disabledSprite, 2.2f);
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { if (working) return; picked = p; Redraw(); });
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(i % columns * (width + Gap), -(i / columns) * (Cell + Gap)));
                Image icon = NewRect("Picture", b.transform).gameObject.AddComponent<Image>();
                icon.sprite = p.picture;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                Row(icon.rectTransform, 76f, 132f, 16f);
                Text t = MakeText("Name", b.transform, 32, TextAnchor.MiddleCenter);
                t.text = p.name + " " + Have(p);
                Row(t.rectTransform, 28f, 46f, 10f);
                FitText(t, 20);
            }
            y = Mathf.Ceil(have.Count / (float)columns) * (Cell + Gap);
            EndPage();
            Paint();
        }

        private void Paint()
        {
            empty.gameObject.SetActive(picked == null);
            amount.SetActive(picked != null);
            send.gameObject.SetActive(picked != null);
            if (picked == null) return;
            for (int i = 0; i < counts.Length; i++)
            {
                bool can = i < Have(picked);
                counts[i].gameObject.SetActive(can);
                SetSliced(counts[i].GetComponent<Image>(), i + 1 == count ? buttonSprite : disabledSprite, 2.2f);
            }
            sendText.text = picked.name + " " + count + "개 선물하기";
            send.interactable = !working && !GuestbookServer.GaveToday(visit.FriendId);
        }

        // ---------- 넣기 ----------

        private async void Send()
        {
            if (working || picked == null || !VisitController.Active || GuestbookServer.GaveToday(visit.FriendId)) return;
            Thing p = picked;
            int n = count;
            if (!plants.Seeds.TrySpendItem(p.id, n)) { Redraw(); return; }
            ProgressStore.Save();
            working = true;
            Paint();
            Say("우편함에 넣고 있어요.");
            GuestbookServer.GiftAnswer r = await GuestbookServer.Instance.SendGiftAsync(visit.FriendId, p.id, n);
            if (r != GuestbookServer.GiftAnswer.Ok)
            {
                plants.Seeds.AddItem(p.id, n);       // 넣지 못했으면 바구니로 돌려놓아요
                ProgressStore.Save();
            }
            if (this == null) return;
            working = false;
            Redraw();
            switch (r)
            {
                case GuestbookServer.GiftAnswer.Ok:
                    window.root.SetActive(false);
                    AudioManager.Play(SfxId.Send);
                    messages.Toast(KoreanJosa.Fill("{name:을를} 우편함에 넣었어요.", p.name + " " + n + "개"));
                    if (VisitController.Active) book.TellPosted();
                    WishNotes.Tell("gift");
                    break;
                case GuestbookServer.GiftAnswer.Pending: Say("앞에 준 선물이 아직 우편함에 있어요. 친구가 받으면 또 줄 수 있어요."); break;
                case GuestbookServer.GiftAnswer.Closed: Say("지금은 선물을 받지 않고 있어요."); break;
                default: Say("지금은 넣을 수 없어요. 인터넷을 확인해 주세요."); break;
            }
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "선물", Height, Close);
            ask = MakeText("Ask", window.panel, 35, TextAnchor.MiddleCenter);
            ask.color = TextSoft;
            TopRow(ask.rectTransform, 184f, 54f, 90f);
            FitText(ask, 24);
            MakeScroll(window.panel, ListBottom, Height - ListBottom - 254f);
            page = null;
            empty = MakeText("Empty", window.panel, 36, TextAnchor.MiddleCenter);
            empty.text = "지금은 바구니가 비어 있어요.\n다 자란 식물을 거두면 선물할 수 있어요.";
            Fill(empty.rectTransform);

            RectTransform a = NewRect("Amount", window.panel);
            Row(a, 380f, 190f, 0f);
            amount = a.gameObject;
            Text how = MakeText("How", a, 34, TextAnchor.MiddleCenter);
            how.text = "몇 개를 줄까요?";
            TopRow(how.rectTransform, 0f, 54f, 80f);
            for (int i = 0; i < counts.Length; i++)
            {
                int n = i + 1;
                Button b = MakeButton("Count_" + n, a, n + "개", disabledSprite, null, new Vector2(216f, 104f));
                b.transition = Selectable.Transition.None;
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - 1) * 232f, -66f));
                FontLook.Size(b.GetComponentInChildren<Text>(), 38);
                b.onClick.AddListener(() => { if (working) return; count = n; Paint(); });
                counts[i] = b;
            }
            note = MakeText("Note", window.panel, 31, TextAnchor.MiddleCenter);
            note.color = TextSoft;
            Row(note.rectTransform, 236f, 100f, 80f);
            FitText(note, 22);
            send = MakeButton("Send", window.panel, " ", buttonSprite, disabledSprite, new Vector2(660f, 128f));
            Anchor(send.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 66f));
            send.onClick.AddListener(Send);
            sendText = send.GetComponentInChildren<Text>();
            sendText.rectTransform.offsetMin = new Vector2(24f, 8f);
            sendText.rectTransform.offsetMax = new Vector2(-24f, 0f);
            FitText(sendText, 26);
            window.panel.Find("Close").SetAsLastSibling();
        }
    }
}
