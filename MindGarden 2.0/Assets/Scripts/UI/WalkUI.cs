using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 산책 화면
    //  - 나가기 전: 같이 갈 반려동물을 한 마리 골라요. 몽이랑만 가도 괜찮아요. 지난번에 같이 간 친구가 골라져 있어요.
    //  - 산책 중: 화면을 비우고 왼쪽 아래에 조이스틱, 오른쪽 아래에 [정원으로], 오른쪽 위에 작은 지도만 보여요.
    //  - 지도: 빨간 표시가 나예요. 뾰족한 쪽이 지금 보고 있는 쪽이에요. 누르면 크게 볼 수 있어요.
    //  - 꿈 수첩을 찾으면 찻집과 온실을 지을 자리가 팻말로, 다 지으면 그 그림으로 지도에 보여요.
    public class WalkUI : GardenUIBase
    {
        [SerializeField] private MeadowController walk;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private SeedPickerUI messages;     // 안내 문구를 띄워 주는 곳

        [Header("산책 화면 그림")]
        [SerializeField] private Sprite mongiIcon;
        [SerializeField] private Sprite cardSprite;         // 고르지 않은 칸
        [SerializeField] private Sprite stickBase, stickKnob;

        [Header("지도")]
        [SerializeField] private Transform player;
        [SerializeField] private Camera cam;
        [SerializeField] private Sprite mapSprite, markerSprite;
        [Tooltip("찻집 자리의 팻말과 다 지은 찻집")]
        [SerializeField] private Sprite teaSignSprite, teaHouseSprite;
        [Tooltip("지도 그림이 담은 넓이의 절반 (미터)과 그 가운데 (초원 가운데에서 본 자리). 그림을 바꾸면 같이 바꿔 주세요.")]
        [SerializeField] private float mapHalf = 31f;
        [SerializeField] private Vector2 mapCenter = new Vector2(0f, 6.5f);

        [Header("사진 찍기")]
        [SerializeField] private PhotoUI photo;
        [SerializeField] private Sprite photoIcon, badgeSprite;

        private const float SmallMap = 262f, BigMap = 900f;

        private const string BuddyKey = "walk_buddy", HintKey = "walk_hint_map";

        private class Cell
        {
            public Button button;
            public Image back, icon;
            public Text name;
        }

        private readonly List<Cell> cells = new List<Cell>();
        private Window window;
        private Text note;
        private GameObject leave, stick, map, sit, shoot;
        private CanvasGroup rise;
        private GameObject waterButton;
        [Tooltip("앉아서 쓰는 일기와 편지")]
        [SerializeField] private LetterUI letters;
        private Text waterText;
        private float riseTime;
        [SerializeField] private WalkRest rest;
        [SerializeField] private WalkFinds finds;
        private GameObject pick, boatPhoto, sailOut;
        private Text riseText;
        private GameObject fish;
        private RectTransform penDiary, penLetter;
        private RectTransform smallMarker, bigMarker;
        [Tooltip("온실 자리의 팻말과 다 지은 온실")]
        [SerializeField] private Sprite greenSignSprite, greenHouseSprite;
        [Tooltip("선착장의 말뚝과 다 지은 선착장")]
        [SerializeField] private Sprite pierSignSprite, pierSprite;
        [Tooltip("식당 자리의 팻말과 다 지은 식당")]
        [SerializeField] private Sprite dinerSignSprite, dinerSprite;
        private readonly Image[] teaMarks = new Image[2], greenMarks = new Image[2], pierMarks = new Image[2], dinerMarks = new Image[2];       // 작은 지도, 큰 지도
        private RectTransform teaLabel, greenLabel, pierLabel, dinerLabel;
        private Window mapWindow;
        private Action<Pet> onGo;
        private int chosen;         // 0 = 몽이랑만, 1부터는 반려동물 순서

        protected override int SortingOrder { get { return 8; } }

        private void OnEnable()
        {
            MeadowController.Changed += Refresh;
            MongiDreams.Changed += MarkDreams;
        }

        private void OnDisable()
        {
            MeadowController.Changed -= Refresh;
            MongiDreams.Changed -= MarkDreams;
        }

        private void Start() { Refresh(); }

        private void Refresh()
        {
            bool show = MeadowController.Active && !WalkRest.Resting;      // 앉아 쉬는 동안에는 화면을 비워요
            if (leave != null) leave.SetActive(show);
            if (stick != null) stick.SetActive(show);
            if (map != null) map.SetActive(show);
            if (shoot != null) shoot.SetActive(show);
            if (sit != null && !show) sit.SetActive(false);
            if (pick != null && !show) pick.SetActive(false);
            if (sailOut != null && !show) sailOut.SetActive(false);
            if (rise != null) rise.gameObject.SetActive(WalkRest.Resting);
            MarkDreams();
            if (mapWindow != null && !MeadowController.Active) mapWindow.root.SetActive(false);
        }

        // ---------- 앉아서 쉬기 ----------

        /// <summary>앉을 자리 가까이에 있으면 [앉아서 쉬기]를 보여 줘요</summary>
        public void ShowSit(bool near)
        {
            near = near && !pick.activeSelf;        // 주울 것이 있으면 그쪽이 먼저예요
            if (sit.activeSelf != near) sit.SetActive(near);
        }

        /// <summary>반짝이는 물건 가까이에 있으면 [주워 보기]를 보여 줘요</summary>
        public void ShowPick(bool near)
        {
            if (pick.activeSelf != near) pick.SetActive(near);
        }

        /// <summary>선착장의 배 가까이에 있으면 [배 타기]를 보여 줘요</summary>
        public void ShowSail(bool near)
        {
            if (sailOut == null) return;
            near = near && !pick.activeSelf && !sit.activeSelf;
            if (sailOut.activeSelf != near) sailOut.SetActive(near);
        }

        /// <summary>앉거나 일어났을 때</summary>
        public void OnRest(bool on)
        {
            Refresh();
            // 정원에서는 메뉴를 잠깐 치워요 (몽이의 말과 안내는 보여요)
            if (!MeadowController.Active) ShowOthersIf(u => !on || u is MongiTalkUI || u == messages || u is LetterUI || u is DiaryWriteUI || u is DiaryEditUI || u is NoteUI || u is ConfirmUI || u is HelpUI);
            if (!on) return;
            bool deck = WalkRest.Current != null && WalkRest.Current.At == WalkRest.Place.Deck;
            bool boat = WalkRest.Current != null && WalkRest.Current.At == WalkRest.Place.Boat;
            Arrange(boat);
            bool fishing = boat || (WalkRest.Current != null && WalkRest.Current.At == WalkRest.Place.Pier);
            fish.SetActive(fishing);
            fish.GetComponent<RectTransform>().anchoredPosition = new Vector2(boat ? -182f : 0f, 168f);
            ShowWaterButton(deck, false);
            riseTime = deck || fishing ? 5f : 0f;       // 데크의 [물속 보기], 선착장과 배의 [낚시하기]는 처음에 보여 줘요
            rise.alpha = 0f;
            rise.blocksRaycasts = false;
            if (PlayerPrefs.GetInt("walk_hint_write", 0) == 1) return;
            PlayerPrefs.SetInt("walk_hint_write", 1);
            messages.Toast("쉬고 싶은 만큼 쉬어요.\n화면을 누르면 일기나 편지를 쓸 수 있어요.");
        }

        public void Say(string text) { messages.Toast(text); }

        // 배에서는 [일기 쓰기] [편지 쓰기] / [사진 찍기] [돌아가기]로 놓아요
        private void Arrange(bool boat)
        {
            RectTransform r = rise.GetComponent<RectTransform>();
            r.sizeDelta = new Vector2(boat ? 344f : 340f, 132f);
            r.anchoredPosition = new Vector2(boat ? 182f : 0f, 90f);
            riseText.text = boat ? "돌아가기" : "일어나기";
            penDiary.anchoredPosition = new Vector2(boat ? -364f : -182f, 20f);
            penLetter.anchoredPosition = new Vector2(boat ? 0f : 182f, 20f);
            boatPhoto.SetActive(boat);
        }

        /// <summary>연못 데크에 앉았을 때의 [물속 보기]</summary>
        public void ShowWaterButton(bool on, bool looking)
        {
            waterButton.SetActive(on);
            waterText.text = looking ? "풍경 보기" : "물속 보기";
            if (looking) riseTime = Mathf.Max(riseTime, 3f);
        }

        /// <summary>[일기 쓰기], [편지 쓰기], [일어나기]를 잠깐 보여 줘요. 누르지 않으면 다시 사라져요</summary>
        public void ShowRise() { if (!SeaTrip.Busy && !Fishing.On) riseTime = 5f; }

        /// <summary>단추를 바로 치워요 (낚시를 시작할 때)</summary>
        public void HideRise()
        {
            riseTime = 0f;
            rise.alpha = 0f;
            rise.blocksRaycasts = false;
        }

        // 쓰러 가면 단추를 바로 치워요
        private void Write(bool letter)
        {
            if (!WalkRest.Resting || TeaHouse.Busy || SeaDiner.Busy || SeaTrip.Busy || DreamStory.Running) return;
            HideRise();
            if (letter) letters.OpenWrite(); else letters.OpenDiary();
        }

        protected override void Update()
        {
            base.Update();
            if (!rise.gameObject.activeSelf) return;
            riseTime = Mathf.Max(0f, riseTime - Time.unscaledDeltaTime);
            rise.alpha = Mathf.MoveTowards(rise.alpha, riseTime > 0f ? 1f : 0f, Time.unscaledDeltaTime * (riseTime > 0f ? 5f : 1.5f));
            rise.blocksRaycasts = riseTime > 0f;
        }

        // ---------- 지도 ----------

        private void LateUpdate()
        {
            if (!MeadowController.Active) return;
            Mark(smallMarker, SmallMap);
            if (mapWindow.root.activeSelf) Mark(bigMarker, BigMap);
        }

        private void Mark(RectTransform marker, float size)
        {
            Vector3 p = player.position - walk.Nav.transform.position;
            marker.anchoredPosition = OnMap(p.x, p.z, size);
            marker.localRotation = Quaternion.Euler(0f, 0f, -cam.transform.eulerAngles.y);
        }

        // 초원의 자리를 지도 위의 자리로 (지도 가운데에서부터)
        private Vector2 OnMap(float x, float z, float size)
        {
            Vector2 at = Vector2.ClampMagnitude(new Vector2(x - mapCenter.x, z - mapCenter.y) / mapHalf, 0.93f);
            return at * (size * 0.5f);
        }

        private void MakeMap()
        {
            // 작은 지도
            RectTransform small = PicturePart("Map", Safe, mapSprite, SmallMap);
            Anchor(small, new Vector2(1f, 1f), new Vector2(-Edge, -Edge));
            Image face = small.GetComponent<Image>();
            face.raycastTarget = true;
            Button open = small.gameObject.AddComponent<Button>();
            open.targetGraphic = face;
            open.onClick.AddListener(AudioManager.Tap);
            open.onClick.AddListener(() => ShowWindow(mapWindow));
            teaMarks[0] = PicturePart("Tea", small, teaSignSprite, 62f).GetComponent<Image>();
            teaMarks[0].rectTransform.anchoredPosition = OnMap(6.9f, -12.0f, SmallMap);
            greenMarks[0] = PicturePart("Green", small, greenSignSprite, 62f).GetComponent<Image>();
            greenMarks[0].rectTransform.anchoredPosition = OnMap(9.2f, -0.6f, SmallMap);
            pierMarks[0] = PicturePart("Pier", small, pierSignSprite, 62f).GetComponent<Image>();
            pierMarks[0].rectTransform.anchoredPosition = OnMap(7.2f, 29.8f, SmallMap);
            dinerMarks[0] = PicturePart("Diner", small, dinerSignSprite, 62f).GetComponent<Image>();
            dinerMarks[0].rectTransform.anchoredPosition = OnMap(-6.0f, 24.6f, SmallMap);
            smallMarker = PicturePart("Me", small, markerSprite, 86f);
            map = small.gameObject;
            map.SetActive(false);

            // 지도 아래의 사진 단추
            Button take = MakeButton("Photo", Safe, null, null, null, new Vector2(168f, 172f));
            take.GetComponent<Image>().color = Color.clear;
            Anchor(take.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-91f, -322f));
            RectTransform badge = PicturePart("Badge", take.transform, badgeSprite, 138f);
            badge.anchoredPosition = new Vector2(0f, 19f);
            take.targetGraphic = badge.GetComponent<Image>();
            PicturePart("Icon", take.transform, photoIcon, 92f).anchoredPosition = new Vector2(0f, 24f);
            RectTransform plate = NewRect("Plate", take.transform);
            Row(plate, 0f, 52f, 2f);
            Image wood = plate.gameObject.AddComponent<Image>();
            SetSliced(wood, pillSprite, 3.6f);
            wood.raycastTarget = false;
            Text word = MakeText("Label", plate, 30, TextAnchor.MiddleCenter);
            word.text = "사진";
            Fill(word.rectTransform);
            word.rectTransform.offsetMin = new Vector2(8f, 5f);
            take.onClick.AddListener(() => photo.Open());
            shoot = take.gameObject;
            shoot.SetActive(false);

            // 큰 지도
            RectTransform big = PicturePart("BigMap", mapWindow.panel, mapSprite, BigMap);
            Anchor(big, new Vector2(0.5f, 0f), new Vector2(0f, 132f));
            MapLabel(big, "큰 나무 언덕", 8.6f, 12.9f);
            MapLabel(big, "모래사장", 0.5f, 19.2f);
            MapLabel(big, "등대 쪽", -13.5f, 20.6f);
            MapLabel(big, "연못", -8.2f, -8.2f);
            MapLabel(big, "정원으로 가는 문", 0f, -22.2f);
            teaMarks[1] = PicturePart("Tea", big, teaSignSprite, 128f).GetComponent<Image>();
            teaMarks[1].rectTransform.anchoredPosition = OnMap(6.9f, -12.0f, BigMap);
            teaLabel = MapLabel(big, "찻집", 8.2f, -6.7f);
            greenMarks[1] = PicturePart("Green", big, greenSignSprite, 128f).GetComponent<Image>();
            greenMarks[1].rectTransform.anchoredPosition = OnMap(9.2f, -0.6f, BigMap);
            greenLabel = MapLabel(big, "온실", 10.2f, 4.9f);
            pierMarks[1] = PicturePart("Pier", big, pierSignSprite, 128f).GetComponent<Image>();
            pierMarks[1].rectTransform.anchoredPosition = OnMap(7.2f, 29.8f, BigMap);
            pierLabel = MapLabel(big, "선착장", 7.5f, 23.6f);
            dinerMarks[1] = PicturePart("Diner", big, dinerSignSprite, 128f).GetComponent<Image>();
            dinerMarks[1].rectTransform.anchoredPosition = OnMap(-6.2f, 26.2f, BigMap);
            dinerLabel = MapLabel(big, "식당", -6.4f, 31.3f);
            bigMarker = PicturePart("Me", big, markerSprite, 156f);
            Text tip = MakeText("Tip", mapWindow.panel, 34, TextAnchor.MiddleCenter);
            tip.text = "빨간 표시가 나예요. 뾰족한 쪽이 지금 보고 있는 쪽이에요.";
            Row(tip.rectTransform, 62f, 56f, 60f);
            FitText(tip, 24);
        }

        // 찻집, 온실, 선착장, 식당 자리: 수첩을 찾기 전에는 보이지 않아요
        private void MarkDreams()
        {
            if (teaLabel == null || greenLabel == null || pierLabel == null || dinerLabel == null) return;
            Mark(DreamBook.Tea, teaMarks, teaLabel, teaSignSprite, teaHouseSprite, "찻집 자리", "짓고 있는 찻집");
            Mark(DreamBook.Green, greenMarks, greenLabel, greenSignSprite, greenHouseSprite, "온실 자리", "짓고 있는 온실");
            Mark(DreamBook.Pier, pierMarks, pierLabel, pierSignSprite, pierSprite, "선착장 자리", "짓고 있는 선착장");
            Mark(DreamBook.Diner, dinerMarks, dinerLabel, dinerSignSprite, dinerSprite, "식당 자리", "짓고 있는 식당");
        }

        private static void Mark(string id, Image[] marks, RectTransform label, Sprite sign, Sprite house, string empty, string rising)
        {
            DreamInfo dream = DreamBook.Find(id);
            bool show = MongiDreams.Found, done = show && MongiDreams.Done(dream);
            foreach (Image m in marks)
            {
                m.gameObject.SetActive(show);
                m.sprite = done ? house : sign;
            }
            label.gameObject.SetActive(show);
            string name = done ? dream.name : show && MongiDreams.Of(id).stage > 0 ? rising : empty;
            label.GetComponentsInChildren<Text>(true)[0].text = name;
            label.sizeDelta = new Vector2(name.Length * 34f + 44f, 58f);
        }

        private RectTransform MapLabel(RectTransform big, string text, float x, float z)
        {
            RectTransform r = NewRect("Label_" + text, big);
            r.sizeDelta = new Vector2(text.Length * 34f + 44f, 58f);
            r.anchoredPosition = OnMap(x, z, BigMap);
            Image back = r.gameObject.AddComponent<Image>();
            SetSliced(back, cardSprite, 1.7f);
            back.raycastTarget = false;
            Text t = MakeText("Text", r, 32, TextAnchor.MiddleCenter);
            t.text = text;
            Fill(t.rectTransform);
            FitText(t, 22);
            return r;
        }

        public void OpenChoose(Action<Pet> go)
        {
            onGo = go;
            chosen = Mathf.Clamp(PlayerPrefs.GetInt(BuddyKey, 1), 0, pets.Pets.Count);
            note.text = pets.Pets.Count == 0 ? "몽이가 벌써 문 앞에서 기다려요." : "몽이는 늘 같이 가요. 반려동물도 한 친구 데려갈까요?";
            int count = Mathf.Min(cells.Count, pets.Pets.Count + 1);
            for (int i = 0; i < cells.Count; i++)
            {
                Cell c = cells[i];
                c.button.gameObject.SetActive(i < count);
                if (i >= count) continue;
                c.button.GetComponent<RectTransform>().anchoredPosition = new Vector2((i - (count - 1) * 0.5f) * 232f, -PanelTop - 160f);
                Pet p = i == 0 ? null : pets.Pets[i - 1];
                c.icon.sprite = p != null ? p.Definition.IconOf(p.Entry.color) : mongiIcon;
                c.name.text = p != null ? pets.NameOf(p.Entry) : "몽이랑만";
                Row(c.name.rectTransform, 26f, 52f, 12f);
            }
            Mark();
            ShowWindow(window);
        }

        private void Pick(int i)
        {
            chosen = i;
            Mark();
        }

        private void Mark()
        {
            for (int i = 0; i < cells.Count; i++) SetSliced(cells[i].back, i == chosen ? buttonSprite : cardSprite, i == chosen ? 2.2f : 1f);
        }

        private void Close() { window.root.SetActive(false); }

        private void Go()
        {
            Close();
            PlayerPrefs.SetInt(BuddyKey, chosen);
            Pet buddy = chosen > 0 && chosen <= pets.Pets.Count ? pets.Pets[chosen - 1] : null;
            if (onGo != null) onGo(buddy);
        }

        /// <summary>초원에 처음 나왔을 때 한 번만 조작을 알려 줘요</summary>
        public void Welcome()
        {
            if (PlayerPrefs.GetInt(HintKey, 0) == 1) return;
            PlayerPrefs.SetInt(HintKey, 1);
            messages.Toast("왼쪽 아래 동그라미를 밀면 걷고, 다른 곳을 밀면 둘러봐요.\n길을 모를 때는 오른쪽 위 지도를 눌러 보세요.");
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "산책 갈까요?", 720f, Close);
            RectTransform p = window.panel;
            note = MakeText("Note", p, 34, TextAnchor.MiddleCenter);
            TopRow(note.rectTransform, PanelTop + 84f, 56f, 60f);
            FitText(note, 24);

            for (int i = 0; i < 4; i++)
            {
                int index = i;
                Cell c = new Cell();
                c.button = MakeButton("Buddy_" + i, p, null, disabledSprite, null, new Vector2(220f, 256f));
                Anchor(c.button.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), Vector2.zero);
                c.button.transition = Selectable.Transition.None;      // 칸 색은 "고른 친구" 표시로 써요
                c.button.onClick.AddListener(() => Pick(index));
                c.back = c.button.GetComponent<Image>();
                RectTransform r = NewRect("Icon", c.button.transform);
                Row(r, 82f, 156f, 20f);
                c.icon = r.gameObject.AddComponent<Image>();
                c.icon.preserveAspect = true;
                c.icon.raycastTarget = false;
                c.name = MakeText("Name", c.button.transform, 32, TextAnchor.MiddleCenter);
                FitText(c.name, 20);
                cells.Add(c);
            }

            Button go = MakeButton("Go", p, "산책 가기", buttonSprite, null, new Vector2(520f, 128f));
            Anchor(go.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 60f));
            go.onClick.AddListener(Go);

            Button back = MakeButton("Leave", Safe, "정원으로", pillSprite, null, new Vector2(340f, 132f));
            Anchor(back.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 60f));
            back.onClick.AddListener(() => walk.AskLeave());
            leave = back.gameObject;
            leave.SetActive(false);

            Button down = MakeButton("Sit", Safe, "앉아서 쉬기", buttonSprite, null, new Vector2(340f, 132f));
            Anchor(down.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 212f));
            down.onClick.AddListener(() => rest.SitNear());
            sit = down.gameObject;
            sit.SetActive(false);

            Button take = MakeButton("Pick", Safe, "주워 보기", buttonSprite, null, new Vector2(340f, 132f));
            Anchor(take.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 212f));
            take.onClick.AddListener(() => finds.PickNear());
            pick = take.gameObject;
            pick.SetActive(false);

            Button ship = MakeButton("Sail", Safe, "배 타기", buttonSprite, null, new Vector2(340f, 132f));
            Anchor(ship.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 212f));
            ship.onClick.AddListener(() => { if (SeaTrip.Instance != null) SeaTrip.Instance.Ask(); });
            sailOut = ship.gameObject;
            sailOut.SetActive(false);

            Button up = MakeButton("Rise", Safe, "일어나기", pillSprite, null, new Vector2(340f, 132f));
            Anchor(up.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 90f));
            up.onClick.AddListener(() => { if (WalkRest.Current != null) WalkRest.Current.Rise(); });
            riseText = up.GetComponentInChildren<Text>();
            rise = up.gameObject.AddComponent<CanvasGroup>();
            up.gameObject.SetActive(false);
            for (int i = 0; i < 2; i++)
            {
                bool letter = i == 1;
                Button pen = MakeButton(letter ? "Letter" : "Diary", up.transform, letter ? "편지 쓰기" : "일기 쓰기", buttonSprite, null, new Vector2(344f, 132f));
                RectTransform r = pen.GetComponent<RectTransform>();
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
                r.pivot = new Vector2(0.5f, 0f);
                r.anchoredPosition = new Vector2(letter ? 182f : -182f, 20f);
                pen.onClick.AddListener(() => Write(letter));
                if (letter) penLetter = r; else penDiary = r;
            }
            Button snap = MakeButton("BoatPhoto", up.transform, "사진 찍기", buttonSprite, null, new Vector2(344f, 132f));
            RectTransform sr = snap.GetComponent<RectTransform>();
            sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(0.5f, 0.5f);
            sr.anchoredPosition = new Vector2(-364f, 0f);
            snap.onClick.AddListener(() => { if (SeaTrip.Out && !SeaTrip.Busy) photo.Open(); });
            boatPhoto = snap.gameObject;
            boatPhoto.SetActive(false);
            Button water = MakeButton("Water", up.transform, "물속 보기", buttonSprite, null, new Vector2(340f, 132f));
            RectTransform w = water.GetComponent<RectTransform>();
            w.anchorMin = w.anchorMax = new Vector2(0.5f, 1f);
            w.pivot = new Vector2(0.5f, 0f);
            w.anchoredPosition = new Vector2(0f, 168f);
            water.onClick.AddListener(() => { if (PondDream.Instance != null) PondDream.Instance.ToggleLook(); });
            waterText = water.GetComponentInChildren<Text>();
            waterButton = water.gameObject;
            waterButton.SetActive(false);

            Button rod = MakeButton("Fish", up.transform, "낚시하기", buttonSprite, null, new Vector2(480f, 140f));
            RectTransform f = rod.GetComponent<RectTransform>();
            f.anchorMin = f.anchorMax = new Vector2(0.5f, 1f);
            f.pivot = new Vector2(0.5f, 0f);
            f.anchoredPosition = new Vector2(0f, 168f);
            rod.onClick.AddListener(() => { if (Fishing.Instance != null) Fishing.Instance.Begin(); });
            fish = rod.gameObject;
            fish.SetActive(false);

            // 조이스틱: 왼쪽 아래의 넓은 자리 어디를 눌러도 돼요
            RectTransform area = NewRect("Stick", Safe);
            Anchor(area, Vector2.zero, Vector2.zero);
            area.sizeDelta = new Vector2(500f, 520f);
            area.gameObject.AddComponent<Image>().color = Color.clear;
            Vector2 at = new Vector2(214f, 232f);
            RectTransform ring = PicturePart("Ring", area, stickBase, 300f);
            ring.anchorMin = ring.anchorMax = Vector2.zero;
            RectTransform knob = PicturePart("Knob", ring, stickKnob, 142f);
            area.gameObject.AddComponent<WalkStick>().Setup(ring, knob, at);
            stick = area.gameObject;
            stick.SetActive(false);

            mapWindow = MakeWindow(canvas, "산책 지도", 1250f, () => mapWindow.root.SetActive(false));
            MakeMap();
        }

        private static RectTransform PicturePart(string name, Transform parent, Sprite sprite, float size)
        {
            RectTransform r = NewRect(name, parent);
            r.sizeDelta = new Vector2(size, size);
            Image img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return r;
        }
    }
}
