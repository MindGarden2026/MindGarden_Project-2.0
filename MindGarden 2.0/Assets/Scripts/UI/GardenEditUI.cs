using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // [정원 가꾸기]·[씨앗 가게]·[일기장]·[위로 카드]·[숨 고르기]·[꾸미기]·[반려동물]·[도감]·[친구] 버튼과 밭 놓기 안내 패널
    public class GardenEditUI : GardenUIBase
    {
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private SeedShopUI shop;
        [SerializeField] private JournalUI journal;
        [SerializeField] private ComfortCardUI cards;
        [SerializeField] private BreatheUI breathe;
        [SerializeField] private HomeController home;
        [SerializeField] private GardenDecorEditor decor;
        [SerializeField] private AvatarUI avatar;
        [SerializeField] private PetUI pets;
        [SerializeField] private CodexUI codex;
        [SerializeField] private FriendsUI friends;
        [SerializeField] private MeadowController walk;

        private GameObject openButton, shopButton, journalButton, cardButton, breatheButton, avatarButton, petButton, codexButton, friendButton, walkButton, editPanel, decorButton;
        private Text title, hint, doneText, removeText, friendText;
        private Button removeButton;
        private string notice;      // 밭 늘리기 결과. 다음에 무언가를 누르면 원래 안내로 돌아가요

        private void OnEnable()
        {
            if (editor != null) editor.StateChanged += Refresh;
            MeadowController.Changed += Refresh;
            VisitController.Changed += Refresh;
            FriendServer.Instance.Changed += Refresh;
            GuestbookServer.Instance.Changed += Refresh;
            ServerConfig.Changed += Refresh;
            if (home != null) home.InsideChanged += Refresh;
            if (home != null && home.Decor != null) home.Decor.StateChanged += Refresh;
        }

        private void OnDisable()
        {
            if (editor != null) editor.StateChanged -= Refresh;
            MeadowController.Changed -= Refresh;
            VisitController.Changed -= Refresh;
            FriendServer.Instance.Changed -= Refresh;
            GuestbookServer.Instance.Changed -= Refresh;
            ServerConfig.Changed -= Refresh;
            if (home != null) home.InsideChanged -= Refresh;
            if (home != null && home.Decor != null) home.Decor.StateChanged -= Refresh;
        }

        private void Start()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (editor == null || openButton == null) return;
            bool inside = home != null && home.Inside;      // 집 안에서는 정원 일 버튼을 치워요
            bool away = MeadowController.Active || VisitController.Active;      // 산책 중이거나 친구 정원에서는 화면을 비워요
            openButton.SetActive(!editor.IsBusy && !inside && !away);
            shopButton.SetActive(!editor.IsBusy && !inside && !away);
            walkButton.SetActive(!editor.IsBusy && !inside && !away);
            bool busy = away || editor.IsBusy || (home != null && home.Decorating);
            journalButton.SetActive(!busy);
            cardButton.SetActive(!busy);
            breatheButton.SetActive(!busy);
            avatarButton.SetActive(!busy);
            petButton.SetActive(!busy);
            codexButton.SetActive(!busy);
            friendButton.SetActive(!busy);
            friendText.text = FriendsUI.HasNews ? "친구 •" : "친구";
            editPanel.SetActive(editor.IsActive);
            string say = notice;
            notice = null;
            if (!editor.IsActive) return;

            bool moving = editor.Transplanting != null;
            removeButton.gameObject.SetActive(!moving);
            decorButton.SetActive(!moving);
            doneText.text = moving ? "취소" : "완료";
            if (moving)
            {
                title.text = "나무 옮겨 심기";
                hint.text = "나무를 심을 밝은 칸을 눌러 주세요.\n밭은 비워져서 다시 쓸 수 있어요.";
                return;
            }

            GardenPlots p = editor.Plots;
            title.text = "밭 " + p.Count + " / " + p.MaxPlots;

            bool selected = editor.Selected != null;
            bool planted = selected && p.HasPlant(editor.Selected);
            bool tree = editor.IsTreeSelected;
            // 아무것도 고르지 않았을 때 왼쪽 버튼은 [밭 늘리기]
            bool nothing = !tree && !selected && !editor.HouseSelected;
            removeButton.interactable = tree || (selected && !planted) || (nothing && p.CanBuy);
            removeText.text = tree ? "없애기" : selected || editor.HouseSelected ? "거두기" : p.CanBuy ? "밭 늘리기" : "모두 늘렸어요";

            if (say != null) hint.text = say;
            else if (editor.HouseSelected) hint.text = "집을 골랐어요. 밝은 칸을 누르면\n그 칸을 가운데로 집을 옮겨요.";
            else if (editor.SelectedTree != null) hint.text = "나무를 골랐어요.\n옮길 칸을 누르거나 없앨 수 있어요.";
            else if (tree) hint.text = "어린 나무가 자라는 밭이에요.\n옮길 칸을 누르거나 나무를 없앨 수 있어요.";
            else if (planted) hint.text = "식물이 자라는 밭이에요. 수확한 뒤에 옮길 수 있어요.";
            else if (selected) hint.text = "옮길 칸을 누르거나 거둬 주세요.";
            else if (p.Count >= p.MaxPlots) hint.text = p.CanBuy ? "밭을 모두 놓았어요.\n밭을 눌러 옮기거나, 햇살로 더 늘릴 수 있어요." : "밭을 모두 놓았어요. 밭을 누르면 옮길 수 있어요.";
            else if (p.Count == 0) hint.text = "밝은 칸을 누르면 밭이 놓여요.";
            else hint.text = "밝은 칸에 더 놓거나, 밭을 눌러 옮겨 보세요.";
        }

        private void OnLeftButton()
        {
            if (editor.IsTreeSelected || editor.Selected != null) OnRemove();
            else OnBuyPlots();
        }

        // 밭 늘리기: 햇살이 꽤 들어서 한 번 물어봐요. 모자라면 얼마가 더 필요한지만 알려 줘요
        private void OnBuyPlots()
        {
            GardenPlots p = editor.Plots;
            if (!p.CanBuy) return;
            int cost = p.NextCost, have = Sunshine.Amount;
            if (!p.HasRoomForMore()) Say("새 밭을 놓을 빈 땅이 부족해요.");
            else if (have < cost) Say("밭을 늘리려면 햇살 " + cost + "이 필요해요.\n" + (cost - have) + "만 더 모으면 돼요. 천천히 모아도 괜찮아요.");
            else confirm.Open("밭을 " + p.PlotsPerBuy + "칸 늘릴까요?",
                "햇살 " + cost + "을 써요. (내 햇살 " + have + ")\n늘린 밭은 바로 놓을 수 있어요.",
                "늘리기", "나중에", BuyPlots);
        }

        private void BuyPlots()
        {
            if (editor.Plots.TryBuyPlots())
                Say("새 밭 " + editor.Plots.PlotsPerBuy + "칸이 생겼어요!\n밝은 칸을 눌러 놓아 주세요.");
        }

        private void Say(string message)
        {
            notice = message;
            Refresh();
        }

        // 나무는 오래 키운 것이라, 없애기 전에 한 번 더 물어봐요
        private void OnRemove()
        {
            if (!editor.IsTreeSelected) { editor.RemoveSelected(); return; }
            if (editor.SelectedTree != null)
                confirm.Open("이 나무를 없앨까요?", "정원에서 나무가 사라져요.\n없애면 되돌릴 수 없어요.",
                    "없애기", "그대로 두기", editor.RemoveSelected);
            else
                confirm.Open("어린 나무를 없앨까요?", "지금까지 자란 만큼은 사라져요.\n씨앗 1개를 돌려받고, 밭은 남아요.",
                    "없애기", "그대로 두기", editor.RemoveSelected);
        }

        protected override void Build(RectTransform canvas)
        {
            // 평소: 오른쪽 아래 버튼
            Button open = MakeButton("Open", Safe, "정원 가꾸기", pillSprite, null, new Vector2(340f, 132f));
            Anchor(open.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-40f, 60f));
            open.onClick.AddListener(() => editor.Enter());
            openButton = open.gameObject;

            // 평소: 정원 가꾸기 위
            Button stroll = MakeButton("Walk", Safe, "산책 가기", pillSprite, null, new Vector2(340f, 132f));
            Anchor(stroll.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-40f, 208f));
            stroll.onClick.AddListener(() => walk.AskGo());
            walkButton = stroll.gameObject;

            // 평소: 왼쪽 아래 버튼
            Button store = MakeButton("Shop", Safe, "씨앗 가게", pillSprite, null, new Vector2(300f, 132f));
            Anchor(store.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(40f, 60f));
            store.onClick.AddListener(() => shop.Open());
            shopButton = store.gameObject;

            // 평소: 가운데 아래 버튼
            Button diary = MakeButton("Journal", Safe, "일기장", pillSprite, null, new Vector2(300f, 132f));
            Anchor(diary.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-20f, 60f));
            diary.onClick.AddListener(() => journal.Open());
            journalButton = diary.gameObject;

            // 평소: 오른쪽 위, 햇살 아래
            Button card = MakeButton("Cards", Safe, "위로 카드", pillSprite, null, new Vector2(270f, 108f));
            SetSliced(card.GetComponent<Image>(), pillSprite, 1.9f);
            card.GetComponentInChildren<Text>().fontSize = 38;
            Anchor(card.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-30f, -158f));
            card.onClick.AddListener(() => cards.Open());
            cardButton = card.gameObject;

            // 평소: 위로 카드 아래
            Button breath = MakeButton("Breathe", Safe, "숨 고르기", pillSprite, null, new Vector2(270f, 108f));
            SetSliced(breath.GetComponent<Image>(), pillSprite, 1.9f);
            breath.GetComponentInChildren<Text>().fontSize = 38;
            Anchor(breath.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-30f, -286f));
            breath.onClick.AddListener(() => breathe.Open());
            breatheButton = breath.gameObject;

            // 평소: 숨 고르기 아래
            Button dress = MakeButton("Avatar", Safe, "꾸미기", pillSprite, null, new Vector2(270f, 108f));
            SetSliced(dress.GetComponent<Image>(), pillSprite, 1.9f);
            dress.GetComponentInChildren<Text>().fontSize = 38;
            Anchor(dress.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-30f, -414f));
            dress.onClick.AddListener(() => { if (!home.IsMoving) avatar.Open(); });
            avatarButton = dress.gameObject;

            // 평소: 꾸미기 아래
            Button friend = MakeButton("Pets", Safe, "반려동물", pillSprite, null, new Vector2(270f, 108f));
            SetSliced(friend.GetComponent<Image>(), pillSprite, 1.9f);
            friend.GetComponentInChildren<Text>().fontSize = 38;
            Anchor(friend.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-30f, -542f));
            friend.onClick.AddListener(() => { if (!home.IsMoving) pets.OpenAdopt(); });
            petButton = friend.gameObject;

            // 평소: 반려동물 아래
            Button book = MakeButton("Codex", Safe, "도감", pillSprite, null, new Vector2(270f, 108f));
            SetSliced(book.GetComponent<Image>(), pillSprite, 1.9f);
            book.GetComponentInChildren<Text>().fontSize = 38;
            Anchor(book.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-30f, -670f));
            book.onClick.AddListener(() => { if (!home.IsMoving) codex.Open(); });
            codexButton = book.gameObject;

            // 평소: 도감 아래. 받은 요청이나 새 인사가 있으면 점이 붙어요
            Button pal = MakeButton("Friends", Safe, "친구", pillSprite, null, new Vector2(270f, 108f));
            SetSliced(pal.GetComponent<Image>(), pillSprite, 1.9f);
            friendText = pal.GetComponentInChildren<Text>();
            friendText.fontSize = 38;
            Anchor(pal.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-30f, -798f));
            pal.onClick.AddListener(() => { if (!home.IsMoving) friends.Open(); });
            friendButton = pal.gameObject;

            // 가꾸는 중: 아래 패널
            RectTransform panel = MakePanel("EditPanel", 500f);
            editPanel = panel.gameObject;
            title = MakeText("Title", panel, 48, TextAnchor.MiddleCenter);
            TopRow(title.rectTransform, PanelTop, 72f, 120f);
            Button furnish = MakeButton("Furniture", panel, "가구 놓기", pillSprite, null, new Vector2(236f, 92f));
            SetSliced(furnish.GetComponent<Image>(), pillSprite, 2.2f);
            furnish.GetComponentInChildren<Text>().fontSize = 34;
            Anchor(furnish.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-62f, -82f));
            furnish.onClick.AddListener(() => { editor.Exit(); decor.Enter(); });
            decorButton = furnish.gameObject;

            hint = MakeText("Hint", panel, 36, TextAnchor.MiddleCenter);
            TopRow(hint.rectTransform, PanelTop + 76f, 114f, 80f);
            FitText(hint, 26);

            removeButton = MakeButton("Remove", panel, "거두기", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(removeButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(80f, 60f));
            removeButton.onClick.AddListener(OnLeftButton);
            removeText = removeButton.GetComponentInChildren<Text>();
            FitText(removeText, 30);

            Button done = MakeButton("Done", panel, "완료", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(done.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-80f, 60f));
            done.onClick.AddListener(() => editor.Exit());
            doneText = done.GetComponentInChildren<Text>();
        }
    }
}
