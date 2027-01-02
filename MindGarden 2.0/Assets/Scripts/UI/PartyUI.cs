using System;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 초대장, 생일 카드, 생일 적기, 잔치의 단추
    //  - 카드와 초대장은 정원이나 초원에서 창이 모두 닫혀 있고 한가할 때 나와요.
    //  - 생일은 한 번만 물어봐요. 나중에 설정에서 적거나 지울 수 있어요. [쉬어 가기] 중에는 묻지 않아요.
    //  - 초대장을 접어 두면 그날은 다시 나오지 않아요. 상은 초원에서 그대로 기다려요.
    public class PartyUI : GardenUIBase
    {
        [SerializeField] private HomeController home;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private MeadowController walk;
        [SerializeField] private MeadowParty party;
        [SerializeField] private Sprite mongiSprite, cardSprite, tapeSprite, cakeSprite, partySprite;

        private const string InvitedKey = "party_invited";
        private const float CalmSeconds = 4f, AskSeconds = 45f;
        private static readonly Color TitleColor = new Color(0.41f, 0.26f, 0.16f);

        private Window card, ask, mine, shot;
        private RawImage shotPicture;
        private Text shotNote, shotSave;
        private Button shotButton;
        private Texture2D shotTexture;
        private byte[] shotJpg;
        private string shotName;
        private RectTransform cardBody, askBody, mineBody;
        private GameObject table, candle, near;
        private Text headline, mainLabel, nearText, number, number2;
        private Button mainButton;
        private PartyKind kind;
        private bool finished;
        private float calm, look;
        private int month = 1, day = 1;

        /// <summary>설정 창을 다시 그리게 알려 줘요</summary>
        public event Action Changed;

        protected override int SortingOrder { get { return 15; } }
        protected override int RestingOrder { get { return 7; } }        // 초원의 단추는 산책 지도 아래에

        // ---------- 언제 나오는지 ----------

        private bool Calm
        {
            get
            {
                if (TutorialState.Running || TutorialState.Due || DreamStory.Running || AnyWindowOpen || TitleUI.Showing || LoadingScreen.Covering) return false;
                if (TeaHouse.Busy || GreenHouse.Busy || SeaDiner.Busy || SeaTrip.Busy || MeadowParty.Busy || MeadowParty.On || WalkRest.Resting || VisitController.Active) return false;
                if (MeadowController.Active) return !walk.IsMoving;
                return !home.Inside && !home.IsMoving && !walk.IsMoving;
            }
        }

        protected override void Update()
        {
            base.Update();
            calm = Calm && !Hidden ? calm + Time.unscaledDeltaTime : 0f;
            look -= Time.unscaledDeltaTime;
            if (calm < CalmSeconds || look > 0f) return;
            look = 1f;
            bool late;
            int year = Birthday.CardDue(out late);
            if (year > 0) { ShowBirthday(year, late); return; }
            if (MeadowParty.ThreeDue && PlayerPrefs.GetString(InvitedKey, "") != DateTime.Now.ToString("yyyy-MM-dd")) { ShowInvitation(); return; }
            if (calm >= AskSeconds && !MeadowController.Active && !RestMode.On && !Birthday.Asked && !Birthday.Has) Ask();
        }

        // ---------- 카드와 초대장 ----------

        private void ShowBirthday(int year, bool late)
        {
            Birthday.TakeCard(year);        // 게임이 꺼져도 카드는 수첩에 남아요
            if (MeadowParty.Instance != null) MeadowParty.Instance.Show();
            string[] lines = late ? new[] { "생일상은 치우지 않고", "그대로 두었어요.", "언제 와도 좋은 날이니까요." } : new[] { "태어나 줘서 고마워요.", "오늘은 아무것도 안 해도", "축하받는 날이에요." };
            DrawCard(cakeSprite, late ? "조금 늦었지만, 축하해요!" : "생일 축하해요!", lines, "파티에 가기", "카드만 받을게요", () =>
            {
                Birthday.EndParty(year);
                if (MeadowParty.Instance != null) MeadowParty.Instance.Show();
                FoldCard();
            });
            AudioManager.Play(SfxId.Success);
        }

        private void ShowInvitation()
        {
            PlayerPrefs.SetString(InvitedKey, DateTime.Now.ToString("yyyy-MM-dd"));
            PlayerPrefs.Save();
            DrawCard(partySprite, "초대장", new[] { "연못, 찻집, 온실까지", "우리가 꿈을 셋이나 이뤘어요!", "초원에 작은 상을 차려 뒀어요." }, "잔치에 가기", "나중에 갈게요", FoldCard);
            AudioManager.Play(SfxId.Discover);
        }

        private void DrawCard(Sprite drawing, string title, string[] lines, string go, string later, UnityEngine.Events.UnityAction fold)
        {
            cardBody = Fresh(cardBody, card.panel);
            Image tape = Picture(cardBody, tapeSprite, new Vector2(170f, 60f), new Vector2(0.5f, 1f), new Vector2(0f, 26f));
            tape.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -3f);
            Picture(cardBody, drawing, new Vector2(680f, 450f), new Vector2(0.5f, 1f), new Vector2(0f, -70f));
            FitText(Words(cardBody, title, 60, 540f, 92f, TitleColor), 36);
            for (int i = 0; i < lines.Length; i++) FitText(Words(cardBody, lines[i], 43, 668f + i * 70f, 64f, TextDark), 26);
            Words(cardBody, "- 몽이가 -", 36, 904f, 56f, TextSoft);
            Big(cardBody, go, new Vector2(0f, 190f), buttonSprite).onClick.AddListener(Go);
            Button small = MakeButton("Later", cardBody, later, null, null, new Vector2(460f, 96f));
            small.GetComponent<Image>().color = Color.clear;
            Text t = small.GetComponentInChildren<Text>();
            FontLook.Size(t, 35);
            t.color = TextSoft;
            Anchor(small.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 70f));
            small.onClick.AddListener(fold);
            ShowWindow(card);
        }

        private void FoldCard() { card.root.SetActive(false); }

        private void Go()
        {
            FoldCard();
            if (MeadowController.Active) party.Begin(); else walk.GoParty();
        }

        // ---------- 생일 적기 ----------

        private void Ask()
        {
            Birthday.Asked = true;      // 닫아도 다시 묻지 않아요
            OpenAsk(true);
        }

        private void OpenAsk(bool mongiAsks)
        {
            month = Birthday.Has ? Birthday.Month : 1;
            day = Birthday.Has ? Birthday.Day : 1;
            askBody = Fresh(askBody, ask.panel);
            Picture(askBody, mongiSprite, new Vector2(190f, 190f), new Vector2(0.5f, 1f), new Vector2(0f, -80f));
            Words(askBody, mongiAsks ? "\"생일이 언제예요?\n그날 꼭 축하해 주고 싶어요.\"" : "\"언제 축하하면 될까요?\"", 45, 282f, 132f, TextDark);
            number = Dial(-180f, "월", d => { month = Turn(month, d, 12); day = Mathf.Min(day, Birthday.DaysIn(month)); });
            number2 = Dial(180f, "일", d => day = Turn(day, d, Birthday.DaysIn(month)));
            ShowDate();
            FitText(Words(askBody, "태어난 해는 묻지 않아요. 이 휴대폰에만 적어 둬요.", 31, 728f, 50f, TextSoft), 22);
            Button no = Big(askBody, mongiAsks ? "다음에요" : "그만두기", new Vector2(-210f, 64f), disabledSprite), yes = Big(askBody, mongiAsks ? "알려 주기" : "이 날로 하기", new Vector2(210f, 64f), buttonSprite);
            foreach (Button b in new[] { no, yes }) b.GetComponent<RectTransform>().sizeDelta = new Vector2(400f, 122f);
            no.onClick.AddListener(() =>
            {
                ask.root.SetActive(false);
                if (mongiAsks) messages.Toast("괜찮아요. 나중에 [설정 > 내 기록]에서\n언제든 적을 수 있어요.");
            });
            yes.onClick.AddListener(() =>
            {
                Birthday.Set(month, day);
                ask.root.SetActive(false);
                AudioManager.Play(SfxId.Success);
                messages.Toast(month + "월 " + day + "일, 꼭 기억할게요.");
                if (Changed != null) Changed();
            });
            ShowWindow(ask);
        }

        private static int Turn(int now, int by, int most) { return (now - 1 + by + most) % most + 1; }

        private void ShowDate()
        {
            number.text = month.ToString();
            number2.text = day.ToString();
        }

        // 위아래로 넘기는 숫자 칸
        private Text Dial(float x, string unit, Action<int> turn)
        {
            RectTransform box = NewRect("Dial", askBody);
            box.sizeDelta = new Vector2(250f, 272f);
            Anchor(box, new Vector2(0.5f, 1f), new Vector2(x - 20f, -436f));
            SetSliced(box.gameObject.AddComponent<Image>(), disabledSprite, 2f);
            Text t = MakeText("Number", box, 86, TextAnchor.MiddleCenter);
            TopRow(t.rectTransform, 76f, 116f, 10f);
            for (int i = 0; i < 2; i++)
            {
                int by = i == 0 ? 1 : -1;
                Button b = MakeButton(by > 0 ? "Up" : "Down", box, by > 0 ? "+" : "-", pillSprite, null, new Vector2(190f, 66f));
                SetSliced(b.GetComponent<Image>(), pillSprite, 2.8f);
                FontLook.Size(b.GetComponentInChildren<Text>(), 44);
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, by > 0 ? 1f : 0f), new Vector2(0f, by > 0 ? -14f : 18f));
                b.onClick.AddListener(() =>
                {
                    turn(by);
                    ShowDate();
                });
            }
            Text u = MakeText("Unit", askBody, 46, TextAnchor.MiddleLeft);
            u.text = unit;
            u.rectTransform.sizeDelta = new Vector2(70f, 90f);
            Anchor(u.rectTransform, new Vector2(0.5f, 1f), new Vector2(x + 148f, -524f));
            return t;
        }

        // ---------- 설정의 [내 생일] ----------

        /// <summary>설정에서 열어요. 아직 안 적었으면 바로 적는 창이 나와요</summary>
        public void OpenMine()
        {
            if (!Birthday.Has) { OpenAsk(false); return; }
            mineBody = Fresh(mineBody, mine.panel);
            mine.panel.Find("Close").SetAsLastSibling();
            RectTransform row = NewRect("Row", mineBody);
            TopRow(row, 230f, 190f, 62f);
            SetSliced(row.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            Picture(row, cakeSprite, new Vector2(212f, 144f), new Vector2(0f, 0.5f), new Vector2(28f, 4f));
            Text a = MakeText("Date", row, 46, TextAnchor.MiddleLeft), b = MakeText("About", row, 32, TextAnchor.MiddleLeft);
            a.text = Birthday.Month + "월 " + Birthday.Day + "일";
            b.text = "이날 몽이가 축하해 줘요.";
            b.color = TextSoft;
            foreach (Text t in new[] { a, b })
            {
                TopRow(t.rectTransform, t == a ? 28f : 100f, t == a ? 68f : 52f, 0f);
                t.rectTransform.offsetMin = new Vector2(268f, t.rectTransform.offsetMin.y);
                t.rectTransform.offsetMax = new Vector2(-28f, t.rectTransform.offsetMax.y);
                FitText(t, 24);
            }
            Button change = Big(mineBody, "날짜 바꾸기", new Vector2(-226f, 246f), buttonSprite), erase = Big(mineBody, "지우기", new Vector2(226f, 246f), disabledSprite);
            foreach (Button k in new[] { change, erase }) k.GetComponent<RectTransform>().sizeDelta = new Vector2(430f, 122f);
            change.onClick.AddListener(() => { mine.root.SetActive(false); OpenAsk(false); });
            erase.onClick.AddListener(() => confirm.Open("생일을 지울까요?", "이제 생일 카드가 오지 않아요.\n받은 카드는 수첩에 남아요.", "지우기", "그대로 두기", () =>
            {
                Birthday.Erase();
                mine.root.SetActive(false);
                if (Changed != null) Changed();
            }));
            Words(mineBody, "월과 일만 이 휴대폰에 적어 둬요. 서버에는 올리지 않아요.\n휴대폰을 바꾸면 다시 적어 주세요.", 31, 578f, 110f, TextSoft);
            ShowWindow(mine);
        }

        // ---------- 잔치의 단추 ----------

        public void ShowNear(PartyKind k)
        {
            if (near == null) return;       // 화면이 아직 만들어지기 전
            bool on = k != PartyKind.None;
            if (near.activeSelf != on) near.SetActive(on);
            string label = k == PartyKind.Birthday ? "생일 파티 하기" : "잔치 열기";
            if (on && nearText.text != label) nearText.text = label;
        }

        /// <summary>잔치 화면을 열어요. after: 촛불을 껐거나 이야기를 들은 뒤</summary>
        public void Open(PartyKind k, bool after)
        {
            kind = k;
            finished = after;
            candle.SetActive(false);
            headline.text = after ? "쉬고 싶은 만큼 놀다 가요." : k == PartyKind.Birthday ? "오늘의 주인공이 왔어요!" : "모두 모였어요!";
            mainLabel.text = after ? "그만 놀기" : k == PartyKind.Birthday ? "촛불 끄기" : "이야기 듣기";
            ShowOthers(false);
            table.SetActive(true);
        }

        public void Candle()
        {
            table.SetActive(false);
            candle.SetActive(true);
        }

        public void Hide()
        {
            if (table == null || candle == null) return;
            table.SetActive(false);
            candle.SetActive(false);
            FoldShot();
        }

        /// <summary>잔치가 끝났을 때 다른 화면을 되돌려요</summary>
        public void Close()
        {
            Hide();
            ShowOthers(true);
        }

        private void Main()
        {
            if (MeadowParty.Busy) return;
            if (finished) party.Leave(); else if (kind == PartyKind.Birthday) party.ToCake(); else party.ToStory();
        }

        // ---------- 찍은 사진 ----------

        /// <summary>방금 찍은 사진을 보여 줘요. kept: 수첩에 잘 남았는지</summary>
        public void ShowShot(byte[] jpg, bool kept)
        {
            FoldShot();
            if (jpg == null) { headline.text = "사진을 찍지 못했어요. 다시 눌러 주세요."; return; }
            shotJpg = jpg;
            shotName = PhotoStore.NewName();
            shotTexture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            shotTexture.LoadImage(jpg);
            shotPicture.texture = shotTexture;
            string place = kind == PartyKind.Birthday ? "수첩의 [이야기]에 있는 생일 카드" : "수첩의 [이야기]";
            shotNote.text = kept ? place + "에 붙여 두었어요.\n휴대폰 앨범에도 담을 수 있어요." : "수첩에는 붙이지 못했어요.\n휴대폰의 남은 공간을 확인해 주세요.";
            shotSave.text = "앨범에 저장";
            shotButton.interactable = true;
            headline.text = "예쁘게 찍혔어요!";
            ShowWindow(shot);
        }

        private void FoldShot()
        {
            if (shot == null) return;
            shot.root.SetActive(false);
            shotPicture.texture = null;
            if (shotTexture != null) Destroy(shotTexture);
            shotTexture = null;
            shotJpg = null;
        }

        private void SaveShot()
        {
            if (shotJpg == null) return;
            shotButton.interactable = false;
            byte[] mineJpg = shotJpg;
            StartCoroutine(PhotoStore.Save(mineJpg, shotName, r =>
            {
                if (shotJpg != mineJpg) return;      // 그사이 닫았거나 다시 찍었어요
                bool ok = r == PhotoStore.Result.Done;
                shotButton.interactable = !ok;
                shotSave.text = ok ? "저장했어요" : "앨범에 저장";
                shotNote.text = ok ? "휴대폰 앨범에 담아 두었어요!"
                    : r == PhotoStore.Result.NoPermission ? "사진 저장을 허용하면 담을 수 있어요."
                    : "저장하지 못했어요. 잠시 뒤에 다시 눌러 주세요.";
                if (ok) AudioManager.Play(SfxId.Success);
            }));
        }

        private void BuildShot(RectTransform canvas)
        {
            shot = MakeWindow(canvas, "그날의 사진", 1090f, FoldShot);
            RectTransform paper = NewRect("Photo", shot.panel);
            paper.sizeDelta = new Vector2(780f, 548f);
            Anchor(paper, new Vector2(0.5f, 1f), new Vector2(0f, -202f));
            paper.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
            SetSliced(paper.gameObject.AddComponent<Image>(), cardSprite, 2.6f);
            shotPicture = NewRect("Picture", paper).gameObject.AddComponent<RawImage>();
            Fill(shotPicture.rectTransform);
            shotPicture.rectTransform.offsetMin = Vector2.one * 24f;
            shotPicture.rectTransform.offsetMax = Vector2.one * -24f;
            shotPicture.raycastTarget = false;
            shotNote = Words(shot.panel, "", 34, 768f, 104f, TextSoft);
            FitText(shotNote, 26);
            shotButton = Big(shot.panel, "앨범에 저장", new Vector2(-226f, 76f), buttonSprite);
            shotSave = shotButton.GetComponentInChildren<Text>();
            shotButton.onClick.AddListener(SaveShot);
            Big(shot.panel, "좋아요", new Vector2(226f, 76f), disabledSprite).onClick.AddListener(FoldShot);
        }

        // ---------- 도구 ----------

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

        private Text Words(RectTransform parent, string text, int size, float top, float height, Color color)
        {
            Text t = MakeText("Text", parent, size, TextAnchor.MiddleCenter);
            t.text = text;
            t.color = color;
            TopRow(t.rectTransform, top, height, 50f);
            return t;
        }

        private Button Big(RectTransform parent, string label, Vector2 at, Sprite sprite)
        {
            Button b = MakeButton("Go", parent, label, sprite, null, new Vector2(440f, 122f));
            SetSliced(b.GetComponent<Image>(), sprite, 1.7f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), at);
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

        // 화면 전체를 덮어 뒤의 초원이 눌리지 않게 해요
        private RectTransform Cover(string name, RectTransform canvas, out GameObject root)
        {
            RectTransform r = NewRect(name, canvas);
            Fill(r);
            r.gameObject.AddComponent<Image>().color = Color.clear;
            root = r.gameObject;
            RectTransform holder = NewRect("Safe", r);
            KeepSafe(holder);
            return holder;
        }

        protected override void Build(RectTransform canvas)
        {
            RectTransform s = Cover("Party", canvas, out table);
            RectTransform head = NewRect("Head", s);
            TopRow(head, 60f, 150f, 110f);
            SetSliced(head.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            headline = MakeText("Text", head, 44, TextAnchor.MiddleCenter);
            Fill(headline.rectTransform);
            headline.rectTransform.offsetMin = new Vector2(30f, 8f);
            FitText(headline, 26);
            string[] names = { "촛불 끄기", "사진 찍기", "차 마시기" };      // 첫 단추의 글은 Open에서 바꿔요. 비워 두면 글자 칸이 안 생겨요
            for (int i = 0; i < 3; i++)
            {
                Button b = MakeButton("Act_" + i, s, names[i], i == 0 ? buttonSprite : disabledSprite, null, new Vector2(316f, 128f));
                SetSliced(b.GetComponent<Image>(), i == 0 ? buttonSprite : disabledSprite, 1.7f);
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2((i - 1) * 332f, 84f));
                Text t = b.GetComponentInChildren<Text>();
                FontLook.Size(t, 40);
                FitText(t, 26);
                if (i == 0) { mainLabel = t; b.onClick.AddListener(Main); }
                else if (i == 1) b.onClick.AddListener(() => { party.Shoot(); });
                else b.onClick.AddListener(() => { party.Sip(); headline.text = "모두 함께 한 모금 마셨어요."; });
            }
            table.SetActive(false);
            TrackWindow(table, () => party.Leave());

            s = Cover("Candle", canvas, out candle);
            RectTransform hint = NewRect("Hint", s);
            hint.sizeDelta = new Vector2(700f, 112f);
            Anchor(hint, new Vector2(0.5f, 0f), new Vector2(0f, 242f));
            SetSliced(hint.gameObject.AddComponent<Image>(), disabledSprite, 2f);
            Text say = MakeText("Text", hint, 42, TextAnchor.MiddleCenter);
            say.text = "소원을 하나 떠올려 봐요";
            Fill(say.rectTransform);
            say.rectTransform.offsetMin = new Vector2(0f, 8f);
            Button blow = Big(s, "후 -", new Vector2(0f, 84f), buttonSprite);
            blow.onClick.AddListener(() =>
            {
                if (MeadowParty.Busy) return;
                candle.SetActive(false);
                party.Blow();
            });
            candle.SetActive(false);
            TrackWindow(candle, () => party.Leave());

            card = MakeWindow(canvas, "", 1380f, FoldCard);
            Row(card.panel, 220f, 1380f, 90f);
            card.panel.Find("Close").gameObject.SetActive(false);
            Image paper = card.panel.GetComponent<Image>();
            SetSliced(paper, cardSprite, 2f);
            paper.color = new Color(1f, 0.975f, 0.92f);
            ask = MakeWindow(canvas, "", 1000f, () => ask.root.SetActive(false));
            ask.panel.Find("Close").gameObject.SetActive(false);
            mine = MakeWindow(canvas, "내 생일", 800f, () => mine.root.SetActive(false));
            BuildShot(canvas);

            Button open = MakeButton("Near", Safe, "잔치 열기", buttonSprite, null, new Vector2(340f, 132f));
            Anchor(open.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 364f));
            open.onClick.AddListener(() => party.Begin());
            near = open.gameObject;
            nearText = open.GetComponentInChildren<Text>();
            FitText(nearText, 26);
            near.transform.SetAsFirstSibling();
            near.SetActive(false);
        }
    }
}
