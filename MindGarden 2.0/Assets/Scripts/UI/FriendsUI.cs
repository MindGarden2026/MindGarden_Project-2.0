using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 친구 창
    //  - 처음에는 무엇이 서버에 올라가는지 알려 주고, 켜겠다고 해야 시작해요.
    //  - [친구] 내 코드, 코드로 추가, 친구 목록, 놀러 가기  [받은 요청] 수락과 거절  [내 정보] 닉네임, 방문 받기, 차단 목록, 끄기와 지우기
    //  - 거절, 삭제, 차단, 신고는 상대에게 알리지 않아요. 친구 수나 접속 시간은 보여 주지 않아요.
    public class FriendsUI : GardenUIBase
    {
        [SerializeField] private ShopKeeper keeper;
        [SerializeField] private NoteUI note;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private VisitController visit;
        [SerializeField] private GuestbookUI book;

        private static readonly string[] TabNames = { "친구", "받은 요청", "내 정보" };
        private const float Height = 1560f, Width = 896f, Gap = 14f, ListBottom = 128f;
        private const int MenuSize = 5;

        private Window window, menu;
        private readonly Button[] choices = new Button[MenuSize];
        private readonly Image[] tabs = new Image[TabNames.Length];
        private readonly Text[] tabTexts = new Text[TabNames.Length];
        private GameObject asking, main;
        private ScrollRect scroll;
        private RectTransform page;
        private Text status, askText;
        private Button askButton;
        private float y, statusTime, askedAt = -100f;
        private int tab;
        private bool working;

        /// <summary>받은 요청이 있는지 ([받은 요청] 탭의 점)</summary>
        public static bool HasRequest { get { return ServerConfig.UseServer && FriendServer.Instance.GetIncoming().Count > 0; } }

        /// <summary>받은 요청이나 읽지 않은 인사가 있는지 (정원의 [친구] 버튼)</summary>
        public static bool HasNews { get { return HasRequest || GuestbookServer.Instance.HasNew; } }

        protected override int SortingOrder { get { return 13; } }

        private void Start()
        {
            FriendServer.Instance.Changed += OnChanged;
            GuestbookServer.Instance.Changed += OnChanged;
            if (ServerConfig.UseServer) FriendServer.Instance.RefreshAsync();     // 받은 요청이 있는지 한 번만 살펴봐요
        }

        private void OnDestroy()
        {
            FriendServer.Instance.Changed -= OnChanged;
            GuestbookServer.Instance.Changed -= OnChanged;
        }

        private void OnChanged() { if (window.root.activeSelf) Redraw(); }

        public void Open()
        {
            Say("");
            tab = 0;
            Redraw();
            ShowWindow(window);
            Refresh(false);
        }

        private void Close() { window.root.SetActive(false); }

        private void Refresh(bool now)
        {
            if (!ServerConfig.UseServer || (!now && Time.unscaledTime - askedAt < 20f)) return;
            askedAt = Time.unscaledTime;
            FriendServer.Instance.RefreshAsync();
        }

        private void Say(string text)
        {
            status.text = text;
            statusTime = 5f;
        }

        protected override void Update()
        {
            base.Update();
            if (statusTime <= 0f) return;
            statusTime -= Time.unscaledDeltaTime;
            if (statusTime <= 0f) status.text = "";
        }

        // ---------- 그리기 ----------

        private void SelectTab(int i)
        {
            bool same = tab == i;
            tab = i;
            Redraw();
            if (!same) page.anchoredPosition = Vector2.zero;
            Refresh(false);
        }

        private void Redraw()
        {
            bool on = ServerConfig.UseServer;
            asking.SetActive(!on);
            main.SetActive(on);
            if (!on) return;

            bool dot = HasRequest;
            for (int i = 0; i < tabs.Length; i++)
            {
                SetSliced(tabs[i], i == tab ? buttonSprite : disabledSprite, 2.4f);
                tabTexts[i].text = TabNames[i] + (i == 1 && dot ? " •" : "");
            }
            Vector2 at = page != null ? page.anchoredPosition : Vector2.zero;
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
            if (tab == 0) FillFriends(); else if (tab == 1) FillRequests(); else FillMine();
            page.sizeDelta = new Vector2(0f, y);
            page.anchoredPosition = at;
            scroll.content = page;
        }

        private void FillFriends()
        {
            FriendServer server = FriendServer.Instance;
            RectTransform mine = Card(250f);
            Line(mine, "내 친구 코드", 30, 24f, 44f, 40f, 40f, TextAnchor.MiddleCenter);
            Line(mine, FriendCodeService.Claimed != null ? PlayerProfile.FormattedCode : "준비하고 있어요", 54, 66f, 72f, 40f, 40f, TextAnchor.MiddleCenter);
            Button copy = Small(mine, "복사", new Vector2(260f, 84f), new Vector2(0.5f, 0f), new Vector2(-196f, 22f));
            copy.interactable = FriendCodeService.Claimed != null;
            copy.onClick.AddListener(() =>
            {
                GUIUtility.systemCopyBuffer = PlayerProfile.FormattedCode;
                Say("친구 코드를 복사했어요");
            });
            Small(mine, "코드로 친구 추가", new Vector2(370f, 84f), new Vector2(0.5f, 0f), new Vector2(136f, 22f), buttonSprite).onClick.AddListener(AskCode);

            RectTransform mail = Card(112f);
            Line(mail, "우편함" + (GuestbookServer.Instance.HasNew ? " •" : ""), 36, 26f, 60f, 40f, 320f, TextAnchor.MiddleLeft);
            Small(mail, "받은 인사", new Vector2(250f, 80f), new Vector2(1f, 0.5f), new Vector2(-24f, 3f)).onClick.AddListener(() => { Close(); book.OpenRead(); });

            List<FriendInfo> friends = server.GetFriends();
            if (friends.Count > 0) Header("친구");
            foreach (FriendInfo one in friends)
            {
                FriendInfo f = one;
                bool memo = FriendMemoStore.Has(f.id);
                string sub = (memo ? f.name : "") + (memo && f.favorite ? " · " : "") + (f.favorite ? "즐겨찾기" : "");
                RectTransform card = Person(FriendMemoStore.Display(f.id, f.name), sub, f.appearance, 400f);
                Small(card, "놀러 가기", new Vector2(176f, 84f), new Vector2(1f, 0.5f), new Vector2(-206f, 3f), buttonSprite).onClick.AddListener(() => Visit(f));
                Small(card, "메뉴", new Vector2(168f, 84f), new Vector2(1f, 0.5f), new Vector2(-26f, 3f)).onClick.AddListener(() => OpenMenu(f));
            }
            List<FriendRequestInfo> sent = server.GetOutgoing();
            if (sent.Count > 0) Header("보낸 요청");
            foreach (FriendRequestInfo one in sent)
            {
                FriendRequestInfo r = one;
                RectTransform card = Person(r.name, "답을 기다리고 있어요", r.appearance, 250f);
                Small(card, "거두기", new Vector2(190f, 84f), new Vector2(1f, 0.5f), new Vector2(-26f, 3f)).onClick.AddListener(() => server.Cancel(r.id));
            }
            if (friends.Count + sent.Count == 0)
                Message(server.Failed ? "인터넷에 연결되면 친구가 보여요." : !server.Loaded ? "불러오고 있어요." : "아직 친구가 없어요.\n코드를 나누면 서로의 정원에 놀러 갈 수 있어요.");
        }

        private void FillRequests()
        {
            FriendServer server = FriendServer.Instance;
            List<FriendRequestInfo> list = server.GetIncoming();
            if (list.Count == 0) Message(server.Failed ? "인터넷에 연결되면 요청이 보여요." : "받은 요청이 없어요.");
            foreach (FriendRequestInfo one in list)
            {
                FriendRequestInfo r = one;
                RectTransform card = Person(r.name, "친구가 되고 싶어 해요", r.appearance, 400f);
                Small(card, "거절", new Vector2(168f, 84f), new Vector2(1f, 0.5f), new Vector2(-206f, 3f)).onClick.AddListener(() => server.Decline(r.id));
                Small(card, "수락", new Vector2(168f, 84f), new Vector2(1f, 0.5f), new Vector2(-26f, 3f), buttonSprite).onClick.AddListener(() =>
                {
                    if (server.Accept(r.id)) Say(r.name + (KoreanJosa.HasBatchim(r.name) ? "과" : "와") + " 친구가 됐어요");
                });
            }
        }

        private void FillMine()
        {
            Header("친구에게 보이는 이름");
            RectTransform card = Card(330f);
            Line(card, PlayerProfile.DisplayName, 46, 26f, 66f, 40f, 40f, TextAnchor.MiddleCenter);
            int a = PlayerProfile.AdjIndex, b = PlayerProfile.AnimalIndex;
            Spin(card, a < 0 ? "분위기 고르기" : PlayerProfile.Adjectives[a], 124f, d => PlayerProfile.SetNickname(Step(a, d, PlayerProfile.Adjectives.Length), Mathf.Max(0, b)));
            Spin(card, b < 0 ? "동물 고르기" : PlayerProfile.Animals[b], 220f, d => PlayerProfile.SetNickname(Mathf.Max(0, a), Step(b, d, PlayerProfile.Animals.Length)));

            Header("친구가 할 수 있는 것");
            Toggle("내 정원에 놀러 오기", !PlayerProfile.VisitClosed, () => PlayerProfile.VisitClosed = !PlayerProfile.VisitClosed);
            Toggle("방명록에 인사 남기기", !GuestbookSettings.Closed, () => GuestbookSettings.Closed = !GuestbookSettings.Closed);

            List<BlockedUser> blocked = FriendServer.Instance.GetBlocked();
            if (blocked.Count > 0) Header("차단한 사람");
            foreach (BlockedUser one in blocked)
            {
                BlockedUser u = one;
                RectTransform row = Card(112f);
                Line(row, u.name, 36, 26f, 60f, 40f, 240f, TextAnchor.MiddleLeft);
                Small(row, "풀기", new Vector2(168f, 80f), new Vector2(1f, 0.5f), new Vector2(-24f, 3f)).onClick.AddListener(() =>
                {
                    FriendServer.Instance.Unblock(u.id);
                    Say("차단을 풀었어요. 다시 친구가 되려면 코드가 필요해요");
                });
            }

            Header("친구 기능");
            RectTransform end = Card(130f);
            Small(end, "끄기", new Vector2(380f, 90f), new Vector2(0.5f, 0.5f), new Vector2(-206f, 3f)).onClick.AddListener(AskOff);
            Small(end, "서버 정보 지우기", new Vector2(380f, 90f), new Vector2(0.5f, 0.5f), new Vector2(206f, 3f)).onClick.AddListener(AskErase);
        }

        private static int Step(int now, int by, int count) { return now < 0 ? 0 : (now + by + count) % count; }

        // ---------- 누르면 하는 일 ----------

        private void TurnOn()
        {
            ServerConfig.UseServer = true;
            askedAt = -100f;
            tab = PlayerProfile.AdjIndex < 0 ? 2 : 0;       // 이름이 아직 없으면 이름부터
            Redraw();
            Refresh(true);
            if (tab == 2) Say("친구에게 보일 이름을 골라 주세요");
        }

        private void AskCode()
        {
            note.Open(new NoteUI.Request
            {
                title = "친구 코드로 추가하기",
                note = "친구에게 받은 여덟 글자를 적어 주세요.",
                placeholder = "예: ABCD-EFGH",
                maxLength = 12,
                singleLine = true,
                left = "나중에",
                onSave = SendCode,
            });
        }

        private async void SendCode(string code)
        {
            if (working) return;
            working = true;
            Say("보내고 있어요");
            FriendAddResult r = await FriendServer.Instance.SendRequestAsync(code);
            if (this == null) return;
            working = false;
            switch (r)
            {
                case FriendAddResult.Sent: Say("친구 요청을 보냈어요"); break;
                case FriendAddResult.AutoAccepted: Say("서로 요청을 보내서 바로 친구가 됐어요"); break;
                case FriendAddResult.Self: Say("내 친구 코드예요"); break;
                case FriendAddResult.AlreadyFriend: Say("이미 친구예요"); break;
                case FriendAddResult.AlreadySent: Say("이미 요청을 보냈어요"); break;
                case FriendAddResult.Failed: Say("지금은 보낼 수 없어요. 인터넷을 확인해 주세요"); break;
                default: Say("찾을 수 없는 코드예요"); break;
            }
        }

        private async void Visit(FriendInfo f)
        {
            if (working) return;
            if (!visit.CanGo) { Say("정원으로 나온 뒤에 놀러 갈 수 있어요"); return; }
            working = true;
            Say("친구 정원의 문을 두드리고 있어요");
            KeyValuePair<FriendServer.VisitAnswer, PublicGardenData> r = await FriendServer.Instance.FetchGardenAsync(f.id);
            if (this == null) return;
            working = false;
            if (!window.root.activeSelf) return;        // 기다리는 동안 창을 닫았으면 가지 않아요
            switch (r.Key)
            {
                case FriendServer.VisitAnswer.Ok:
                    if (!visit.CanGo) { Say("정원으로 나온 뒤에 놀러 갈 수 있어요"); return; }
                    menu.root.SetActive(false);
                    Close();
                    visit.Go(f.id, FriendMemoStore.Display(f.id, f.name), r.Value);
                    break;
                case FriendServer.VisitAnswer.Closed: Say("지금은 정원 문을 닫아 두었어요"); break;
                case FriendServer.VisitAnswer.Empty: Say("아직 정원을 준비하고 있대요"); break;
                default: Say("지금은 갈 수 없어요. 인터넷을 확인해 주세요"); break;
            }
        }

        private void AskOff()
        {
            confirm.Open("친구 기능을 끌까요?", "정원이 바뀌어도 더는 올리지 않아요.\n이미 올린 정보와 친구 목록은 남아 있어요.", "끄기", "그대로 두기", () =>
            {
                ServerConfig.UseServer = false;
                Redraw();
            });
        }

        private void AskErase()
        {
            confirm.Open("서버 정보를 모두 지울까요?", "친구 목록, 친구 코드, 받은 인사가 사라지고\n되돌릴 수 없어요. 내 정원과 기록은 그대로예요.", "모두 지우기", "그대로 두기", Erase);
        }

        private async void Erase()
        {
            if (working) return;
            working = true;
            Say("지우고 있어요. 잠시만 기다려 주세요");
            bool done = await FriendServer.Instance.EraseAsync();
            if (this == null) return;
            working = false;
            if (!done) { Say("다 지우지 못했어요. 인터넷을 확인하고 다시 눌러 주세요"); return; }
            Redraw();
            askText.text = "서버 정보를 모두 지웠어요.\n\n" + AskBody;
        }

        private void OpenMenu(FriendInfo f)
        {
            Choose(FriendMemoStore.Display(f.id, f.name),
                Pick(FriendMemoStore.Has(f.id) ? "메모 바꾸기" : "메모 달기", () => AskMemo(f)),
                Pick(f.favorite ? "즐겨찾기 풀기" : "즐겨찾기", () => FriendServer.Instance.SetFavorite(f.id, !f.favorite)),
                Pick("친구 끊기", () => confirm.Open("친구를 끊을까요?", f.name + "\n서로의 목록에서 사라져요. 상대에게는 알리지 않아요.", "끊기", "그대로 두기", () =>
                {
                    FriendServer.Instance.RemoveFriend(f.id);
                    Say("친구를 끊었어요");
                })),
                Pick("차단하기", () => confirm.Open("차단할까요?", f.name + "\n서로 방문하거나 인사할 수 없어요. 상대에게는 알리지 않아요.", "차단하기", "그대로 두기", () =>
                {
                    FriendServer.Instance.Block(f.id, f.name);
                    Say("차단했어요. [내 정보]에서 풀 수 있어요");
                })),
                Pick("신고하기", () => Choose("무엇이 불편했나요?",
                    Pick("원치 않는 인사", () => Report(f, "greeting")),
                    Pick("불편한 정원 꾸미기", () => Report(f, "garden")),
                    Pick("그 밖의 이유", () => Report(f, "other")))));
        }

        private void AskMemo(FriendInfo f)
        {
            note.Open(new NoteUI.Request
            {
                title = "친구 메모",
                note = "누군지 알아보기 쉽게 적어 두세요.\n메모는 이 기기에만 저장돼요.",
                placeholder = "예: 회사 동기 지수",
                text = FriendMemoStore.Get(f.id),
                maxLength = FriendMemoStore.MaxLength,
                singleLine = true,
                left = "메모 지우기",
                onLeft = () => { FriendMemoStore.Clear(f.id); Redraw(); },
                onSave = text => { FriendMemoStore.Set(f.id, text); Redraw(); },
            });
        }

        private void Report(FriendInfo f, string reason)
        {
            FriendServer.Instance.Report(f.id, reason);
            Say("신고를 받았어요. 상대에게는 알리지 않아요");
        }

        private static KeyValuePair<string, Action> Pick(string label, Action act) { return new KeyValuePair<string, Action>(label, act); }

        // 고르는 창
        private void Choose(string title, params KeyValuePair<string, Action>[] items)
        {
            menu.title.text = title;
            int count = items.Length;
            for (int i = 0; i < MenuSize; i++)
            {
                bool on = i < count;
                choices[i].gameObject.SetActive(on);
                if (!on) continue;
                Action act = items[i].Value;
                choices[i].GetComponentInChildren<Text>().text = items[i].Key;
                Anchor(choices[i].GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 58f + (count - 1 - i) * 122f));
                choices[i].onClick.RemoveAllListeners();
                choices[i].onClick.AddListener(AudioManager.Tap);
                choices[i].onClick.AddListener(() => { menu.root.SetActive(false); act(); });
            }
            Row(menu.panel, 30f, 58f + count * 122f + 200f, 30f);
            ShowWindow(menu);
        }

        // ---------- 목록 조각 ----------

        private RectTransform Card(float height)
        {
            RectTransform card = NewRect("Card", page);
            TopRow(card, y, height, 0f);
            y += height + Gap;
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            return card;
        }

        // 옷차림 그림, 이름, 작은 설명. right: 오른쪽 버튼 자리
        private RectTransform Person(string name, string sub, List<PublicAppearanceEntry> look, float right)
        {
            RectTransform card = Card(160f);
            Image icon = NewRect("Icon", card).gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.sprite = IconOf(look);
            icon.enabled = icon.sprite != null;
            icon.rectTransform.sizeDelta = new Vector2(112f, 112f);
            Anchor(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(30f, 3f));
            bool two = !string.IsNullOrEmpty(sub);
            Line(card, name, 38, two ? 30f : 46f, 58f, 166f, right, TextAnchor.MiddleLeft);
            if (two) Line(card, sub, 28, 86f, 44f, 166f, right, TextAnchor.MiddleLeft).color = new Color(0.45f, 0.40f, 0.22f);
            return card;
        }

        // 모자가 있으면 모자, 없으면 윗옷
        private Sprite IconOf(List<PublicAppearanceEntry> look)
        {
            Sprite top = null;
            if (look != null)
                foreach (PublicAppearanceEntry e in look)
                {
                    if (e == null || (e.slot != (int)AvatarSlot.Hat && e.slot != (int)AvatarSlot.Top)) continue;
                    ShopItem item = keeper.Catalog.Find(e.id);
                    if (item == null || item.IconOrLayer == null) continue;
                    if (e.slot == (int)AvatarSlot.Hat) return item.IconOrLayer;
                    top = item.IconOrLayer;
                }
            return top;
        }

        private void Header(string text)
        {
            Text t = MakeText("Header", page, 34, TextAnchor.MiddleLeft);
            t.text = text;
            TopRow(t.rectTransform, y + 6f, 56f, 10f);
            y += 66f;
        }

        private void Message(string text)
        {
            Text t = MakeText("Message", page, 36, TextAnchor.MiddleCenter);
            t.text = text;
            TopRow(t.rectTransform, y + 60f, 200f, 20f);
            y += 280f;
        }

        private Text Line(RectTransform card, string text, int size, float top, float height, float left, float right, TextAnchor align)
        {
            Text t = MakeText("Line", card, size, align);
            t.text = text;
            TopRow(t.rectTransform, top, height, 0f);
            t.rectTransform.offsetMin = new Vector2(left, t.rectTransform.offsetMin.y);
            t.rectTransform.offsetMax = new Vector2(-right, t.rectTransform.offsetMax.y);
            FitText(t, 22);
            return t;
        }

        private Button Small(RectTransform card, string label, Vector2 size, Vector2 corner, Vector2 offset, Sprite sprite = null)
        {
            Button b = MakeButton("Button", card, label, sprite != null ? sprite : pillSprite, null, size);
            SetSliced(b.GetComponent<Image>(), sprite != null ? sprite : pillSprite, 2.4f);
            Text t = b.GetComponentInChildren<Text>();
            t.fontSize = 34;
            FitText(t, 24);
            Anchor(b.GetComponent<RectTransform>(), corner, offset);
            return b;
        }

        private void Spin(RectTransform card, string text, float top, Action<int> move)
        {
            Button left = Small(card, "<", new Vector2(110f, 82f), new Vector2(0f, 1f), new Vector2(40f, -top)), right = Small(card, ">", new Vector2(110f, 82f), new Vector2(1f, 1f), new Vector2(-40f, -top));
            left.onClick.AddListener(() => { move(-1); Redraw(); });
            right.onClick.AddListener(() => { move(1); Redraw(); });
            Line(card, text, 38, top + 8f, 62f, 170f, 170f, TextAnchor.MiddleCenter);
        }

        private void Toggle(string text, bool on, Action flip)
        {
            RectTransform row = Card(112f);
            Line(row, text, 36, 26f, 60f, 40f, 240f, TextAnchor.MiddleLeft);
            Small(row, on ? "켜짐" : "꺼짐", new Vector2(168f, 80f), new Vector2(1f, 0.5f), new Vector2(-24f, 3f), on ? buttonSprite : disabledSprite).onClick.AddListener(() => { flip(); Redraw(); });
        }

        // ---------- 화면 만들기 ----------

        private const string AskBody =
            "켜면 친구에게 보여 줄 것만 서버에 올라가요.\n· 닉네임과 친구 코드\n· 옷차림, 정원의 가구와 집, 나무\n· 반려동물의 종류와 색\n\n" +
            "마음 기록, 일기, 몽이가 부르는 내 이름, 메모는\n절대 올라가지 않아요.\n\n언제든 끄거나, 올린 정보를 모두 지울 수 있어요.";

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "친구", Height, Close);
            RectTransform ask = NewRect("Ask", window.panel), list = NewRect("Main", window.panel);
            Fill(ask);
            Fill(list);
            asking = ask.gameObject;
            main = list.gameObject;

            askText = MakeText("Text", ask, 38, TextAnchor.MiddleCenter);
            askText.text = "서로의 정원에 놀러 가고 인사를 남길 수 있어요.\n\n" + AskBody;
            askText.lineSpacing = 1.15f;
            TopRow(askText.rectTransform, PanelTop + 110f, 1020f, 70f);
            FitText(askText, 28);
            askButton = MakeButton("On", ask, "친구 기능 켜기", buttonSprite, null, new Vector2(560f, 132f));
            Anchor(askButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 90f));
            askButton.onClick.AddListener(TurnOn);

            const float step = 300f;
            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                Button t = MakeButton("Tab_" + i, list, TabNames[i], disabledSprite, null, new Vector2(step - 12f, 90f));
                Anchor(t.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - 1) * step, -PanelTop - 104f));
                t.transition = Selectable.Transition.None;
                tabTexts[i] = t.GetComponentInChildren<Text>();
                tabTexts[i].fontSize = 36;
                t.onClick.AddListener(() => SelectTab(index));
                tabs[i] = t.GetComponent<Image>();
            }
            scroll = MakeItemList(list, ListBottom, Height - PanelTop - 214f - ListBottom);
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 40f;
            status = MakeText("Status", list, 32, TextAnchor.MiddleCenter);
            Row(status.rectTransform, 56f, 60f, 70f);
            FitText(status, 24);

            menu = MakeWindow(canvas, "", 900f, () => menu.root.SetActive(false));
            for (int i = 0; i < MenuSize; i++)
            {
                choices[i] = MakeButton("Choice_" + i, menu.panel, " ", disabledSprite, null, new Vector2(760f, 108f));
                SetSliced(choices[i].GetComponent<Image>(), disabledSprite, 1.9f);
            }
            window.panel.Find("Close").SetAsLastSibling();
        }
    }
}
