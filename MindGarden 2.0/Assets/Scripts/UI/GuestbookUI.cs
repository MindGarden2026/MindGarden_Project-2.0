using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 방명록 화면 둘 (수확물 선물을 넣는 화면은 GiftUI.cs)
    //  - 인사 남기기 (친구 정원): 정해진 문구 하나와 스티커 하나. 스티커는 안 붙여도 돼요.
    //  - 우편함 (내 정원): 받은 인사와 수확물 선물을 새것부터. 선물은 [받기]를 누르면 바구니로 가요. 하나씩 또는 읽은 것을 모두 지우거나, 불편하면 차단하고 신고할 수 있어요.
    //  - 정원지기가 나에게 보낸 선물은 맨 위에 보여요.
    //  - 우편함의 [정원 소식]에서는 업데이트와 점검 소식을 읽어요 (NewsUI.cs). 친구 기능이 꺼져 있어도 볼 수 있어요.
    //  - [내 편지]에는 예전의 내가 쓴 편지가 도착해요 (LetterUI.cs).
    //  - 답장을 재촉하거나 몇 장을 받았는지 세어 보여 주지 않아요.
    public class GuestbookUI : GardenUIBase
    {
        [SerializeField] private GuestbookCatalog catalog;
        [SerializeField] private VisitController visit;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private TeaUI tea;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private NewsUI news;
        [SerializeField] private LetterUI letters;

        private static readonly string[] TabNames = { "받은 인사", "정원 소식", "내 편지" };
        private static readonly float[] TabAt = { -1f, 1f, 0f };        // 놓는 차례: 받은 인사, 내 편지, 정원 소식
        private const float RowHeight = 92f, RowGap = 10f, Gap = 14f;

        private Window write, read, menu;
        private ScrollRect phraseScroll, readScroll;
        private RectTransform page;
        private readonly List<Image> phraseBacks = new List<Image>(), stickerBacks = new List<Image>();
        private readonly List<Button> phraseRows = new List<Button>();
        private readonly Button[] choices = new Button[3];
        private Button send, wipe;
        private Text status, readNote;
        private readonly Image[] tabs = new Image[TabNames.Length];
        private int tab;                // 0 받은 인사, 1 정원 소식, 2 내 편지
        private int phrase = -1, sticker = -1;
        private bool working;
        private string taking;          // 지금 받는 중인 선물을 보낸 사람

        /// <summary>인사나 선물을 남겼을 때</summary>
        public event Action Posted;
        public void TellPosted() { if (Posted != null) Posted(); }

        protected override int SortingOrder { get { return 13; } }

        private void OnEnable() { GuestbookServer.Instance.Changed += OnChanged; NewsBoard.Changed += OnNews; Letters.Changed += OnLetters; }
        private void OnDisable() { GuestbookServer.Instance.Changed -= OnChanged; NewsBoard.Changed -= OnNews; Letters.Changed -= OnLetters; }

        private void OnChanged() { if (read != null && read.root.activeSelf) Redraw(); }

        private void OnLetters() { if (tab == 2) OnChanged(); }

        private void OnNews()
        {
            OnChanged();
            if (tab == 1 && read != null && read.root.activeSelf) NewsBoard.MarkSeen();
        }

        // ---------- 인사 남기기 ----------

        public void OpenWrite()
        {
            if (!VisitController.Active || visit.IsMoving) return;
            phrase = sticker = -1;
            status.text = "마음에 드는 인사를 골라 주세요.";
            // 반려동물 인사는 반려동물이 있는 정원에서만 보여요
            float y = 0f;
            for (int i = 0; i < phraseRows.Count; i++)
            {
                bool show = catalog.phrases[i].id != "pets" || pets.HasGuests;
                phraseRows[i].gameObject.SetActive(show);
                if (!show) continue;
                TopRow(phraseRows[i].GetComponent<RectTransform>(), y, RowHeight, 0f);
                y += RowHeight + RowGap;
            }
            phraseScroll.content.sizeDelta = new Vector2(0f, y);
            phraseScroll.content.anchoredPosition = Vector2.zero;
            Paint();
            ShowWindow(write);
        }

        private void Paint()
        {
            for (int i = 0; i < phraseBacks.Count; i++) SetSliced(phraseBacks[i], i == phrase ? buttonSprite : disabledSprite, 2.2f);
            for (int i = 0; i < stickerBacks.Count; i++) stickerBacks[i].color = i == sticker ? Color.white : new Color(1f, 1f, 1f, 0f);
            send.interactable = phrase >= 0 && !working;
        }

        private async void Send()
        {
            if (working || phrase < 0 || !VisitController.Active) return;
            working = true;
            Paint();
            status.text = "우편함에 넣고 있어요.";
            GuestbookServer.PostAnswer r = await GuestbookServer.Instance.PostAsync(visit.FriendId, catalog.phrases[phrase].id, sticker >= 0 ? catalog.stickers[sticker].id : "");
            if (this == null) return;
            working = false;
            Paint();
            switch (r)
            {
                case GuestbookServer.PostAnswer.Ok:
                    write.root.SetActive(false);
                    if (!VisitController.Active) return;
                    AudioManager.Play(SfxId.Send);
                    messages.Toast("인사를 우편함에 넣었어요.\n다시 남기면 새 인사로 바뀌어요.");
                    if (Posted != null) Posted();
                    break;
                case GuestbookServer.PostAnswer.Closed: status.text = "지금은 인사를 받지 않고 있어요."; break;
                default: status.text = "지금은 넣을 수 없어요. 인터넷을 확인해 주세요."; break;
            }
        }

        // ---------- 받은 인사 ----------

        /// <summary>우편함을 열어요. 내 편지가 도착했으면 편지부터, 새 인사가 없는데 새 소식이 있거나, 친구 기능이 꺼져 있으면 소식부터 보여 줘요</summary>
        public void OpenRead()
        {
            bool mail = GuestbookServer.Instance.HasNew;
            Open(Letters.HasNew ? 2 : !mail && (NewsBoard.HasNew || (!ServerConfig.UseServer && NewsBoard.Items.Count > 0)) ? 1 : 0);
        }

        /// <summary>받은 인사부터 열어요</summary>
        public void OpenGreetings() { Open(0); }

        private void Open(int which)
        {
            ShowWindow(read);
            SelectTab(which);
            if (ServerConfig.UseServer) Load();
        }

        private void SelectTab(int which)
        {
            tab = which;
            Redraw();
            page.anchoredPosition = Vector2.zero;
            if (tab == 1) NewsBoard.MarkSeen();
            else if (tab == 2) Letters.MarkSeen();
            else if (GuestbookServer.Instance.Loaded) GuestbookServer.Instance.MarkSeen();
        }

        // 창을 연 채로 새 인사를 불러오고, 보여 준 다음에 읽은 것으로 해요
        private async void Load()
        {
            await GuestbookServer.Instance.RefreshAsync();
            if (this != null && read.root.activeSelf && tab == 0) GuestbookServer.Instance.MarkSeen();
        }

        private void Redraw()
        {
            GuestbookServer server = GuestbookServer.Instance;
            Vector2 at = page != null ? page.anchoredPosition : Vector2.zero;
            if (page != null)
            {
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
            }
            page = Content(readScroll);
            readScroll.content = page;
            float y = 0f;
            wipe.GetComponentInChildren<Text>().text = tab == 2 ? "몽이에게 맡긴 편지" : tab == 1 ? "읽은 소식 모두 지우기" : "읽은 인사 모두 지우기";
            NewsUI.FitList(readScroll, wipe, tab == 2 ? Letters.AnyHeld : tab == 1 ? NewsBoard.AnyDone : ServerConfig.UseServer && server.AnyDone, 1500f - PanelTop - 220f);
            for (int i = 0; i < tabs.Length; i++)
            {
                SetSliced(tabs[i], i == tab ? buttonSprite : disabledSprite, 2.4f);
                bool fresh = i != tab && (i == 0 ? server.HasNew : i == 1 ? NewsBoard.HasNew : Letters.HasNew);
                tabs[i].GetComponentInChildren<Text>().text = TabNames[i] + (fresh ? " •" : "");
            }
            if (tab == 2)
            {
                y = letters.Draw(page);
                page.sizeDelta = new Vector2(0f, y);
                page.anchoredPosition = at;
                readNote.gameObject.SetActive(y <= 0f);
                readNote.text = "아직 도착한 편지가 없어요.\n산책하다 의자에 앉으면\n나중의 나에게 편지를 쓸 수 있어요.";
                return;
            }
            if (tab == 1)
            {
                y = news.Draw(page, 0f, n =>
                {
                    read.root.SetActive(false);
                    news.Read(n, () => { ShowWindow(read); Redraw(); });
                });
                page.sizeDelta = new Vector2(0f, y);
                page.anchoredPosition = at;
                readNote.gameObject.SetActive(y <= 0f);
                readNote.text = NewsUI.Nothing;
                return;
            }
            bool on = ServerConfig.UseServer;
            List<GuestbookEntry> list = on ? server.Entries : new List<GuestbookEntry>();
            List<GiftEntry> gifts = on ? server.Gifts : new List<GiftEntry>();
            if (on) foreach (CareGift c in server.Cares) y = Care(c, y);
            int next = 0;
            foreach (GuestbookEntry e in list)
            {
                for (; next < gifts.Count && gifts[next].createdUnix >= e.createdUnix; next++) y = Gift(gifts[next], y);
                GuestbookPhrase p = catalog.FindPhrase(e.phraseId);
                if (p == null) continue;        // 새 버전에서 생긴 문구는 건너뛰어요
                Card(e, p, y);
                y += 200f + Gap;
            }
            for (; next < gifts.Count; next++) y = Gift(gifts[next], y);
            page.sizeDelta = new Vector2(0f, y);
            page.anchoredPosition = at;
            readNote.gameObject.SetActive(y <= 0f);
            readNote.text = !on ? "[친구]에서 친구 기능을 켜면\n친구들이 남긴 인사가 여기로 와요."
                : server.Failed ? "인터넷에 연결되면 인사가 보여요."
                : !server.Loaded ? "우편함을 열고 있어요."
                : GuestbookSettings.Closed ? "지금은 인사를 받지 않고 있어요.\n[친구] 창의 [내 정보]에서 바꿀 수 있어요."
                : "아직 받은 것이 없어요.\n친구가 남긴 인사와 선물이 여기에 모여요.";
        }

        private void Card(GuestbookEntry e, GuestbookPhrase p, float y)
        {
            RectTransform card = NewRect("Greeting", page);
            TopRow(card, y, 200f, 0f);
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);

            GuestbookSticker s = catalog.FindSticker(e.stickerId);
            bool pic = s != null && s.sprite != null;
            if (pic) Picture(card, s.sprite, 148f, new Vector2(0f, 0.5f), new Vector2(26f, 2f));
            float left = pic ? 194f : 44f;

            Text words = MakeText("Words", card, 38, TextAnchor.MiddleLeft);
            words.text = p.text;
            Put(words, 26f, 96f, left, 190f);
            Text from = MakeText("From", card, 29, TextAnchor.MiddleLeft);
            from.text = FriendMemoStore.Display(e.fromId, e.fromName) + " · " + DayOf(e.createdUnix);
            from.color = TextSoft;
            Put(from, 128f, 44f, left, 190f);

            Button more = MakeButton("More", card, "메뉴", pillSprite, null, new Vector2(150f, 84f));
            SetSliced(more.GetComponent<Image>(), pillSprite, 2.4f);
            FontLook.Size(more.GetComponentInChildren<Text>(), 34);
            Anchor(more.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-26f, 3f));
            more.onClick.AddListener(() => OpenMenu(e));
        }

        // 정원지기가 보낸 선물 한 칸
        private float Care(CareGift c, float y)
        {
            const float Height = 510f;
            RectTransform card = NewRect("Care", page);
            TopRow(card, y, Height, 0f);
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            GuestbookSticker heart = catalog.FindSticker("heart");
            if (heart != null && heart.sprite != null) Picture(card, heart.sprite, 104f, new Vector2(0f, 1f), new Vector2(32f, -30f));
            Text title = MakeText("Title", card, 40, TextAnchor.MiddleLeft);
            title.text = "몽이네 정원에서 보낸 선물";
            Put(title, 30f, 58f, 152f, 48f);
            Text words = MakeText("Words", card, 30, TextAnchor.MiddleLeft);
            words.text = GuestbookServer.WordsOf(c) + " · " + DayOf(c.createdUnix);
            words.color = TextSoft;
            Put(words, 88f, 46f, 152f, 48f);
            news.DrawGifts(card, 152f, c.parts);

            bool known = news.Knows(c.parts);
            string key = GiftBox.CareKey(c.id);
            Button take = MakeButton("Take", card, taking == key ? "받는 중" : known ? "받기" : "새 버전에서 받을 수 있어요", buttonSprite, disabledSprite, new Vector2(440f, 100f));
            Text t = take.GetComponentInChildren<Text>();
            FontLook.Size(t, 38);
            t.rectTransform.offsetMin = new Vector2(20f, 8f);
            t.rectTransform.offsetMax = new Vector2(-20f, 0f);
            FitText(t, 24);
            Anchor(take.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 26f));
            take.interactable = known && taking == null;
            take.onClick.AddListener(() => TakeCare(c, key));
            return y + Height + Gap;
        }

        private async void TakeCare(CareGift c, string key)
        {
            if (taking != null) return;
            taking = key;
            Redraw();
            bool ok = await GuestbookServer.Instance.TakeCareAsync(c);
            taking = null;
            if (this == null) return;       // 정원에 넣지 못했으니 다음에 우편함을 열면 다시 보여요
            if (ok)
            {
                news.Receive(key, c.parts);
                GuestbookServer.Instance.CareDone(c.id);
            }
            else messages.Toast("지금은 받을 수 없어요.\n인터넷을 확인하고 다시 눌러 주세요.");
            if (read.root.activeSelf) Redraw();
        }

        // 받은 선물 한 칸
        private float Gift(GiftEntry g, float y)
        {
            RectTransform card = NewRect("Gift", page);
            TopRow(card, y, 200f, 0f);
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            PlantData p = plants.TypeOfItem(g.itemId);
            Dish dish = TeaBook.Find(g.itemId);          // 찻집의 차와 간식은 받으면 바로 마셔요
            bool known = p != null || dish != null;
            if (known) Picture(card, dish != null ? tea.IconOf(dish.id) : p.GetHarvestSprite(), 148f, new Vector2(0f, 0.5f), new Vector2(26f, 2f));

            Text words = MakeText("Words", card, 38, TextAnchor.MiddleLeft);
            words.text = known ? KoreanJosa.Fill("{name:을를} 선물로 받았어요.", (dish != null ? dish.name : p.harvestItemName) + " " + g.count + "개") : "게임을 새로 받으면 열 수 있는 선물이에요.";
            Put(words, 26f, 96f, known ? 194f : 44f, 190f);
            Text from = MakeText("From", card, 29, TextAnchor.MiddleLeft);
            from.text = FriendMemoStore.Display(g.fromId, g.fromName) + " · " + DayOf(g.createdUnix);
            from.color = TextSoft;
            Put(from, 128f, 44f, known ? 194f : 44f, 190f);
            if (known)
            {
                Button take = MakeButton("Take", card, taking == g.fromId ? "받는 중" : dish == null ? "받기" : dish.snack ? "먹기" : "마시기", buttonSprite, null, new Vector2(150f, 84f));
                SetSliced(take.GetComponent<Image>(), buttonSprite, 2.4f);
                Text t = take.GetComponentInChildren<Text>();
                FontLook.Size(t, 34);
                t.rectTransform.offsetMin = new Vector2(8f, 6f);
                t.rectTransform.offsetMax = new Vector2(-8f, 0f);
                FitText(t, 22);
                Anchor(take.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-26f, 3f));
                take.interactable = taking == null;
                take.onClick.AddListener(() => Take(g, p));
            }
            return y + 200f + Gap;
        }

        private async void Take(GiftEntry g, PlantData p)
        {
            if (taking != null) return;
            taking = g.fromId;
            Redraw();
            GiftEntry got = await GuestbookServer.Instance.TakeGiftAsync(g);
            taking = null;
            if (got != null)
            {
                // 화면을 열어 둔 사이에 새 선물로 바뀌었을 수도 있어서, 꺼낸 것을 그대로 넣어요
                Dish dish = TeaBook.Find(got.itemId);
                if (dish != null)
                {
                    if (!ProgressStore.Data.metDishes.Contains(dish.id)) ProgressStore.Data.metDishes.Add(dish.id);
                    ProgressStore.Save();
                    if (this == null) return;
                    AudioManager.Play(SfxId.Success);
                    messages.Toast(dish.name + "\n" + (dish.snack ? "맛있게 먹었어요. " : "따뜻하게 마셨어요. ") + "마음이 폭신해졌어요.");
                    if (read.root.activeSelf) Redraw();
                    return;
                }
                PlantData real = plants != null ? plants.TypeOfItem(got.itemId) : null;
                if (plants != null) plants.Seeds.AddItem(got.itemId, got.count);
                ProgressStore.Save();
                if (this == null) return;
                AudioManager.Play(SfxId.Harvest);
                if (real != null) messages.Toast(KoreanJosa.Fill("{name:을를} 바구니에 넣었어요.", real.harvestItemName + " " + got.count + "개"));
            }
            else if (this != null) messages.Toast("지금은 받을 수 없어요.\n인터넷을 확인하고 다시 눌러 주세요.");
            if (this != null && read.root.activeSelf) Redraw();
        }

        private static string DayOf(long unix)
        {
            DateTime day = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime.Date;
            int ago = (DateTime.Now.Date - day).Days;
            return ago <= 0 ? "오늘" : ago == 1 ? "어제" : day.Month + "월 " + day.Day + "일";
        }

        private void AskWipe()
        {
            if (tab == 2) letters.OpenHeld();
            else if (tab == 1) confirm.Open(NewsUI.WipeTitle, NewsUI.WipeText, "지우기", "그대로 두기", NewsBoard.DeleteDone);
            else confirm.Open("읽은 인사를 모두 지울까요?", "되돌릴 수 없어요. 상대에게는 알리지 않아요.\n받지 않은 선물은 남겨 둬요.", "지우기", "그대로 두기", () => GuestbookServer.Instance.DeleteDone());
        }

        private void OpenMenu(GuestbookEntry e)
        {
            string who = FriendMemoStore.Display(e.fromId, e.fromName);
            menu.title.text = who;
            Pick(0, "인사 지우기", () => confirm.Open("이 인사를 지울까요?", "되돌릴 수 없어요. 상대에게는 알리지 않아요.", "지우기", "그대로 두기", () => GuestbookServer.Instance.Delete(e.fromId)));
            Pick(1, "신고하기", () => confirm.Open("이 인사를 신고할까요?", who + "\n확인할 수 있게 기록을 남겨요. 상대에게는 알리지 않아요.", "신고하기", "그대로 두기", () =>
            {
                FriendServer.Instance.Report(e.fromId, "greeting");
                messages.Toast("신고를 받았어요.");
            }));
            Pick(2, "차단하기", () => confirm.Open("차단할까요?", who + "\n서로 방문하거나 인사할 수 없어요. 상대에게는 알리지 않아요.", "차단하기", "그대로 두기", () =>
            {
                FriendServer.Instance.Block(e.fromId, e.fromName);
                GuestbookServer.Instance.Forget(e.fromId);
            }));
            ShowWindow(menu);
        }

        private void Pick(int i, string label, Action act)
        {
            choices[i].GetComponentInChildren<Text>().text = label;
            choices[i].onClick.RemoveAllListeners();
            choices[i].onClick.AddListener(AudioManager.Tap);
            choices[i].onClick.AddListener(() => { menu.root.SetActive(false); act(); });
        }

        // ---------- 화면 만들기 ----------

        private static RectTransform Content(ScrollRect scroll)
        {
            RectTransform r = NewRect("Content", scroll.viewport);
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = Vector2.zero;
            return r;
        }

        private static ScrollRect Tall(RectTransform panel, float bottom, float height)
        {
            ScrollRect s = MakeItemList(panel, bottom, height);
            s.horizontal = false;
            s.vertical = true;
            s.scrollSensitivity = 40f;
            return s;
        }

        private static void Put(Text t, float top, float height, float left, float right)
        {
            TopRow(t.rectTransform, top, height, 0f);
            t.rectTransform.offsetMin = new Vector2(left, t.rectTransform.offsetMin.y);
            t.rectTransform.offsetMax = new Vector2(-right, t.rectTransform.offsetMax.y);
            FitText(t, 24);
        }

        private static Image Picture(RectTransform parent, Sprite sprite, float size, Vector2 corner, Vector2 offset)
        {
            Image img = NewRect("Sticker", parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            Anchor(img.rectTransform, corner, offset);
            return img;
        }

        protected override void Build(RectTransform canvas)
        {
            // 인사 남기기
            write = MakeWindow(canvas, "인사 남기기", 1400f, () => write.root.SetActive(false));
            phraseScroll = Tall(write.panel, 650f, 540f);
            phraseScroll.content = Content(phraseScroll);
            for (int i = 0; i < catalog.phrases.Length; i++)
            {
                int index = i;
                Button b = MakeButton("Phrase_" + i, phraseScroll.content, catalog.phrases[i].text, disabledSprite, null, new Vector2(100f, RowHeight));
                b.transition = Selectable.Transition.None;
                Text t = b.GetComponentInChildren<Text>();
                FontLook.Size(t, 38);
                t.rectTransform.offsetMin = new Vector2(30f, 6f);
                t.rectTransform.offsetMax = new Vector2(-30f, 0f);
                FitText(t, 26);
                b.onClick.AddListener(() => { phrase = index; Paint(); });
                phraseRows.Add(b);
                phraseBacks.Add(b.GetComponent<Image>());
            }
            Text pick = MakeText("StickerTitle", write.panel, 34, TextAnchor.MiddleCenter);
            pick.text = "스티커 (안 붙여도 괜찮아요)";
            Row(pick.rectTransform, 584f, 52f, 80f);
            for (int i = 0; i < catalog.stickers.Length; i++)
            {
                int index = i;
                Button b = MakeButton("Sticker_" + i, write.panel, null, pillSprite, null, new Vector2(142f, 142f));
                SetSliced(b.GetComponent<Image>(), pillSprite, 2.2f);
                b.transition = Selectable.Transition.None;
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2((i % 6 - 2.5f) * 150f, 434f - i / 6 * 150f));
                Picture(b.GetComponent<RectTransform>(), catalog.stickers[i].sprite, 124f, new Vector2(0.5f, 0.5f), Vector2.zero);
                b.onClick.AddListener(() => { sticker = sticker == index ? -1 : index; Paint(); });     // 다시 누르면 떼요
                stickerBacks.Add(b.GetComponent<Image>());
            }
            status = MakeText("Status", write.panel, 32, TextAnchor.MiddleCenter);
            Row(status.rectTransform, 214f, 52f, 70f);
            FitText(status, 24);
            send = MakeButton("Send", write.panel, "우편함에 넣기", buttonSprite, disabledSprite, new Vector2(520f, 128f));
            Anchor(send.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 66f));
            send.onClick.AddListener(Send);

            // 받은 인사
            read = MakeWindow(canvas, "우편함", 1500f, () => read.root.SetActive(false));
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                Button t = MakeButton("Tab_" + i, read.panel, TabNames[i], disabledSprite, null, new Vector2(290f, 90f));
                Anchor(t.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(TabAt[i] * 302f, -PanelTop - 104f));
                t.transition = Selectable.Transition.None;
                FontLook.Size(t.GetComponentInChildren<Text>(), 36);
                FitText(t.GetComponentInChildren<Text>(), 24);
                t.onClick.AddListener(() => SelectTab(index));
                tabs[i] = t.GetComponent<Image>();
            }
            readScroll = Tall(read.panel, 70f, 1500f - PanelTop - 220f - 70f);
            page = Content(readScroll);
            readScroll.content = page;
            wipe = MakeButton("Wipe", read.panel, " ", disabledSprite, null, new Vector2(520f, 92f));
            SetSliced(wipe.GetComponent<Image>(), disabledSprite, 2.4f);
            FontLook.Size(wipe.GetComponentInChildren<Text>(), 36);
            Anchor(wipe.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 66f));
            wipe.onClick.AddListener(AskWipe);
            readNote = MakeText("Note", read.panel, 38, TextAnchor.MiddleCenter);
            Row(readNote.rectTransform, 600f, 260f, 80f);

            menu = MakeWindow(canvas, "", 58f + 3f * 122f + 200f, () => menu.root.SetActive(false));
            for (int i = 0; i < choices.Length; i++)
            {
                choices[i] = MakeButton("Choice_" + i, menu.panel, " ", disabledSprite, null, new Vector2(760f, 108f));
                SetSliced(choices[i].GetComponent<Image>(), disabledSprite, 1.9f);
                Anchor(choices[i].GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 58f + (choices.Length - 1 - i) * 122f));
            }
        }
    }
}
