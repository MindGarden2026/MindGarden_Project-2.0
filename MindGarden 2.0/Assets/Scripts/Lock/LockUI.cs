using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGarden
{
    // 잠금 화면: 숫자 네 자리, 지문이나 얼굴
    //  - [일기장만]이면 일기장과 백업 만들기 앞에서, [게임 전체]면 게임을 켤 때 물어봐요.
    //  - 한 번 열면 게임을 끄거나 1분 넘게 나가 있을 때까지 다시 묻지 않아요.
    //  - 일기장을 펴 둔 채로 나갔다 오면, 내용이 보이지 않게 덮고 물어봐요.
    //  - 비밀번호를 잊으면 휴대폰 화면 잠금으로 확인하고 새로 정해요. 그것도 안 되면 마음 기록을 지워야 풀려요.
    public class LockUI : GardenUIBase
    {
        private enum Step { Enter, New, Again, Forgot }

        [SerializeField] private JournalUI journal;
        [SerializeField] private MemoryTreeUI memory;
        [SerializeField] private LetterUI letters;

        private const float Height = 1500f, AwaySeconds = 60f;
        private const string Self = "LockUI";

        private Window window;
        private GameObject cover, closeButton, pad, lost, forgotButton, bioButton;
        private Text note, hint, lostText, lostAct;
        private readonly Image[] dots = new Image[AppLock.Length];
        private readonly Button[] keys = new Button[10];
        private Sprite dotSprite;

        private Step step;
        private string typed = "", first = "", askTitle = "";
        private Action passed, gone;
        private bool forced;            // 열기 전에는 닫을 수 없어요 (게임 전체 잠금)
        private bool bioSoon, eraseSure, resting;
        private DateTime left = DateTime.MinValue;

        protected override int SortingOrder { get { return 59; } }
        protected override bool AlwaysShown { get { return true; } }

        private static readonly Color DotOff = new Color(0.95f, 0.89f, 0.78f), DotOn = new Color(0.52f, 0.72f, 0.30f);

        // ---------- 다른 화면이 불러요 ----------

        /// <summary>잠겨 있으면 물어보고, 열려 있으면 바로 해요</summary>
        public void Guard(string title, Action then)
        {
            if (!AppLock.On || AppLock.Unlocked) then();
            else Ask(title, then, null, false, false);
        }

        /// <summary>비밀번호를 정하고 잠금을 켜요</summary>
        public void Create()
        {
            passed = gone = null;
            Open(false, false);
            Go(Step.New);
        }

        /// <summary>지금 비밀번호를 확인한 다음 새로 정해요</summary>
        public void Change() { Ask("비밀번호 바꾸기", Create, null, false, false); }

        /// <summary>지금 비밀번호를 확인한 다음 잠금을 꺼요</summary>
        public void TurnOff() { Ask("잠금을 끌까요?", AppLock.Off, null, false, false); }

        // ---------- 잠그기 ----------

        private void OnEnable() { AppLock.Changed += OnSettings; }
        private void OnDisable() { AppLock.Changed -= OnSettings; }
        private void OnSettings() { PhoneLock.HideRecents(AppLock.On); }

        private void Start()
        {
            if (!AppLock.On) return;
            PhoneLock.HideRecents(true);
            if (AppLock.WholeGame) AskGame();
        }

        private void AskGame() { Ask("몽이네 정원", null, null, true, true); }

        private void OnApplicationPause(bool paused)
        {
            if (paused) { left = DateTime.UtcNow; return; }
            if (!AppLock.On || left == DateTime.MinValue) return;
            double away = (DateTime.UtcNow - left).TotalSeconds;
            if (away >= 0 && away < AwaySeconds) return;        // 사진 보내기나 허용 창처럼 잠깐 나갔다 온 것은 넘겨요
            AppLock.Unlocked = false;
            if (AppLock.WholeGame) AskGame();
            else if (journal.IsOpen) Ask("일기장을 이어서 볼까요?", null, () => journal.CloseAll(), true, false);
            else if (letters != null && letters.IsOpen) Ask("편지를 이어서 볼까요?", null, () => letters.Shut(), true, false);
            else if (memory != null && memory.IsOpen) Ask("추억 나무를 이어서 볼까요?", null, () => { journal.CloseAll(); memory.Shut(); }, true, false);
        }

        // ---------- 물어보기 ----------

        private void Ask(string title, Action then, Action cancelled, bool hide, bool must)
        {
            askTitle = title;
            passed = then;
            gone = cancelled;
            Open(hide, must);
            Go(Step.Enter);
            bioSoon = CanBio;
        }

        private static bool CanBio { get { return AppLock.Bio && PhoneLock.HasBio; } }

        private void Open(bool hide, bool must)
        {
            forced = must;
            bioSoon = false;
            cover.SetActive(hide);
            ShowWindow(window);
        }

        private void Go(Step to)
        {
            step = to;
            typed = "";
            if (to == Step.New) first = "";
            eraseSure = false;
            bool enter = to == Step.Enter;
            pad.SetActive(to != Step.Forgot);
            lost.SetActive(to == Step.Forgot);
            forgotButton.SetActive(enter);
            bioButton.SetActive(enter && CanBio);
            closeButton.SetActive(!forced || !enter);
            window.title.text = enter ? askTitle : to == Step.Forgot ? "비밀번호를 잊었어요" : "새 비밀번호";
            note.text = to == Step.Again ? "한 번 더 똑같이 눌러 주세요." : to == Step.New ? "기억하기 쉬운 숫자 네 자리를 눌러 주세요." : enter ? "비밀번호 네 자리를 눌러 주세요." : "";
            hint.text = enter && !AppLock.WholeGame ? "열지 않아도 정원은 그대로 볼 수 있어요." : "";
            if (to == Step.Forgot) ShowLost();
            Paint();
        }

        private void ShowLost()
        {
            if (PhoneLock.HasKey)
            {
                lostText.text = "괜찮아요. 이 휴대폰의 화면 잠금을 풀면\n새 비밀번호를 정할 수 있어요.\n\n마음 기록과 정원은 그대로예요.";
                lostAct.text = "휴대폰 잠금으로 확인";
            }
            else
            {
                lostText.text = eraseSure ? "정말 모두 지울까요?\n지우면 되돌릴 수 없어요."
                    : "이 휴대폰에서는 화면 잠금으로 확인할 수 없어요.\n마음 기록과 일기, 사진을 모두 지워야 잠금을 풀 수 있어요.\n\n정원과 햇살은 그대로예요.\n비밀번호가 떠오르면 언제든 다시 열 수 있어요.";
                lostAct.text = eraseSure ? "모두 지우고 풀기" : "마음 기록 지우기";
            }
        }

        private void OnLostAct()
        {
            if (step != Step.Forgot) return;
            if (PhoneLock.HasKey) { PhoneLock.Ask(true, "휴대폰 잠금 확인", "새 비밀번호를 정하려고 확인해요.", Self, "OnPhoneLock"); return; }
            if (!eraseSure) { eraseSure = true; ShowLost(); return; }
            EmotionRecords.Clear();
            AppLock.Off();
            if (passed == (Action)Create) passed = null;
            Pass();
        }

        private void AskBio() { PhoneLock.Ask(false, askTitle, "지문이나 얼굴로 열어요.", Self, "OnPhoneLock"); }

        // MgLock.java가 불러요
        private void OnPhoneLock(string answer)
        {
            if (!window.root.activeSelf) return;
            if (answer == "bio:ok" && step == Step.Enter) Pass();
            else if (answer == "key:ok" && step == Step.Forgot) Go(Step.New);
        }

        // ---------- 누르기 ----------

        private void Press(int digit)
        {
            if (step == Step.Forgot || resting || typed.Length >= AppLock.Length) return;
            typed += digit;
            Paint();
            if (typed.Length == AppLock.Length) Invoke("Judge", 0.12f);     // 네 번째 점이 보인 다음에 확인해요
        }

        private void Erase()
        {
            if (typed.Length == 0 || typed.Length >= AppLock.Length) return;
            typed = typed.Substring(0, typed.Length - 1);
            Paint();
        }

        private void Judge()
        {
            if (typed.Length != AppLock.Length || !window.root.activeSelf) return;
            string pin = typed;
            typed = "";
            if (step == Step.New)
            {
                first = pin;
                Go(Step.Again);
            }
            else if (step == Step.Again)
            {
                if (pin == first)
                {
                    AppLock.SetPin(pin);
                    AudioManager.Play(SfxId.Success);
                    if (passed == (Action)Create) passed = null;       // 바꾸려다 잊어서 이미 새로 정했어요
                    Pass();
                    return;
                }
                Go(Step.New);
                note.text = "두 번이 서로 달라요. 처음부터 다시 정해 주세요.";
            }
            else if (step == Step.Enter)
            {
                if (AppLock.Check(pin)) { Pass(); return; }
                note.text = "비밀번호가 달라요. 천천히 다시 눌러 주세요.";
            }
            Paint();
        }

        private void Pass()
        {
            Action act = passed;
            passed = gone = null;
            typed = first = "";
            forced = false;
            AppLock.Unlocked = true;
            window.root.SetActive(false);
            if (act != null) act();
        }

        // 닫기, 바깥 누르기, 휴대폰의 뒤로 가기
        private void Cancel()
        {
            if (step == Step.Forgot || (step != Step.Enter && forced)) { Go(Step.Enter); return; }
            if (forced) { BackKey.Leave(); return; }        // 게임이 잠겨 있을 때의 뒤로 가기: 홈 화면으로
            Action act = gone;
            passed = gone = null;
            typed = first = "";
            window.root.SetActive(false);
            if (act != null) act();
        }

        protected override void Update()
        {
            base.Update();
            if (!window.root.activeSelf) return;
            if (bioSoon && !LoadingScreen.Covering && Application.isFocused)
            {
                bioSoon = false;
                AskBio();
            }

            int wait = step == Step.Enter ? AppLock.Wait : 0;
            if (wait > 0) note.text = wait + "초 쉬었다가 다시 할 수 있어요. 기록은 그대로 있어요.";
            else if (resting && step == Step.Enter) note.text = "이제 다시 눌러 주세요.";
            if (resting != wait > 0)
            {
                resting = wait > 0;
                foreach (Button b in keys) b.interactable = !resting;
            }

            Keyboard k = Keyboard.current;      // 컴퓨터에서는 숫자 자판으로도 눌러요
            if (k == null) return;
            for (int i = 0; i < 10; i++)
            {
                Key top = i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1), side = Key.Numpad0 + i;
                if (k[top].wasPressedThisFrame || k[side].wasPressedThisFrame) Press(i);
            }
            if (k.backspaceKey.wasPressedThisFrame) Erase();
        }

        private void Paint()
        {
            for (int i = 0; i < dots.Length; i++) dots[i].color = i < typed.Length ? DotOn : DotOff;
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            dotSprite = Round();
            window = MakeWindow(canvas, " ", Height, Cancel);
            closeButton = window.panel.Find("Close").gameObject;

            // 정원이나 일기가 비치지 않게 덮는 종이. 바깥을 눌러도 닫히지 않아요
            RectTransform c = NewRect("Cover", window.root.transform);
            Fill(c);
            c.SetSiblingIndex(1);
            c.gameObject.AddComponent<Image>().color = new Color(0.86f, 0.91f, 0.76f);
            cover = c.gameObject;

            note = MakeText("Note", window.panel, 35, TextAnchor.MiddleCenter);
            note.color = TextSoft;
            TopRow(note.rectTransform, 184f, 56f, 80f);
            FitText(note, 24);

            RectTransform p = NewRect("Pad", window.panel);
            Fill(p);
            pad = p.gameObject;
            for (int i = 0; i < dots.Length; i++)
            {
                Image ring = Dot(p, 56f, new Color(0.59f, 0.41f, 0.24f), (i - 1.5f) * 92f);
                dots[i] = Dot(ring.rectTransform, 46f, DotOff, 0f);
                dots[i].rectTransform.anchorMin = dots[i].rectTransform.anchorMax = dots[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
                dots[i].rectTransform.anchoredPosition = Vector2.zero;
            }
            for (int i = 0; i < 12; i++)
            {
                int digit = i < 9 ? i + 1 : 0;
                bool number = i < 9 || i == 10;
                Button b = MakeButton(number ? "Key_" + digit : i == 9 ? "Bio" : "Erase", p, number ? digit.ToString() : i == 9 ? "지문·얼굴" : "지우기", number ? disabledSprite : pillSprite, null, new Vector2(264f, 160f));
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i % 3 - 1) * 290f, -384f - i / 3 * 182f));
                Text t = b.GetComponentInChildren<Text>();
                FontLook.Size(t, number ? 60 : 36);
                t.rectTransform.offsetMin = new Vector2(12f, 8f);
                t.rectTransform.offsetMax = new Vector2(-12f, 0f);
                if (number) { b.onClick.AddListener(() => Press(digit)); keys[digit] = b; }
                else if (i == 9) { b.onClick.AddListener(AskBio); bioButton = b.gameObject; }
                else b.onClick.AddListener(Erase);
            }

            Button forgot = MakeButton("Forgot", p, "비밀번호를 잊었어요", disabledSprite, null, new Vector2(500f, 96f));
            SetSliced(forgot.GetComponent<Image>(), disabledSprite, 2.2f);
            FontLook.Size(forgot.GetComponentInChildren<Text>(), 34);
            Anchor(forgot.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -1160f));
            forgot.onClick.AddListener(() => Go(Step.Forgot));
            forgotButton = forgot.gameObject;
            hint = MakeText("Hint", p, 31, TextAnchor.MiddleCenter);
            hint.color = TextSoft;
            TopRow(hint.rectTransform, 1290f, 52f, 80f);
            FitText(hint, 22);

            RectTransform l = NewRect("Lost", window.panel);
            Fill(l);
            lost = l.gameObject;
            lostText = MakeText("Text", l, 38, TextAnchor.MiddleCenter);
            FontLook.Lines(lostText, 1.2f);
            TopRow(lostText.rectTransform, 320f, 520f, 90f);
            FitText(lostText, 26);
            Button act = MakeButton("Act", l, " ", buttonSprite, null, new Vector2(620f, 140f));
            Anchor(act.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -900f));
            act.onClick.AddListener(OnLostAct);
            lostAct = act.GetComponentInChildren<Text>();
            Button back = MakeButton("Back", l, "다시 눌러 볼게요", disabledSprite, null, new Vector2(620f, 124f));
            Anchor(back.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -1064f));
            FontLook.Size(back.GetComponentInChildren<Text>(), 38);
            back.onClick.AddListener(() => Go(Step.Enter));
            closeButton.transform.SetAsLastSibling();
        }

        private Image Dot(RectTransform parent, float size, Color color, float x)
        {
            Image img = NewRect("Dot", parent).gameObject.AddComponent<Image>();
            img.sprite = dotSprite;
            img.color = color;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            Anchor(img.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -276f));
            return img;
        }

        // 동그란 점 그림
        private static Sprite Round()
        {
            const int n = 64;
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float d = new Vector2(i % n - n / 2f + 0.5f, i / n - n / 2f + 0.5f).magnitude;
                px[i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(n / 2f - d) * 255f));
            }
            t.SetPixels32(px);
            t.Apply();
            return Sprite.Create(t, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f));
        }

        private void OnDestroy()
        {
            if (dotSprite == null) return;
            Destroy(dotSprite.texture);
            Destroy(dotSprite);
        }
    }
}
