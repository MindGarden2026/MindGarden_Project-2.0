using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGarden
{
    // 나중의 나에게 쓰는 편지: 쓰기, 받을 때 고르기, 읽기, 맡긴 편지 돌려받기
    //  - 의자에 앉아 화면을 누르면 나오는 [편지 쓰기]로 열어요 (WalkUI). 도착한 편지는 우편함에서 열어요 (GuestbookUI).
    //  - 쓰던 편지는 저절로 남아요. 이 휴대폰에만 잠가서 저장해요 (Letters).
    //  - 일기장을 잠갔으면 편지도 비밀번호를 물어봐요.
    public class LetterUI : GardenUIBase
    {
        [Tooltip("꽃, 하늘, 밤, 숲 편지지의 그림")]
        [SerializeField] private Sprite[] stickers = new Sprite[0];
        [Tooltip("꽃, 하늘, 밤, 숲 봉투")]
        [SerializeField] private Sprite[] envelopes = new Sprite[0];
        [Tooltip("받을 때의 그림: 일주일, 한 달, 봄, 여름, 가을, 겨울, 생일, 일 년, 아무 날")]
        [SerializeField] private Sprite[] whenIcons = new Sprite[0];
        [SerializeField] private Sprite cardSprite, mongiSprite;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private HelpUI help;
        [SerializeField] private LockUI locker;
        [SerializeField] private DiaryWriteUI diary;

        private const float SaveEvery = 8f, BelowHeight = 372f;
        private static readonly Color[] PaperColors = { new Color(1f, 0.976f, 0.91f), new Color(0.914f, 0.957f, 0.965f), new Color(0.925f, 0.91f, 0.965f), new Color(0.933f, 0.961f, 0.886f) };
        private static readonly Color[] LineColors = { new Color(0.91f, 0.81f, 0.63f), new Color(0.66f, 0.80f, 0.84f), new Color(0.75f, 0.71f, 0.87f), new Color(0.70f, 0.80f, 0.59f) };
        private static readonly Color Shade = new Color(0.10f, 0.18f, 0.10f, 0.50f), Cream = new Color(1f, 0.98f, 0.92f);

        // 편지지 한 장
        private class Sheet
        {
            public RectTransform rect, page;
            public Image back, top, low;
            public RuledLines lines;
        }

        private GameObject writeRoot, readRoot;
        private RectTransform writeRect, writeSafe, readSafe, below, readPage;
        private Sheet writing, reading;
        private InputField input;
        private Text counter, readTitle, readText, readFoot;
        private ScrollRect readScroll;
        private readonly Image[] papers = new Image[Letters.Papers];
        private Window pick, held, given;
        private readonly Button[] cells = new Button[6];
        private RectTransform heldPage;
        private ScrollRect heldScroll;
        private Image givenEnvelope;

        private int paper;
        private LetterWhen when = LetterWhen.Month;
        private LetterSave letter;                  // 읽는 중인 편지
        private string saved = "";
        private float saveIn, lift, liftHold;
        private Vector3 laid;
        private bool fitRead;

        protected override int SortingOrder { get { return 16; } }

        /// <summary>편지를 쓰거나 읽는 중인지 (잠금)</summary>
        public bool IsOpen { get { return writeRoot != null && (writeRoot.activeSelf || readRoot.activeSelf || held.root.activeSelf); } }

        // ---------- 열기 ----------

        /// <summary>앉은 자리에서 오늘의 일기를 써요</summary>
        public void OpenDiary() { locker.Guard("일기장을 열까요?", () => diary.Write(DateTime.Now.Date)); }

        public void OpenWrite() { locker.Guard("편지를 쓸까요?", WriteNow); }

        private bool Ready()
        {
            if (DiaryStore.Ready) return true;
            messages.Toast("지금은 편지를 열 수 없어요.\n휴대폰을 다시 켠 뒤에 들러 주세요.");
            return false;
        }

        private void WriteNow()
        {
            if (!Ready()) return;
            LetterDraft d = Letters.Draft;
            paper = d.paper;
            saved = d.text;
            saveIn = SaveEvery;
            writeRoot.SetActive(true);
            input.text = d.text;
            laid = Vector3.zero;
            lift = liftHold = 0f;
            Paint();
            Lay();
            AudioManager.Play(SfxId.PageTurn);
        }

        // ---------- 쓰기 ----------

        private void Paint()
        {
            Dress(writing, paper);
            for (int i = 0; i < papers.Length; i++) papers[i].color = i == paper ? new Color(0.45f, 0.66f, 0.27f) : new Color(1f, 1f, 1f, 0.9f);
            Count(input.text);
        }

        private void Count(string text) { counter.text = text.Length + " / " + Letters.MaxLength; }

        private void KeepDraft()
        {
            saved = input.text;
            Letters.KeepDraft(input.text, paper);
        }

        private void Leave()
        {
            KeepDraft();
            bool kept = input.text.Trim().Length > 0;
            writeRoot.SetActive(false);
            if (kept) messages.Toast("쓰던 편지를 남겨 두었어요.\n다음에 이어서 쓸 수 있어요.");
        }

        /// <summary>쓰던 것을 남기고 모두 닫아요 (잠금)</summary>
        public void Shut()
        {
            if (writeRoot.activeSelf) KeepDraft();
            pick.root.SetActive(false);
            held.root.SetActive(false);
            given.root.SetActive(false);
            writeRoot.SetActive(false);
            CloseRead();
        }

        private void OnApplicationPause(bool paused) { if (paused && writeRoot != null && writeRoot.activeSelf) KeepDraft(); }

        // ---------- 받을 때 ----------

        private void AskWhen()
        {
            if (input.text.Trim().Length == 0) { messages.Toast("아직 적은 글이 없어요."); return; }
            KeepDraft();
            if (when == LetterWhen.Birthday && !Birthday.Has) when = LetterWhen.Month;
            int at = 0;
            for (int i = 0; i < cells.Length; i++)
            {
                LetterWhen w = (LetterWhen)i;
                bool show = w != LetterWhen.Birthday || Birthday.Has;       // 생일을 적어 둔 사람에게만 보여요
                cells[i].gameObject.SetActive(show);
                if (!show) continue;
                Anchor(cells[i].GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((at % 2 - 0.5f) * 456f, -216f - at / 2 * 286f));
                at++;
                Text[] words = cells[i].GetComponentsInChildren<Text>();
                words[0].text = Letters.NameOf(w);
                words[1].text = Letters.NoteOf(w);
                cells[i].transform.Find("Icon").GetComponent<Image>().sprite = WhenIcon(w);
            }
            MarkWhen();
            ShowWindow(pick);
        }

        private Sprite WhenIcon(LetterWhen w)
        {
            int i = w == LetterWhen.Week ? 0 : w == LetterWhen.Month ? 1 : w == LetterWhen.Birthday ? 6 : w == LetterWhen.Year ? 7 : w == LetterWhen.Any ? 8
                : 2 + (Letters.NextSeason(DateTime.Now.Date).Month / 3 - 1);
            return i < whenIcons.Length ? whenIcons[i] : null;
        }

        private void MarkWhen()
        {
            for (int i = 0; i < cells.Length; i++) SetSliced(cells[i].GetComponent<Image>(), i == (int)when ? buttonSprite : disabledSprite, 1.9f);
        }

        private void Give()
        {
            string text = input.text.Trim();
            LetterSave l = Letters.Add(text, paper, when, Letters.PlaceNow());
            if (l == null) { messages.Toast("저장하지 못했어요.\n휴대폰의 남은 공간을 확인해 주세요."); return; }
            pick.root.SetActive(false);
            writeRoot.SetActive(false);
            input.text = saved = "";
            AudioManager.Play(SfxId.Send);
            if (help.AskAfter(text)) return;        // 많이 힘든 글이면 도움받을 곳을 먼저 물어봐요
            if (l.paper < envelopes.Length) givenEnvelope.sprite = envelopes[l.paper];
            ShowWindow(given);
        }

        // ---------- 읽기 ----------

        private void OpenRead(LetterSave l) { locker.Guard("편지를 열까요?", () => ReadNow(l)); }

        private void ReadNow(LetterSave l)
        {
            if (!Ready()) return;
            letter = l;
            readTitle.text = Letters.FromName(l);
            readText.text = l.text;
            DateTime day = Letters.DayOf(l.wrote);
            readFoot.text = day.Year + "년 " + day.Month + "월 " + day.Day + "일, " + l.place;
            Dress(reading, l.paper);
            readRoot.SetActive(true);
            fitRead = true;
            AudioManager.Play(SfxId.PageTurn);
            Letters.MarkRead(l);
        }

        // 글 길이에 맞춰 넘길 자리를 정해요
        private void FitRead()
        {
            float room = readScroll.viewport.rect.height;
            if (room < 1f) return;
            fitRead = false;
            readPage.sizeDelta = new Vector2(0f, Mathf.Max(room, readText.preferredHeight + 60f));
            readPage.anchoredPosition = Vector2.zero;
            Rule(readText, reading.lines);
        }

        private void CloseRead()
        {
            readRoot.SetActive(false);
            letter = null;
            readText.text = "";
        }

        private void Reply()
        {
            CloseRead();
            WriteNow();
        }

        private void AskRemove()
        {
            LetterSave l = letter;
            if (l == null) return;
            confirm.Open("이 편지를 지울까요?", "지우면 되돌릴 수 없어요.", "지우기", "그대로 두기", () => { CloseRead(); Letters.Remove(l); });
        }

        // ---------- 우편함의 [내 편지] ----------

        /// <summary>도착한 편지와 읽은 편지를 to에 그리고, 끝난 자리를 돌려줘요</summary>
        public float Draw(RectTransform to)
        {
            float y = 0f;
            foreach (LetterSave one in Letters.Arrived())
            {
                LetterSave l = one;
                Button card = MakeButton("Letter", to, null, disabledSprite, null, new Vector2(100f, 470f));
                SetSliced(card.GetComponent<Image>(), disabledSprite, 1.8f);
                TopRow(card.GetComponent<RectTransform>(), y, 470f, 0f);
                card.onClick.AddListener(() => OpenRead(l));
                Picture(card.transform, EnvelopeOf(l), new Vector2(430f, 300f), new Vector2(0.5f, 1f), new Vector2(0f, -28f));
                Line(card.transform, Letters.FromName(l) + "가 왔어요", 42, 330f, 60f, 30f, TextAnchor.MiddleCenter, TextDark);
                Line(card.transform, "읽고 싶을 때 열어 보세요.", 32, 392f, 48f, 30f, TextAnchor.MiddleCenter, TextSoft);
                y += 484f;
            }
            List<LetterSave> old = Letters.Opened();
            if (old.Count == 0) return y;
            if (y > 0f) y += 10f;
            Line(to, "읽은 편지", 38, y, 56f, 18f, TextAnchor.MiddleLeft, TextDark);
            y += 68f;
            foreach (LetterSave one in old)
            {
                LetterSave l = one;
                RectTransform card = Row(to, l, Letters.FromName(l), Letters.DayText(Letters.DayOf(l.wrote)) + "에 쓰고 " + Letters.DayText(Letters.DayOf(l.read)) + "에 읽었어요", y, 40f);
                Button b = card.gameObject.AddComponent<Button>();
                b.targetGraphic = card.GetComponent<Image>();
                b.onClick.AddListener(AudioManager.Tap);
                b.onClick.AddListener(() => OpenRead(l));
                y += 188f;
            }
            return y;
        }

        private Sprite EnvelopeOf(LetterSave l) { return l.paper < envelopes.Length ? envelopes[l.paper] : null; }

        private RectTransform Row(RectTransform to, LetterSave l, string name, string about, float y, float right)
        {
            RectTransform card = NewRect("Row", to);
            TopRow(card, y, 174f, 0f);
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            Picture(card, EnvelopeOf(l), new Vector2(190f, 134f), new Vector2(0f, 0.5f), new Vector2(26f, 3f));
            Side(Line(card, name, 37, 32f, 56f, 0f, TextAnchor.MiddleLeft, TextDark), 236f, right);
            Side(Line(card, about, 30, 90f, 48f, 0f, TextAnchor.MiddleLeft, TextSoft), 236f, right);
            return card;
        }

        // ---------- 맡긴 편지 ----------

        public void OpenHeld()
        {
            DrawHeld();
            ShowWindow(held);
        }

        private void DrawHeld()
        {
            if (heldPage != null)
            {
                heldPage.gameObject.SetActive(false);
                Destroy(heldPage.gameObject);
            }
            heldPage = Content(heldScroll);
            float y = 0f;
            foreach (LetterSave one in Letters.Held())
            {
                LetterSave l = one;
                RectTransform card = Row(heldPage, l, Letters.HeldName(l), Letters.DayText(Letters.DayOf(l.wrote)) + "에 썼어요", y, 260f);
                Button back = MakeButton("Back", card, "돌려받기", pillSprite, null, new Vector2(216f, 96f));
                SetSliced(back.GetComponent<Image>(), pillSprite, 2.2f);
                FontLook.Size(back.GetComponentInChildren<Text>(), 34);
                Anchor(back.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-24f, 3f));
                back.onClick.AddListener(() => locker.Guard("편지를 열까요?", () => AskBack(l)));
                y += 188f;
            }
            heldPage.sizeDelta = new Vector2(0f, y);
        }

        private void AskBack(LetterSave l)
        {
            if (Letters.Draft.text.Trim().Length == 0) { TakeBack(l); return; }
            confirm.Open("쓰던 편지가 있어요", "이 편지를 돌려받으면\n쓰던 편지는 사라져요.", "돌려받기", "그대로 두기", () => TakeBack(l));
        }

        private void TakeBack(LetterSave l)
        {
            if (!Letters.TakeBack(l)) { messages.Toast("지금은 돌려받을 수 없어요.\n잠시 뒤에 다시 해 주세요."); return; }
            held.root.SetActive(false);
            WriteNow();
        }

        // ---------- 자리 맞추기 ----------

        protected override void Update()
        {
            base.Update();
            if (readRoot.activeSelf && fitRead) FitRead();
            if (given.root.activeSelf)
            {
                float t = Accessibility.ReduceMotion ? 0f : Mathf.Sin(Time.unscaledTime * 1.8f);
                givenEnvelope.rectTransform.anchoredPosition = new Vector2(0f, 760f + t * 12f);
            }
            if (!writeRoot.activeSelf) return;
            Lay();
            if ((saveIn -= Time.unscaledDeltaTime) > 0f) return;
            saveIn = SaveEvery;
            if (input.text != saved) KeepDraft();
        }

        // 자판이 올라오면 편지지가 자판 위까지로 줄어요
        private void Lay()
        {
            float want = Mathf.Max(0f, (KeyboardArea.Share - Safe.anchorMin.y) * writeRect.rect.height);
            if (want < lift)
            {
                // 단추를 누르는 동안 자리가 움직이면 빗나가서, 손을 뗀 뒤에 내려요
                if (Pointer.current != null && Pointer.current.press.isPressed) liftHold = 0.15f;
                liftHold -= Time.unscaledDeltaTime;
                if (liftHold <= 0f) lift = want;
            }
            else { lift = want; liftHold = 0.15f; }
            Vector3 now = new Vector3(writeSafe.rect.width, writeSafe.rect.height, lift);
            if (now.y < 1f || (laid - now).sqrMagnitude < 0.5f) return;
            laid = now;
            bool typing = lift > 1f;
            below.gameObject.SetActive(!typing);
            writing.rect.offsetMin = new Vector2(44f, typing ? lift + 12f : BelowHeight);
            Rule(input.textComponent, writing.lines);
        }

        private static void Rule(Text t, RuledLines lines)
        {
            float between, center;
            if (TextRuler.Measure(t, out between, out center)) lines.Set(center + between * 0.5f, between);
        }

        private void Dress(Sheet s, int kind)
        {
            s.back.color = PaperColors[kind];
            s.lines.color = LineColors[kind];
            s.top.sprite = s.low.sprite = kind < stickers.Length ? stickers[kind] : null;
        }

        // ---------- 화면 만들기 ----------

        private static RectTransform Content(ScrollRect scroll)
        {
            RectTransform r = NewRect("Content", scroll.viewport);
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = Vector2.zero;
            scroll.content = r;
            return r;
        }

        private static Image Picture(Transform parent, Sprite sprite, Vector2 size, Vector2 corner, Vector2 at)
        {
            Image img = NewRect("Picture", parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            Anchor(img.rectTransform, corner, at);
            return img;
        }

        private Text Line(Transform parent, string words, int size, float top, float height, float side, TextAnchor at, Color color)
        {
            Text t = MakeText("Line", parent, size, at);
            t.text = words;
            t.color = color;
            TopRow(t.rectTransform, top, height, side);
            FitText(t, 22);
            return t;
        }

        private static void Side(Text t, float left, float right)
        {
            t.rectTransform.offsetMin = new Vector2(left, t.rectTransform.offsetMin.y);
            t.rectTransform.offsetMax = new Vector2(-right, t.rectTransform.offsetMax.y);
        }

        private Sheet MakeSheet(RectTransform parent, float bottom, float pageBottom)
        {
            Sheet s = new Sheet { rect = NewRect("Paper", parent) };
            Fill(s.rect);
            s.rect.offsetMin = new Vector2(44f, bottom);
            s.rect.offsetMax = new Vector2(-44f, -196f);
            s.back = s.rect.gameObject.AddComponent<Image>();
            SetSliced(s.back, cardSprite, 2f);
            s.top = Picture(s.rect, null, new Vector2(116f, 116f), new Vector2(1f, 1f), new Vector2(-44f, -36f));
            s.low = Picture(s.rect, null, new Vector2(74f, 74f), Vector2.zero, new Vector2(50f, 32f));
            s.page = NewRect("Page", s.rect);
            Fill(s.page);
            s.page.offsetMin = new Vector2(70f, pageBottom);
            s.page.offsetMax = new Vector2(-70f, -160f);
            return s;
        }

        private RuledLines MakeLines(RectTransform to)
        {
            RuledLines l = NewRect("Lines", to).gameObject.AddComponent<RuledLines>();
            Fill(l.rectTransform);
            l.raycastTarget = false;
            return l;
        }

        private Text MakeBody(RectTransform to, string name)
        {
            Text t = MakeText(name, to, 40, TextAnchor.UpperLeft);
            t.supportRichText = false;
            Fill(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(8f, 0f);
            t.rectTransform.offsetMax = new Vector2(-8f, 0f);
            FontLook.Lines(t, 1.25f);
            return t;
        }

        // 화면 전체를 어둡게 덮고, 위에 제목을 놓아요
        private RectTransform Cover(string name, RectTransform canvas, string words, UnityEngine.Events.UnityAction close, out GameObject root, out RectTransform whole, out Text title)
        {
            whole = NewRect(name, canvas);
            Fill(whole);
            root = whole.gameObject;
            whole.gameObject.AddComponent<Image>().color = Shade;
            RectTransform safe = NewRect("Safe", whole);
            KeepSafe(safe);
            RectTransform head = NewRect("Head", safe);
            TopRow(head, 52f, 112f, 196f);
            SetSliced(head.gameObject.AddComponent<Image>(), disabledSprite, 2f);
            title = MakeText("Title", head, 44, TextAnchor.MiddleCenter);
            title.text = words;
            Fill(title.rectTransform);
            title.rectTransform.offsetMin = new Vector2(30f, 8f);
            title.rectTransform.offsetMax = new Vector2(-30f, 0f);
            FitText(title, 28);
            Button x = MakeButton("Close", safe, null, null, null, new Vector2(110f, 110f));
            x.GetComponent<Image>().sprite = closeSprite;
            Anchor(x.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(44f, -52f));
            x.onClick.AddListener(close);
            return safe;
        }

        private Button Big(Transform parent, string label, Sprite sprite, Vector2 size, Vector2 at)
        {
            Button b = MakeButton("Go", parent, label, sprite, null, size);
            SetSliced(b.GetComponent<Image>(), sprite, 1.7f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 42);
            FitText(b.GetComponentInChildren<Text>(), 26);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), at);
            return b;
        }

        protected override void Build(RectTransform canvas)
        {
            BuildWrite(canvas);
            BuildRead(canvas);
            BuildPick(canvas);
            BuildHeld(canvas);
            BuildGiven(canvas);
        }

        private void BuildWrite(RectTransform canvas)
        {
            Text title;
            writeSafe = Cover("Write", canvas, "나중의 나에게", Leave, out writeRoot, out writeRect, out title);
            writing = MakeSheet(writeSafe, BelowHeight, 110f);
            writing.lines = MakeLines(writing.page);
            Image back = writing.page.gameObject.AddComponent<Image>();
            back.color = Color.clear;
            Text hint = MakeBody(writing.page, "Placeholder"), text = MakeBody(writing.page, "Text");
            hint.text = "안녕, 나중의 나.";
            hint.color = new Color(TextDark.r, TextDark.g, TextDark.b, 0.45f);
            input = writing.page.gameObject.AddComponent<InputField>();
            input.targetGraphic = back;
            input.transition = Selectable.Transition.None;
            input.textComponent = text;
            input.placeholder = hint;
            input.lineType = InputField.LineType.MultiLineNewline;
            input.characterLimit = Letters.MaxLength;
            input.customCaretColor = true;
            input.caretColor = new Color(0.37f, 0.55f, 0.24f);
            input.caretWidth = 4;
            input.onValueChanged.AddListener(Count);
            counter = MakeText("Counter", writing.rect, 29, TextAnchor.MiddleRight);
            counter.color = TextSoft;
            Row(counter.rectTransform, 40f, 46f, 76f);

            below = NewRect("Below", writeSafe);
            Row(below, 0f, BelowHeight, 0f);
            for (int i = 0; i < papers.Length; i++)
            {
                int index = i;
                // 바깥 칸이 고른 표시가 되고, 안쪽에 편지지 색이 보여요
                Button b = MakeButton("Paper_" + i, below, null, cardSprite, null, new Vector2(124f, 112f));
                SetSliced(b.GetComponent<Image>(), cardSprite, 3f);
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2((i - 1.5f) * 144f, 244f));
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { paper = index; Paint(); });
                papers[i] = b.GetComponent<Image>();
                Image inside = NewRect("Inside", b.transform).gameObject.AddComponent<Image>();
                Fill(inside.rectTransform);
                inside.rectTransform.offsetMin = Vector2.one * 8f;
                inside.rectTransform.offsetMax = Vector2.one * -8f;
                inside.color = PaperColors[i];
                inside.raycastTarget = false;
                Picture(b.transform, i < stickers.Length ? stickers[i] : null, new Vector2(66f, 66f), new Vector2(0.5f, 0.5f), Vector2.zero);
            }
            Big(below, "언제 받을까요?", buttonSprite, new Vector2(540f, 130f), new Vector2(0f, 92f)).onClick.AddListener(AskWhen);
            Text foot = MakeText("Foot", below, 30, TextAnchor.MiddleCenter);
            foot.text = "이 휴대폰에만 잠가서 저장해요. 쓰다 만 글도 남아 있어요.";
            foot.color = Cream;
            Row(foot.rectTransform, 26f, 52f, 40f);
            FitText(foot, 22);
            TrackWindow(writeRoot, Leave);
            writeRoot.SetActive(false);
        }

        private void BuildRead(RectTransform canvas)
        {
            RectTransform whole;
            readSafe = Cover("Read", canvas, "", CloseRead, out readRoot, out whole, out readTitle);
            reading = MakeSheet(readSafe, 236f, 128f);
            readScroll = MakeItemList(reading.page, 0f);
            Fill(readScroll.viewport);
            readScroll.horizontal = false;
            readScroll.vertical = true;
            readScroll.scrollSensitivity = 40f;
            readPage = Content(readScroll);
            reading.lines = MakeLines(readPage);
            readText = MakeBody(readPage, "Text");
            readText.verticalOverflow = VerticalWrapMode.Overflow;
            readFoot = MakeText("Foot", reading.rect, 31, TextAnchor.MiddleRight);
            readFoot.color = TextSoft;
            Row(readFoot.rectTransform, 46f, 52f, 76f);
            readFoot.rectTransform.offsetMin = new Vector2(140f, readFoot.rectTransform.offsetMin.y);
            FitText(readFoot, 22);
            Button no = MakeButton("Remove", readSafe, "지우기", disabledSprite, null, new Vector2(140f, 88f));
            SetSliced(no.GetComponent<Image>(), disabledSprite, 2.4f);
            FontLook.Size(no.GetComponentInChildren<Text>(), 31);
            Anchor(no.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-Edge, -64f));
            no.onClick.AddListener(AskRemove);
            Big(readSafe, "답장 쓰기", buttonSprite, new Vector2(420f, 128f), new Vector2(-226f, 70f)).onClick.AddListener(Reply);
            Big(readSafe, "잘 읽었어", disabledSprite, new Vector2(420f, 128f), new Vector2(226f, 70f)).onClick.AddListener(CloseRead);
            TrackWindow(readRoot, CloseRead);
            readRoot.SetActive(false);
        }

        private void BuildPick(RectTransform canvas)
        {
            pick = MakeWindow(canvas, "언제 받고 싶어요?", 1400f, () => pick.root.SetActive(false));
            for (int i = 0; i < cells.Length; i++)
            {
                LetterWhen w = (LetterWhen)i;
                Button b = MakeButton("When_" + i, pick.panel, null, disabledSprite, null, new Vector2(440f, 266f));
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { when = w; MarkWhen(); });
                Picture(b.transform, null, new Vector2(108f, 108f), new Vector2(0.5f, 1f), new Vector2(0f, -22f)).gameObject.name = "Icon";
                Line(b.transform, " ", 41, 138f, 56f, 20f, TextAnchor.MiddleCenter, TextDark);
                Line(b.transform, " ", 31, 194f, 46f, 20f, TextAnchor.MiddleCenter, TextSoft);
                cells[i] = b;
            }
            Text note = MakeText("Note", pick.panel, 33, TextAnchor.MiddleCenter);
            note.text = "그날 못 들어와도 편지는 우편함에서 기다려요.";
            note.color = TextSoft;
            Row(note.rectTransform, 234f, 54f, 60f);
            FitText(note, 24);
            Big(pick.panel, "몽이에게 맡기기", buttonSprite, new Vector2(540f, 130f), new Vector2(0f, 80f)).onClick.AddListener(Give);
        }

        private void BuildHeld(RectTransform canvas)
        {
            held = MakeWindow(canvas, "몽이에게 맡긴 편지", 1300f, () => held.root.SetActive(false));
            Picture(held.panel, mongiSprite, new Vector2(190f, 190f), new Vector2(0.5f, 1f), new Vector2(0f, -186f));
            Line(held.panel, "\"제가 잘 가지고 있어요.\n다시 가져가고 싶으면 말해 주세요.\"", 42, 386f, 128f, 70f, TextAnchor.MiddleCenter, TextDark);
            heldScroll = MakeItemList(held.panel, 148f, 600f);
            heldScroll.horizontal = false;
            heldScroll.vertical = true;
            heldScroll.scrollSensitivity = 40f;
            Text note = MakeText("Note", held.panel, 32, TextAnchor.MiddleCenter);
            note.text = "돌려받은 편지는 고쳐 쓰거나 지울 수 있어요.";
            note.color = TextSoft;
            Row(note.rectTransform, 72f, 54f, 60f);
            FitText(note, 24);
        }

        private void BuildGiven(RectTransform canvas)
        {
            given = MakeWindow(canvas, "", 620f, () => given.root.SetActive(false));
            given.panel.Find("Close").gameObject.SetActive(false);
            givenEnvelope = Picture(given.holder, null, new Vector2(470f, 330f), new Vector2(0.5f, 0f), new Vector2(0f, 760f));
            givenEnvelope.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);
            Line(given.panel, "\"잘 맡아 둘게요.\n잊어버려도 괜찮아요.\n제가 기억하고 있을게요.\"", 45, 130f, 220f, 70f, TextAnchor.MiddleCenter, TextDark);
            Big(given.panel, "고마워, 몽이야", buttonSprite, new Vector2(460f, 126f), new Vector2(0f, 76f)).onClick.AddListener(() => given.root.SetActive(false));
        }
    }
}
