using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGarden
{
    // 일기 쓰기: 화면 전체에 넓게 써요. 새로 쓰기와 고치기를 같이 해요.
    //  - 기분은 골라도 되고 비워 둬도 돼요. 지난 날의 일기도 쓸 수 있어요 (정원의 풍경은 오늘 기분만 따라가요).
    //  - 새로 쓰던 글은 저절로 남아요 (DiaryDraft). X를 눌러 나가도, 게임이 꺼져도 이어서 쓸 수 있어요.
    //  - 질문은 답하지 않아도 되고 뺄 수 있어요. 한 번 빼면 다음에도 질문 없이 열려요.
    public class DiaryWriteUI : GardenUIBase
    {
        [Tooltip("기분 그림 (EmotionType 순서)")]
        [SerializeField] private Sprite[] icons = new Sprite[0];
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private HelpUI help;
        [SerializeField] private DiaryEditUI edit;

        private const string AskKey = "diary_ask";
        private const int Moods = 8;                // [기타]와 [일기]는 여기서 고르지 않아요
        private const float SaveEvery = 8f, Side = 46f;

        private GameObject root;
        private RectTransform rootRect, safe, moodRow, panel, question, page, below;
        private readonly Image[] cells = new Image[Moods];
        private Text title, askText, counter, askButton, moodHead;
        private InputField input;
        private RuledLines lines;

        private DateTime day;
        private EmotionEntry entry;                 // 고치는 중인 일기 (새로 쓰면 null)
        private int mood = -1, step;
        private string ask = "", wasText = "", wasAsk = "", saved = "";
        private int wasMood;
        private float saveIn, lift, liftHold;
        private Vector3 laid;

        /// <summary>닫힐 때마다 (일기장이 다시 그리게)</summary>
        public event Action Closed;

        protected override int SortingOrder { get { return 16; } }
        public bool IsOpen { get { return root != null && root.activeSelf; } }

        // ---------- 열기 ----------

        /// <summary>그날의 일기를 새로 써요. 쓰다 만 글이 있으면 이어서 써요</summary>
        public void Write(DateTime date)
        {
            if (!Ready()) return;
            entry = null;
            day = date.Date;
            step = 0;
            DiaryDraft d = DiaryStore.DraftOf(day);
            Show(d != null ? d.text : "", d != null ? d.mood : -1, d != null ? d.ask : PlayerPrefs.GetInt(AskKey, 1) == 1 ? DiaryQuestions.For(day, 0) : "");
            wasText = "";
            wasMood = -1;
        }

        /// <summary>쓴 일기를 고쳐요. text: 다른 창에서 적던 글을 이어받을 때</summary>
        public void Fix(EmotionEntry e, string text = null)
        {
            if (!Ready()) return;
            entry = e;
            day = e.LocalTime.Date;
            step = 0;
            Show(text ?? e.memo ?? "", e.emotion, e.ask ?? "");
            wasText = e.memo ?? "";
            wasMood = e.emotion;
        }

        private bool Ready()
        {
            if (DiaryStore.Ready) return true;
            messages.Toast("지금은 일기를 쓸 수 없어요.\n휴대폰을 다시 켠 뒤에 들러 주세요.");
            return false;
        }

        private void Show(string text, int feel, string asked)
        {
            title.text = day.Month + "월 " + day.Day + "일 일기";
            moodHead.text = day == DateTime.Now.Date ? "기분 (안 골라도 괜찮아요)" : "그날의 기분 (안 골라도 괜찮아요)";
            mood = feel == (int)EmotionType.Note ? -1 : feel;
            ask = wasAsk = asked;
            saved = text;
            saveIn = SaveEvery;
            root.SetActive(true);
            input.text = text;
            laid = Vector3.zero;
            lift = liftHold = 0f;
            Mark();
            Lay();
            AudioManager.Play(SfxId.PageTurn);
        }

        private bool Changed { get { return input.text.Trim() != wasText || mood != (wasMood == (int)EmotionType.Note ? -1 : wasMood) || (entry != null && ask != wasAsk); } }
        private bool Empty { get { return input.text.Trim().Length == 0 && mood < 0; } }

        // ---------- 닫기 ----------

        private void Hide()
        {
            root.SetActive(false);
            if (Closed != null) Closed();
        }

        private void Leave()
        {
            if (entry != null)
            {
                if (!Changed) { Hide(); return; }
                confirm.Open("고친 것을 저장할까요?", "저장하지 않으면 고치기 전의 일기로 돌아가요.", "저장하기", "저장 안 하기", Done, Hide);
                return;
            }
            bool kept = KeepDraft();
            Hide();
            if (kept) messages.Toast("쓰던 글을 남겨 두었어요.\n[이어 쓰기]로 다시 열 수 있어요.");
        }

        /// <summary>쓰던 것을 남기고 닫아요 (잠금)</summary>
        public void Shut()
        {
            if (!IsOpen) return;
            if (entry == null) KeepDraft();
            else if (Changed && input.text.Trim().Length > 0) EmotionRecords.Rewrite(entry, Type, input.text, Ask);
            Hide();
        }

        // 쓰던 글을 남겨요. 남길 것이 없으면 false
        private bool KeepDraft()
        {
            bool any = !Empty;
            DiaryStore.SetDraft(day, any ? new DiaryDraft { mood = mood, ask = ask, text = input.text } : null);
            saved = input.text;
            return any;
        }

        private EmotionType Type { get { return mood < 0 ? EmotionType.Note : (EmotionType)mood; } }
        private string Ask { get { return input.text.Trim().Length > 0 ? ask : ""; } }

        private void Done()
        {
            if (Save()) Hide();
        }

        // 저장하지 못할 때(빈 글)는 false
        private bool Save()
        {
            string text = input.text.Trim();
            if (entry != null)
            {
                if (text.Length == 0 && mood < 0) { messages.Toast("글이 비어 있어요.\n지우려면 일기장에서 [지우기]를 눌러 주세요."); return false; }
                if (Changed) EmotionRecords.Rewrite(entry, Type, text, Ask);
            }
            else
            {
                if (Empty) { messages.Toast("아직 적은 글이 없어요."); return false; }
                EmotionRecords.Write(day, Type, text, Ask);
                DiaryStore.SetDraft(day, null);
            }
            if (text.Length > 0) AudioManager.Play(SfxId.Write);
            if (!help.AskAfter(text, wasText)) messages.Toast("일기장에 적어 두었어요.");
            return true;
        }

        private void ToEdit()
        {
            if (Empty && entry == null) DiaryStore.SetDraft(day, null);
            else if (!Save()) return;
            Hide();
            edit.Open(day);
        }

        private void OnApplicationPause(bool paused) { if (paused && IsOpen && entry == null) KeepDraft(); }

        // ---------- 기분과 질문 ----------

        private void PickMood(int i)
        {
            mood = mood == i ? -1 : i;
            Mark();
        }

        private void NextAsk()
        {
            ask = DiaryQuestions.For(day, ++step);
            Mark();
        }

        private void ToggleAsk()
        {
            ask = ask.Length > 0 ? "" : DiaryQuestions.For(day, step);
            PlayerPrefs.SetInt(AskKey, ask.Length > 0 ? 1 : 0);
            Mark();
            laid = Vector3.zero;
        }

        private void Mark()
        {
            for (int i = 0; i < Moods; i++) SetSliced(cells[i], mood == i ? buttonSprite : disabledSprite, 2.6f);
            askText.text = ask;
            question.gameObject.SetActive(ask.Length > 0);
            askButton.text = ask.Length > 0 ? "질문 빼기" : "질문 받기";
            Count(input.text);
        }

        private void Count(string text) { counter.text = text.Length + " / " + input.characterLimit; }

        // ---------- 자리 맞추기 ----------

        protected override void Update()
        {
            base.Update();
            if (!root.activeSelf) return;
            Lay();
            if (entry != null || (saveIn -= Time.unscaledDeltaTime) > 0f) return;
            saveIn = SaveEvery;
            if (input.text != saved) KeepDraft();
        }

        // 자판이 올라오면 글 칸이 자판 위까지로 줄어요. 자리가 좁으면 기분 고르기를 잠깐 감춰요
        private void Lay()
        {
            float want = Mathf.Max(0f, (KeyboardArea.Share - Safe.anchorMin.y) * rootRect.rect.height);
            if (want < lift)
            {
                // 단추를 누르는 동안 자리가 움직이면 빗나가서, 손을 뗀 뒤에 내려요
                if (Pointer.current != null && Pointer.current.press.isPressed) liftHold = 0.15f;
                liftHold -= Time.unscaledDeltaTime;
                if (liftHold <= 0f) lift = want;
            }
            else { lift = want; liftHold = 0.15f; }

            Vector3 now = new Vector3(safe.rect.width, safe.rect.height, lift);
            if (now.y < 1f || (laid - now).sqrMagnitude < 0.5f) return;
            laid = now;
            bool typing = lift > 1f;
            float low = typing ? lift + 8f : 196f;
            bool feel = now.y - low - 392f > 620f;
            moodRow.gameObject.SetActive(feel);
            below.gameObject.SetActive(!typing);
            panel.offsetMin = new Vector2(Edge - 14f, low);
            panel.offsetMax = new Vector2(14f - Edge, feel ? -392f : -176f);
            page.offsetMax = new Vector2(-Side - 26f, ask.Length > 0 ? -214f : -84f);
            Rule();
        }

        // 줄 간격을 글에 맞춰요
        private void Rule()
        {
            float between, center;
            if (TextRuler.Measure(input.textComponent, out between, out center)) lines.Set(center + between * 0.5f, between);      // 글자가 줄과 줄의 한가운데에
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            rootRect = NewRect("Write", canvas);
            Fill(rootRect);
            root = rootRect.gameObject;
            rootRect.gameObject.AddComponent<Image>().color = new Color(0.98f, 0.937f, 0.851f);
            safe = NewRect("Safe", rootRect);
            KeepSafe(safe);

            title = MakeText("Title", safe, 48, TextAnchor.MiddleCenter);
            TopRow(title.rectTransform, 50f, 92f, 250f);
            FitText(title, 32);
            Button x = MakeButton("Close", safe, null, null, null, new Vector2(110f, 110f));
            x.GetComponent<Image>().sprite = closeSprite;
            Anchor(x.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(Edge, -42f));
            x.onClick.AddListener(Leave);
            Button done = MakeButton("Done", safe, "다 썼어요", buttonSprite, null, new Vector2(206f, 100f));
            SetSliced(done.GetComponent<Image>(), buttonSprite, 2.1f);
            FontLook.Size(done.GetComponentInChildren<Text>(), 37);
            Anchor(done.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-Edge, -46f));
            done.onClick.AddListener(Done);

            moodRow = NewRect("Moods", safe);
            TopRow(moodRow, 172f, 212f, 40f);
            moodHead = MakeText("Head", moodRow, 31, TextAnchor.MiddleLeft);
            moodHead.color = TextSoft;
            TopRow(moodHead.rectTransform, 0f, 50f, 16f);
            for (int i = 0; i < Moods; i++)
            {
                int index = i;
                Button b = MakeButton("Mood_" + i, moodRow, null, disabledSprite, null, new Vector2(118f, 152f));
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - (Moods - 1) * 0.5f) * 125f, -54f));
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => PickMood(index));
                cells[i] = b.GetComponent<Image>();
                RectTransform pic = NewRect("Icon", b.transform);
                TopRow(pic, 20f, 76f, 0f);
                Image img = pic.gameObject.AddComponent<Image>();
                img.sprite = EmotionRecords.IconOf(icons, (EmotionType)i);
                img.preserveAspect = true;
                img.raycastTarget = false;
                Text t = MakeText("Name", b.transform, 27, TextAnchor.MiddleCenter);
                t.text = ((EmotionType)i).ToKorean();
                Row(t.rectTransform, 14f, 40f, 4f);
                FitText(t, 20);
            }

            panel = NewRect("Panel", safe);
            Fill(panel);
            SetSliced(panel.gameObject.AddComponent<Image>(), panelSprite, 1.6f);

            question = NewRect("Question", panel);
            TopRow(question, 76f, 122f, 58f);
            SetSliced(question.gameObject.AddComponent<Image>(), disabledSprite, 2f);
            askText = MakeText("Text", question, 36, TextAnchor.MiddleLeft);
            Fill(askText.rectTransform);
            askText.rectTransform.offsetMin = new Vector2(36f, 12f);
            askText.rectTransform.offsetMax = new Vector2(-236f, -6f);
            FitText(askText, 24);
            Button other = MakeButton("Next", question, "다른 질문", buttonSprite, null, new Vector2(200f, 88f));
            SetSliced(other.GetComponent<Image>(), buttonSprite, 2.4f);
            FontLook.Size(other.GetComponentInChildren<Text>(), 31);
            Anchor(other.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-18f, 3f));
            other.onClick.AddListener(NextAsk);

            page = NewRect("Page", panel);
            Fill(page);
            page.offsetMin = new Vector2(Side + 26f, 118f);
            page.offsetMax = new Vector2(-Side - 26f, -214f);
            Image back = page.gameObject.AddComponent<Image>();
            back.color = Color.clear;
            lines = NewRect("Lines", page).gameObject.AddComponent<RuledLines>();
            Fill(lines.rectTransform);
            lines.color = new Color(0.77f, 0.69f, 0.55f, 0.6f);
            lines.raycastTarget = false;
            Text hint = MakeText("Placeholder", page, 38, TextAnchor.UpperLeft), text = MakeText("Text", page, 38, TextAnchor.UpperLeft);
            hint.text = "짧게 적어도 좋아요";
            hint.color = new Color(TextDark.r, TextDark.g, TextDark.b, 0.45f);
            text.supportRichText = false;
            foreach (Text t in new[] { hint, text })
            {
                Fill(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(8f, 0f);
                t.rectTransform.offsetMax = new Vector2(-8f, 0f);
                FontLook.Lines(t, 1.25f);
            }
            input = page.gameObject.AddComponent<InputField>();
            input.targetGraphic = back;
            input.transition = Selectable.Transition.None;
            input.textComponent = text;
            input.placeholder = hint;
            input.lineType = InputField.LineType.MultiLineNewline;
            input.characterLimit = EncryptedEmotionStore.MaxMemoLength;
            input.customCaretColor = true;
            input.caretColor = new Color(0.37f, 0.55f, 0.24f);
            input.caretWidth = 4;
            input.onValueChanged.AddListener(Count);

            Text foot = MakeText("Foot", panel, 28, TextAnchor.MiddleLeft);
            foot.text = "이 휴대폰에만 잠가서 저장해요.";
            foot.color = TextSoft;
            Row(foot.rectTransform, 58f, 46f, Side + 34f);
            counter = MakeText("Counter", panel, 29, TextAnchor.MiddleRight);
            counter.color = TextSoft;
            Row(counter.rectTransform, 58f, 46f, Side + 34f);

            below = NewRect("Below", safe);
            Row(below, 50f, 124f, 40f);
            Button noAsk = MakeButton("Ask", below, "질문 빼기", disabledSprite, null, new Vector2(480f, 116f));
            SetSliced(noAsk.GetComponent<Image>(), disabledSprite, 2f);
            FontLook.Size(noAsk.GetComponentInChildren<Text>(), 37);
            Anchor(noAsk.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(-250f, 0f));
            noAsk.onClick.AddListener(ToggleAsk);
            askButton = noAsk.GetComponentInChildren<Text>();
            Button deco = MakeButton("Decorate", below, "꾸미기로 가기", disabledSprite, null, new Vector2(480f, 116f));
            SetSliced(deco.GetComponent<Image>(), disabledSprite, 2f);
            FontLook.Size(deco.GetComponentInChildren<Text>(), 37);
            Anchor(deco.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(250f, 0f));
            deco.onClick.AddListener(ToEdit);

            TrackWindow(root, Leave);
            root.SetActive(false);
        }
    }
}
