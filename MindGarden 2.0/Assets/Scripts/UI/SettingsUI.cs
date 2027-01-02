using System;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 설정 창
    //  - [화면과 소리] 소리 크기, 그래픽 품질, 낮과 밤, 움직임 줄이기, 쉬어 가기
    //  - [알림] 식물이 다 자랐을 때, 몽이의 안부와 받을 시간
    //  - [내 기록] 잠금, 몽이가 부르는 이름, 내 생일, 마음 기록 백업과 불러오기, 모두 지우기
    //  - [안내] 버전과 업데이트, 도움받을 곳(상담 전화), 무엇이 어디에 저장되는지, 개인정보 처리방침, 정원 소식, 문의, 만든 사람들
    //  - 친구, 닉네임, 서버 정보는 [친구] 창에, 동네 날씨는 날씨 표시에 있어요.
    public class SettingsUI : ListWindowUI
    {
        [SerializeField] private MongiTalkUI mongi;
        [SerializeField] private BackupUI backup;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private SeedPickerUI messages;
        [Tooltip("[문의하기]를 누르면 메일을 보낼 주소")]
        [SerializeField] private string contactMail = "ybs8624@naver.com";

        private static readonly string[] TabNames = { "화면과 소리", "알림", "내 기록", "안내" };
        private static readonly string[] Quality = { "낮음", "보통", "높음" };
        private const float Height = 1560f;

        [SerializeField] private TutorialGuide guide;
        [SerializeField] private MemoryTreeUI memory;
        [SerializeField] private AccountUI account;
        [SerializeField] private HelpUI help;
        [SerializeField] private GardenNotices notices;
        [SerializeField] private LockUI locker;
        [SerializeField] private NewsUI news;
        [SerializeField] private PartyUI party;

        private Window window;
        private readonly Image[] tabs = new Image[TabNames.Length];
        private int tab;

        protected override int SortingOrder { get { return 13; } }

        private void OnEnable()
        {
            PlayerProfile.MyNameChanged += OnChanged;
            if (account != null) account.Cloud.Changed += OnChanged;
            EmotionRecords.Changed += OnChanged;
            if (notices != null) notices.Changed += OnChanged;
            AppLock.Changed += OnChanged;
            if (party != null) party.Changed += OnChanged;
        }

        private void OnDisable()
        {
            PlayerProfile.MyNameChanged -= OnChanged;
            if (account != null) account.Cloud.Changed -= OnChanged;
            EmotionRecords.Changed -= OnChanged;
            if (notices != null) notices.Changed -= OnChanged;
            AppLock.Changed -= OnChanged;
            if (party != null) party.Changed -= OnChanged;
        }

        private void OnChanged() { if (window != null && window.root.activeSelf) Redraw(); }

        public void Open()
        {
            SelectTab(0);
            ShowWindow(window);
        }

        private void Close()
        {
            PlayerPrefs.Save();         // 소리 크기는 끄는 동안 계속 바뀌어서 닫을 때 한 번에 저장해요
            window.root.SetActive(false);
        }

        private void SelectTab(int i)
        {
            tab = i;
            Redraw();
            page.anchoredPosition = Vector2.zero;
        }

        protected override void Redraw()
        {
            for (int i = 0; i < tabs.Length; i++) SetSliced(tabs[i], i == tab ? buttonSprite : disabledSprite, 2.4f);
            BeginPage();
            if (tab == 0) FillScreen(); else if (tab == 1) FillNotices(); else if (tab == 2) FillRecords(); else FillAbout();
            EndPage();
        }

        // ---------- 화면과 소리 ----------

        private void FillScreen()
        {
            Header("소리 크기");
            Volume("음악과 자연 소리", AudioManager.MusicVolume, v => AudioManager.MusicVolume = v, false);
            Volume("효과음", AudioManager.SfxVolume, v => AudioManager.SfxVolume = v, true);

            Header("화면");
            RectTransform card = Card(238f);
            Line(card, "그래픽 품질", 36, 18f, 54f, 40f, 40f, TextAnchor.MiddleLeft);
            int now = (int)GraphicsTier.Current;
            for (int i = 0; i < Quality.Length; i++)
            {
                GraphicsTierLevel level = (GraphicsTierLevel)i;
                Small(card, Quality[i], new Vector2(262f, 84f), new Vector2(0.5f, 0f), new Vector2((i - 1) * 276f, 72f), i == now ? buttonSprite : disabledSprite)
                    .onClick.AddListener(() => { GraphicsTier.Set(level); Redraw(); });
            }
            Line(card, "휴대폰이 뜨겁거나 끊기면 낮춰 주세요.", 30, 172f, 46f, 40f, 40f, TextAnchor.MiddleLeft).color = TextSoft;
            Toggle("밭 표시", PlotMarksUI.On, () => PlotMarksUI.On = !PlotMarksUI.On, "거두거나 물을 줄 밭 위에 작은 그림이 떠요.");
            Toggle("낮과 밤", TimeOfDay.Enabled, () => TimeOfDay.Enabled = !TimeOfDay.Enabled, "지금 시각에 맞춰 하늘이 바뀌어요.");
            Toggle("움직임 줄이기", Accessibility.ReduceMotion, () => Accessibility.ReduceMotion = !Accessibility.ReduceMotion, "흔들리고 튀는 움직임을 줄여요.");
            RectTransform walk = Card(238f);
            Line(walk, "산책할 때 화면 돌기", 36, 18f, 54f, 40f, 40f, TextAnchor.MiddleLeft);
            for (int i = 0; i < Accessibility.WalkTurnNames.Length; i++)
            {
                int index = i;
                Small(walk, Accessibility.WalkTurnNames[i], new Vector2(262f, 84f), new Vector2(0.5f, 0f), new Vector2((i - 1) * 276f, 72f), i == Accessibility.WalkTurn ? buttonSprite : disabledSprite)
                    .onClick.AddListener(() => { Accessibility.WalkTurn = index; Redraw(); });
            }
            Line(walk, Accessibility.WalkTurn == 0 ? "저절로 돌지 않아요. 화면을 밀어서 둘러봐요." : "걷는 쪽을 따라 돌아요. 어지러우면 [고정]으로 바꿔 주세요.", 30, 172f, 46f, 40f, 40f, TextAnchor.MiddleLeft).color = TextSoft;

            Toggle("편한 낚시", Accessibility.EasyFishing, () => Accessibility.EasyFishing = !Accessibility.EasyFishing, "꾹 누르지 않아도 톡 한 번이면 만나요.");

            Header("조용히 쉬고 싶을 때");
            Toggle("쉬어 가기", RestMode.On, () => RestMode.On = !RestMode.On, "몽이가 먼저 말을 걸거나 묻지 않아요.");
            Toggle("기분을 고른 뒤 일기 묻기", JournalSettings.AskAfterCheckIn, () => JournalSettings.AskAfterCheckIn = !JournalSettings.AskAfterCheckIn);
        }

        private void Volume(string name, float now, Action<float> set, bool sample)
        {
            RectTransform card = Card(168f);
            Line(card, name, 36, 18f, 54f, 40f, 200f, TextAnchor.MiddleLeft);
            Text number = Line(card, Percent(now), 34, 18f, 54f, 660f, 40f, TextAnchor.MiddleRight);

            RectTransform r = NewRect("Slider", card);
            Row(r, 30f, 62f, 46f);
            Image touch = r.gameObject.AddComponent<Image>();
            touch.color = Color.clear;          // 가는 줄 둘레를 눌러도 잡히게
            RectTransform track = NewRect("Track", r);
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(0f, 26f);
            Image back = track.gameObject.AddComponent<Image>();
            back.color = new Color(0.85f, 0.74f, 0.56f, 1f);
            back.raycastTarget = false;
            RectTransform area = NewRect("FillArea", r);
            area.anchorMin = new Vector2(0f, 0.5f);
            area.anchorMax = new Vector2(1f, 0.5f);
            area.sizeDelta = new Vector2(0f, 26f);
            RectTransform fill = NewRect("Fill", area);
            fill.sizeDelta = Vector2.zero;
            Image bar = fill.gameObject.AddComponent<Image>();
            bar.color = new Color(0.56f, 0.74f, 0.33f);
            bar.raycastTarget = false;
            RectTransform hold = NewRect("HandleArea", r);
            Fill(hold);
            hold.offsetMin = new Vector2(30f, 0f);
            hold.offsetMax = new Vector2(-30f, 0f);
            RectTransform handle = NewRect("Handle", hold);
            handle.sizeDelta = new Vector2(74f, 6f);
            Image knob = handle.gameObject.AddComponent<Image>();
            SetSliced(knob, buttonSprite, 3f);

            Slider s = r.gameObject.AddComponent<Slider>();
            s.transition = Selectable.Transition.None;
            s.targetGraphic = knob;
            s.fillRect = fill;
            s.handleRect = handle;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.value = now;
            float heard = now;
            s.onValueChanged.AddListener(v =>
            {
                set(v);
                number.text = Percent(v);
                if (!sample || Mathf.Abs(v - heard) < 0.1f) return;     // 효과음은 바꾸는 동안 가끔 들려줘요
                heard = v;
                AudioManager.Play(SfxId.PlotPlace);
            });
        }

        private static string Percent(float v) { return v <= 0.004f ? "끔" : Mathf.RoundToInt(v * 100f) + ""; }

        // ---------- 알림 ----------

        private void FillNotices()
        {
            Header("휴대폰 알림");
            bool any = GardenNotices.PlantOn || GardenNotices.MongiOn || GardenNotices.FriendOn;
            if (any && RestMode.On) Note("[쉬어 가기]를 켜 두어서 지금은 알림도 쉬고 있어요.", 60f);
            else if (any && !notices.Allowed)
            {
                Note("휴대폰에서 이 게임의 알림을 막아 두었어요.\n허용으로 바꾸면 받을 수 있어요.", 112f);
                RectTransform fix = Card(130f);
                Small(fix, "휴대폰 설정 열기", new Vector2(560f, 90f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), buttonSprite).onClick.AddListener(() => notices.OpenPhoneSettings());
            }
            Toggle("식물이 다 자랐을 때", GardenNotices.PlantOn, () => notices.SetPlant(!GardenNotices.PlantOn), "한꺼번에 모아서 한 번만 알려 줘요.");
            Toggle("몽이의 안부", GardenNotices.MongiOn, () => notices.SetMongi(!GardenNotices.MongiOn), "하루에 한 번, 짧은 인사를 보내요.");
            if (GardenNotices.MongiOn)
            {
                RectTransform card = Card(238f);
                Line(card, "안부를 받을 시간", 36, 18f, 54f, 40f, 40f, TextAnchor.MiddleLeft);
                for (int i = 0; i < GardenNotices.HourNames.Length; i++)
                {
                    int index = i;
                    Small(card, GardenNotices.HourNames[i], new Vector2(262f, 84f), new Vector2(0.5f, 0f), new Vector2((i - 1) * 276f, 72f), i == GardenNotices.HourIndex ? buttonSprite : disabledSprite)
                        .onClick.AddListener(() => { GardenNotices.HourIndex = index; Redraw(); });
                }
                Line(card, "며칠 쉬는 동안에는 안부도 같이 쉬어요.", 30, 172f, 46f, 40f, 40f, TextAnchor.MiddleLeft).color = TextSoft;
            }
            if (ServerConfig.UseServer) Toggle("친구의 인사와 선물", GardenNotices.FriendOn, () => notices.SetFriend(!GardenNotices.FriendOn), "누가 남겼는지는 알림에 적지 않아요.");
            else Note("[친구]에서 친구 기능을 켜면 친구의 인사와 선물도\n알림으로 받을 수 있어요.", 112f);
            Note("· 밤 9시부터 아침 8시까지는 보내지 않아요.\n· 기분이나 일기 이야기는 알림에 적지 않아요.\n· [쉬어 가기]를 켜면 알림도 모두 쉬어요.\n· 친구 소식만 서버를 거치고, 나머지는 휴대폰 안에서 만들어요.\n· 휴대폰이 배터리를 아끼느라 조금 늦을 수 있어요.", 290f);
        }

        // ---------- 내 기록 ----------

        private void FillRecords()
        {
            Header("잠금");
            Toggle("비밀번호 잠금", AppLock.On, () => { if (AppLock.On) locker.TurnOff(); else locker.Create(); }, "숫자 네 자리로 잠가요.");
            if (AppLock.On)
            {
                RectTransform where = Card(238f);
                Line(where, "어디를 잠글까요?", 36, 18f, 54f, 40f, 40f, TextAnchor.MiddleLeft);
                for (int i = 0; i < 2; i++)
                {
                    bool all = i == 1;
                    Small(where, all ? "게임 전체" : "일기장만", new Vector2(392f, 84f), new Vector2(0.5f, 0f), new Vector2((i - 0.5f) * 410f, 72f), all == AppLock.WholeGame ? buttonSprite : disabledSprite)
                        .onClick.AddListener(() => { if (all != AppLock.WholeGame) locker.Guard("잠글 곳을 바꿀까요?", () => AppLock.WholeGame = all); });
                }
                Line(where, AppLock.WholeGame ? "게임을 켤 때와, 나갔다가 1분 뒤에 돌아오면 물어봐요." : "일기장만 잠그면 정원은 바로 볼 수 있어요.", 30, 172f, 46f, 40f, 40f, TextAnchor.MiddleLeft).color = TextSoft;
                if (PhoneLock.HasBio) Toggle("지문이나 얼굴로 열기", AppLock.Bio, () => locker.Guard("여는 방법을 바꿀까요?", () => AppLock.Bio = !AppLock.Bio), "휴대폰에 등록해 둔 것을 써요.");
                RectTransform change = Card(112f);
                Line(change, "비밀번호 바꾸기", 36, 26f, 60f, 40f, 260f, TextAnchor.MiddleLeft);
                Small(change, "바꾸기", new Vector2(190f, 80f), new Vector2(1f, 0.5f), new Vector2(-24f, 3f)).onClick.AddListener(() => locker.Change());
                Note("비밀번호는 이 휴대폰에만 저장하고 서버에 보내지 않아요.\n" + (PhoneLock.HasKey ? "잊어버려도 휴대폰 잠금으로 확인하고 새로 정할 수 있어요." : "이 휴대폰에서는 비밀번호를 잊으면 마음 기록을 지워야 풀 수 있어요."), 112f);
            }

            Header("몽이가 부르는 내 이름");
            RectTransform name = Card(112f);
            Line(name, PlayerProfile.HasMyName ? PlayerProfile.MyName : "아직 정하지 않았어요", 38, 26f, 60f, 40f, 260f, TextAnchor.MiddleLeft);
            Small(name, PlayerProfile.HasMyName ? "바꾸기" : "정하기", new Vector2(190f, 80f), new Vector2(1f, 0.5f), new Vector2(-24f, 3f)).onClick.AddListener(() => mongi.AskName());

            Header("내 생일");
            RectTransform birth = Card(156f);
            Line(birth, Birthday.Has ? Birthday.Month + "월 " + Birthday.Day + "일" : "아직 적지 않았어요", 38, 20f, 62f, 40f, 260f, TextAnchor.MiddleLeft);
            Line(birth, "월과 일만 이 휴대폰에 적어 둬요.", 30, 84f, 48f, 40f, 260f, TextAnchor.MiddleLeft).color = TextSoft;
            Small(birth, Birthday.Has ? "바꾸기" : "적기", new Vector2(190f, 80f), new Vector2(1f, 0.5f), new Vector2(-24f, 3f)).onClick.AddListener(() => party.OpenMine());

            Header("정원 지키기");
            bool linked = CloudSave.On && (account.Cloud.Now != CloudSave.State.Off || AccountService.Linked);
            if (linked)
            {
                RectTransform info = Card(156f);
                Line(info, "구글 계정에 연결했어요", 36, 22f, 60f, 40f, 260f, TextAnchor.MiddleLeft);
                Line(info, account.Cloud.Now == CloudSave.State.Conflict ? "어느 정원을 쓸지 골라 주세요" : CloudSave.LastSaved.Length > 0 ? "마지막 저장  " + CloudSave.LastSaved : "아직 저장하지 않았어요", 30, 84f, 48f, 40f, 260f, TextAnchor.MiddleLeft).color = TextSoft;
                Small(info, account.Cloud.Now == CloudSave.State.Conflict ? "고르기" : "지금 저장", new Vector2(200f, 84f), new Vector2(1f, 0.5f), new Vector2(-24f, 3f), buttonSprite).onClick.AddListener(() => account.SaveNow());
                if (AccountService.Email.Length > 0) Note(AccountService.Email, 50f);
            }
            else
            {
                Note(CloudSave.On ? "연결이 풀렸어요. 같은 구글 계정으로 다시 연결해 주세요." : "정원은 이 휴대폰에 자동으로 저장돼요.\n구글 계정을 연결하면 휴대폰을 바꿔도 되찾아요.", 112f);
                RectTransform link = Card(130f);
                Small(link, "구글 계정 연결", new Vector2(560f, 90f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), buttonSprite).onClick.AddListener(() => account.Connect());
            }

            Header("마음 기록 옮기기");
            Note("마음 기록과 일기, 붙인 사진은 이 휴대폰에만 있어요.\n앱을 지우거나 휴대폰을 바꾸기 전에 백업해 주세요.", 112f);
            RectTransform card = Card(130f);
            Small(card, "백업 만들기", new Vector2(390f, 90f), new Vector2(0.5f, 0.5f), new Vector2(-206f, 3f), buttonSprite).onClick.AddListener(() => locker.Guard("백업을 만들까요?", () => backup.OpenMake()));
            Small(card, "백업 불러오기", new Vector2(390f, 90f), new Vector2(0.5f, 0.5f), new Vector2(206f, 3f)).onClick.AddListener(() => backup.OpenRestore());

            Header("지우기");
            RectTransform erase = Card(130f);
            Button b = Small(erase, "마음 기록 모두 지우기", new Vector2(560f, 90f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f));
            b.interactable = EmotionRecords.Store.Entries.Count > 0 || DiaryStore.HasAny;
            b.onClick.AddListener(AskErase);
            if (linked)
            {
                RectTransform leave = Card(130f);
                Small(leave, "연결 끊기", new Vector2(390f, 90f), new Vector2(0.5f, 0.5f), new Vector2(-206f, 3f)).onClick.AddListener(() => account.AskDisconnect());
                Small(leave, "계정 지우기", new Vector2(390f, 90f), new Vector2(0.5f, 0.5f), new Vector2(206f, 3f)).onClick.AddListener(() => account.AskDelete());
            }
            Note("친구 정보만 지우려면 [친구] → [내 정보]에서 지울 수 있어요.", 60f);
        }

        // 되돌릴 수 없어서 두 번 물어봐요
        private void AskErase()
        {
            confirm.Open("마음 기록을 모두 지울까요?", "고른 기분과 일기, 꾸민 쪽과 사진,\n나에게 쓴 편지, 낚시 수첩의 한 줄이 모두 사라져요.\n정원과 햇살은 그대로예요.", "지우기", "그대로 두기", () =>
                confirm.Open("정말 모두 지울까요?", "지우면 되돌릴 수 없어요.\n남기고 싶으면 먼저 백업을 만들어 주세요.", "모두 지우기", "그대로 두기", () =>
                {
                    EmotionRecords.Clear();
                    SmallDreams.ForgetMind();
                    FishLog.ForgetNotes();
                    messages.Toast("마음 기록을 모두 지웠어요.");
                }));
        }

        // ---------- 안내 ----------

        private void FillAbout()
        {
            Header("버전");
            NewsItem newer = NewsBoard.Newer;
            RectTransform app = Card(156f);
            Line(app, newer != null ? "새 버전이 있어요" : NewsBoard.Failed ? "버전 " + Application.version : "지금이 최신 버전이에요", 38, 20f, 62f, 40f, newer != null ? 300f : 40f, TextAnchor.MiddleLeft);
            Line(app, newer != null ? "지금 " + Application.version + "  ·  새 버전 " + newer.version : NewsBoard.Failed ? "인터넷에 연결되면 새 버전이 있는지 알 수 있어요." : "버전 " + Application.version, 30, 84f, 48f, 40f, newer != null ? 300f : 40f, TextAnchor.MiddleLeft).color = TextSoft;
            if (newer != null) Small(app, "업데이트", new Vector2(246f, 88f), new Vector2(1f, 0.5f), new Vector2(-24f, 3f), buttonSprite).onClick.AddListener(UpdateUI.OpenStore);

            Header("마음이 많이 힘들 때");
            RectTransform talk = Card(130f);
            Small(talk, "도움받을 곳 보기", new Vector2(560f, 90f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), buttonSprite).onClick.AddListener(() => help.Open());
            Toggle("힘든 글 뒤에 물어보기", HelpUI.Asks, () => HelpUI.Asks = !HelpUI.Asks, "글을 저장한 뒤 이 창을 볼지 물어봐요.");
            Note("힘든 말이 있는지는 이 휴대폰 안에서만 살펴봐요.\n어디에도 적거나 보내지 않아요.", 112f);

            Header("무엇이 어디에 저장되나요");
            Note("이 휴대폰에만\n · 마음 기록과 일기, 일기에 붙인 사진 (잠가서 저장해요)\n · 나중의 나에게 쓴 편지 (잠가서 저장해요)\n · 일기에 적히는 그날의 날씨와 거둔 것, 산책\n · 몽이가 부르는 이름, 생일의 월과 일, 친구 메모\n · 몽이의 꿈과 생일의 기념사진, 고른 날씨 지역\n · 낚시 수첩에 적은 한 줄과 사진, 담아 둔 모습의 사진\n · 잠금 비밀번호 (알아볼 수 없게 바꿔서 저장해요)\n\n"
                + "구글 계정을 연결했을 때만 서버에 (나만 볼 수 있어요)\n · 구글 메일 주소와 이름, 프로필 사진 주소\n · 밭과 식물, 햇살, 씨앗과 수확물, 가구, 옷, 도감\n · 이룬 꿈과 낚시 수첩" + (CloudGarden.NewPolicy ? "" : " (1월 9일부터. 그 전에는 이 휴대폰에만)") + "\n · 반려동물과 집, 방에 지어 준 이름\n\n"
                + "친구 기능을 켰을 때만 서버에\n · 닉네임과 친구 코드, 옷차림\n · 정원의 가구와 집, 나무, 반려동물의 종류와 색\n · 친구 목록, 정해진 문구로 남긴 인사, 주고받은 선물\n · 친구 소식 알림을 켰을 때만, 알림을 받을 주소\n\n"
                + "동네 날씨를 켜면 고른 지역의 칸 번호로 날씨를 물어봐요.\n휴대폰의 위치는 쓰지 않아요.\n\n정원 소식은 누구인지 보내지 않고 읽기만 해요.\n\n휴대폰의 구글 백업을 켜 두면 정원만 본인의 구글 계정에\n백업돼요. 마음 기록과 일기, 사진, 이름, 생일, 메모는 빠져요.", 1530f);

            Small(Card(130f), "개인정보 처리방침", new Vector2(560f, 90f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), disabledSprite).onClick.AddListener(AgeUI.OpenPolicy);

            Header("정원 소식");
            RectTransform paper = Card(130f);
            Small(paper, "업데이트와 점검 소식 보기", new Vector2(560f, 90f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), disabledSprite).onClick.AddListener(() => news.OpenList());

            Header("다시 보기");
            RectTransform again = Card(130f);
            Small(again, "튜토리얼", new Vector2(400f, 90f), new Vector2(0.5f, 0.5f), new Vector2(-212f, 3f), disabledSprite).onClick.AddListener(() => { Close(); guide.Replay(false); });
            Small(again, "이야기", new Vector2(400f, 90f), new Vector2(0.5f, 0.5f), new Vector2(212f, 3f), disabledSprite).onClick.AddListener(() => { Close(); guide.Replay(true); });
            Small(Card(130f), "추억 나무 안내", new Vector2(560f, 90f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), disabledSprite).onClick.AddListener(() =>
            {
                Close();
                if (memory.Tree.InGarden) memory.Open(true); else messages.Toast("정원으로 나가면 볼 수 있어요.");
            });

            Header("도움");
            RectTransform card = Card(130f);
            Small(card, "문의하기", new Vector2(420f, 90f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), buttonSprite).onClick.AddListener(Contact);

            Header("만든 사람들");
            Note("기획·제작  몽이네 정원\n\n"
                + "글꼴  온글잎 박다현체 (보이저엑스)\n보조 글꼴  Noto Sans KR, 로고와 전화번호 주아 (SIL Open Font License 1.1)\n"
                + "산책 음악의 악기 소리  FluidR3 GM (MIT License)\nCopyright (c) 2000-2002, 2008 Frank Wen\n"
                + "날씨 자료  기상청\n서버  Firebase, Cloudflare", 455f);
        }

        private void Contact()
        {
            string subject = Uri.EscapeDataString("[몽이네 정원] 문의"), body = Uri.EscapeDataString("\n\n---\n버전 " + Application.version + "\n기기 " + SystemInfo.deviceModel + "\n" + SystemInfo.operatingSystem);
            Application.OpenURL("mailto:" + contactMail + "?subject=" + subject + "&body=" + body);
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "설정", Height, Close);
            const float step = 232f;
            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                Button t = MakeButton("Tab_" + i, window.panel, TabNames[i], disabledSprite, null, new Vector2(step - 12f, 90f));
                Anchor(t.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - (TabNames.Length - 1) * 0.5f) * step, -PanelTop - 104f));
                t.transition = Selectable.Transition.None;
                Text name = t.GetComponentInChildren<Text>();
                FontLook.Size(name, 34);
                name.rectTransform.offsetMin = new Vector2(10f, 8f);
                name.rectTransform.offsetMax = new Vector2(-10f, 0f);
                FitText(name, 24);
                t.onClick.AddListener(() => SelectTab(index));
                tabs[i] = t.GetComponent<Image>();
            }
            MakeScroll(window.panel, 74f, Height - PanelTop - 214f - 74f);
        }
    }
}
