using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 정원과 집 안의 큰 메뉴, 밭 놓기 안내 패널
    //  - 아래 나무판: 정원 살림 (정원 가꾸기, 씨앗 가게, 꾸미기, 반려동물, 도감). 집 안에서는 앞의 둘이 [방 꾸미기], [정원으로]로 바뀌어요.
    //  - 왼쪽: 마음 돌보기 (일기장, 위로 카드, 숨 고르기)
    //  - 오른쪽: 나들이 (친구, 산책)와 수확물 바구니, 사진 찍기, 오른쪽 위: 설정
    // 그림은 Assets/Art/UI/Hud에 있어요. Icons의 순서는 아래 Pic과 같아요.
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
        [SerializeField] private SettingsUI settings;
        [SerializeField] private BasketUI basket;
        [SerializeField] private MeadowController walk;
        [SerializeField] private PhotoUI photo;

        [Header("메뉴 그림")]
        [SerializeField] private Sprite barSprite;
        [SerializeField] private Sprite badgeSprite;
        [SerializeField] private Sprite[] icons = new Sprite[0];

        private enum Pic { Garden, Shop, Avatar, Pets, Codex, Journal, Cards, Breathe, Walk, Friends, Decor, Out, Settings, Basket, Photo }

        private class Entry
        {
            public GameObject root;
            public Image icon;
            public Text label;
        }

        private const float BarHeight = 238f;

        private GameObject menu, walkButton, editPanel, decorButton;
        private Entry firstSlot, secondSlot, friendSlot;
        private Text title, hint, doneText, removeText;
        private Button removeButton, doneButton;
        private string notice;      // 밭 늘리기 결과. 다음에 무언가를 누르면 원래 안내로 돌아가요

        private void OnEnable()
        {
            if (editor != null) editor.StateChanged += Refresh;
            TutorialState.Changed += Refresh;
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
            TutorialState.Changed -= Refresh;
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
            if (editor == null || menu == null) return;
            bool inside = home != null && home.Inside;
            bool away = MeadowController.Active || VisitController.Active;      // 산책 중이거나 친구 정원에서는 화면을 비워요
            menu.SetActive(!away && !editor.IsBusy && !(home != null && home.Decorating));
            walkButton.SetActive(!inside);
            Show(firstSlot, inside ? Pic.Decor : Pic.Garden, inside ? "방 꾸미기" : "정원 가꾸기");
            Show(secondSlot, inside ? Pic.Out : Pic.Shop, inside ? "정원으로" : "씨앗 가게");
            friendSlot.label.text = FriendsUI.HasNews ? "친구 •" : "친구";
            editPanel.SetActive(editor.IsActive);
            string say = notice;
            notice = null;
            if (!editor.IsActive) return;

            bool moving = editor.Transplanting != null, tutorial = TutorialState.Running;
            removeButton.gameObject.SetActive(!moving && !tutorial);
            decorButton.SetActive(!moving && !tutorial);
            doneButton.interactable = TutorialState.Stage != TutorialStage.Plots || editor.Plots.Count >= TutorialState.FirstPlots;
            doneText.text = moving ? "취소" : "완료";
            if (moving)
            {
                title.text = "나무 옮겨 심기";
                hint.text = "나무를 심을 밝은 칸을 눌러 주세요.\n밭은 비워져서 다시 쓸 수 있어요.";
                return;
            }

            if (TutorialState.Stage == TutorialStage.House)
            {
                title.text = "집 자리 정하기";
                hint.text = editor.HouseSelected ? "집을 골랐어요. 밝은 칸을 누르면\n그 칸을 가운데로 집을 옮겨요." : "지금 자리가 마음에 들면\n[완료]를 눌러 주세요.";
                return;
            }

            GardenPlots p = editor.Plots;
            title.text = "밭 " + p.Count + " / " + p.MaxPlots;

            bool selected = editor.Selected != null;
            bool planted = selected && p.HasPlant(editor.Selected);
            bool tree = editor.IsTreeSelected;
            // 아무것도 고르지 않았을 때 왼쪽 버튼은 [밭 늘리기]
            bool fixedOne = editor.HouseSelected || editor.MemorySelected;      // 옮길 수만 있는 것
            bool nothing = !tree && !selected && !fixedOne;
            removeButton.interactable = tree || (selected && !planted) || (nothing && p.CanBuy);
            removeText.text = tree ? "없애기" : selected || fixedOne ? "거두기" : p.CanBuy ? "밭 늘리기" : "모두 늘렸어요";

            if (say != null) hint.text = say;
            else if (editor.HouseSelected) hint.text = "집을 골랐어요. 밝은 칸을 누르면\n그 칸을 가운데로 집을 옮겨요.";
            else if (editor.MemorySelected) hint.text = "추억 나무를 골랐어요. 밝은 칸을 누르면\n그리로 옮겨요. 표지판은 오른쪽 칸에 서요.";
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
            RectTransform m = NewRect("Menu", Safe);
            Fill(m);
            menu = m.gameObject;

            // 아래 나무판
            RectTransform bar = NewRect("Bar", m);
            Row(bar, Edge, BarHeight, Edge);
            Spots["menu"] = bar;
            Image wood = bar.gameObject.AddComponent<Image>();
            wood.sprite = barSprite;
            wood.type = Image.Type.Sliced;
            wood.pixelsPerUnitMultiplier = 1.15f;
            firstSlot = Slot(bar, 0, Pic.Garden, "정원 가꾸기", () => { if (home.Inside) home.Decor.Enter(); else editor.Enter(); });
            secondSlot = Slot(bar, 1, Pic.Shop, "씨앗 가게", () => { if (home.Inside) home.AskLeave(); else shop.Open(); });
            Slot(bar, 2, Pic.Avatar, "꾸미기", () => avatar.Open());
            Slot(bar, 3, Pic.Pets, "반려동물", () => pets.OpenAdopt());
            Slot(bar, 4, Pic.Codex, "도감", () => codex.Open());

            // 왼쪽: 마음 돌보기 / 오른쪽: 나들이
            Side(m, 0f, 2, Pic.Journal, "일기장", () => journal.Open());
            Side(m, 0f, 1, Pic.Cards, "위로 카드", () => cards.Open());
            Side(m, 0f, 0, Pic.Breathe, "숨 고르기", () => breathe.Open());
            friendSlot = Side(m, 1f, 1, Pic.Friends, "친구", () => friends.Open());
            Entry crops = Side(m, 1f, 2, Pic.Basket, "바구니", () => basket.Open());
            if (Of(Pic.Basket) == null) crops.icon.sprite = basket.SpareIcon;
            Side(m, 1f, 3, Pic.Photo, "사진", () => photo.Open());
            walkButton = Side(m, 1f, 0, Pic.Walk, "산책", () => walk.AskGo()).root;

            // 오른쪽 위: 설정
            Button gear = MakeButton("Settings", m, null, badgeSprite, null, new Vector2(112f, 112f));
            gear.GetComponent<Image>().type = Image.Type.Simple;
            Anchor(gear.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-Edge, -50f));
            Picture(gear.transform, Pic.Settings, 74f, new Vector2(0f, 4f));
            gear.onClick.AddListener(() => { if (!home.IsMoving) settings.Open(); });

            // 가꾸는 중: 아래 패널
            RectTransform panel = MakePanel("EditPanel", 500f);
            editPanel = panel.gameObject;
            title = MakeText("Title", panel, 48, TextAnchor.MiddleCenter);
            TopRow(title.rectTransform, PanelTop, 72f, 120f);
            Button furnish = MakeButton("Furniture", panel, "가구 놓기", pillSprite, null, new Vector2(236f, 92f));
            SetSliced(furnish.GetComponent<Image>(), pillSprite, 2.2f);
            FontLook.Size(furnish.GetComponentInChildren<Text>(), 34);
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
            done.onClick.AddListener(() => { if (TutorialState.Running) TutorialState.ClickDone(); else editor.Exit(); });
            doneButton = done;
            doneText = done.GetComponentInChildren<Text>();
        }

        // ---------- 메뉴 조각 ----------

        private void Show(Entry e, Pic pic, string label)
        {
            e.icon.sprite = Of(pic);
            e.label.text = label;
        }

        private Sprite Of(Pic pic) { return (int)pic < icons.Length ? icons[(int)pic] : null; }

        private Image Picture(Transform parent, Pic pic, float size, Vector2 offset)
        {
            Image img = NewRect("Icon", parent).gameObject.AddComponent<Image>();
            img.sprite = Of(pic);
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.rectTransform.anchoredPosition = offset;
            return img;
        }

        // 나무판의 한 칸 (다섯 칸으로 똑같이 나눠요). 그림과 글자 어디를 눌러도 돼요
        private Entry Slot(RectTransform bar, int index, Pic pic, string label, UnityEngine.Events.UnityAction act)
        {
            const float side = 34f, count = 5f;
            Button b = MakeButton("Slot_" + index, bar, null, null, null, Vector2.zero);
            b.GetComponent<Image>().color = Color.clear;
            RectTransform r = b.GetComponent<RectTransform>();
            r.anchorMin = new Vector2(index / count, 0f);
            r.anchorMax = new Vector2((index + 1) / count, 1f);
            float shift = side * (1f - 2f * index / count), end = side * (1f - 2f * (index + 1) / count);
            r.offsetMin = new Vector2(shift + 2f, 30f);
            r.offsetMax = new Vector2(end - 2f, -8f);
            Spots["slot_" + index] = r;
            Entry e = new Entry { root = b.gameObject, icon = Picture(b.transform, pic, 112f, new Vector2(0f, 25f)) };
            b.targetGraphic = e.icon;       // 누르는 동안 그림이 살짝 어두워져요
            e.label = MakeText("Label", b.transform, 35, TextAnchor.MiddleCenter);
            e.label.text = label;
            Row(e.label.rectTransform, 15f, 48f, 0f);      // 나무판에 그려 둔 크림색 띠 위
            FitText(e.label, 26);
            b.onClick.AddListener(() => { if (!home.IsMoving) act(); });
            return e;
        }

        // 양옆의 네모 단추와 나무 이름표. side: 0 왼쪽, 1 오른쪽 / row: 아래에서부터
        private Entry Side(RectTransform parent, float side, int row, Pic pic, string label, UnityEngine.Events.UnityAction act)
        {
            Button b = MakeButton("Side_" + pic, parent, null, null, null, new Vector2(168f, 172f));
            b.GetComponent<Image>().color = Color.clear;
            Spots["side_" + pic] = b.GetComponent<RectTransform>();
            Anchor(b.GetComponent<RectTransform>(), new Vector2(side, 0f), new Vector2(side < 0.5f ? Edge - 2f : 2f - Edge, 304f + row * 184f));
            Image badge = NewRect("Badge", b.transform).gameObject.AddComponent<Image>();
            badge.sprite = badgeSprite;
            badge.raycastTarget = false;
            badge.rectTransform.sizeDelta = new Vector2(138f, 138f);
            badge.rectTransform.anchoredPosition = new Vector2(0f, 19f);
            b.targetGraphic = badge;
            Entry e = new Entry { root = b.gameObject, icon = Picture(b.transform, pic, 92f, new Vector2(0f, 24f)) };
            RectTransform plate = NewRect("Plate", b.transform);
            Row(plate, 0f, 52f, 2f);
            Image wood = plate.gameObject.AddComponent<Image>();
            SetSliced(wood, pillSprite, 3.6f);
            wood.raycastTarget = false;
            e.label = MakeText("Label", plate, 30, TextAnchor.MiddleCenter);
            e.label.text = label;
            Fill(e.label.rectTransform);
            e.label.rectTransform.offsetMin = new Vector2(8f, 5f);
            e.label.rectTransform.offsetMax = new Vector2(-8f, 0f);
            FitText(e.label, 24);
            b.onClick.AddListener(() => { if (!home.IsMoving) act(); });
            return e;
        }
    }
}
