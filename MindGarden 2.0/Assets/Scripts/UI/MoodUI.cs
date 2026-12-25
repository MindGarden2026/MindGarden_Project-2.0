using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 기분 카드
    //  - 왼쪽 위 [오늘의 마음]을 누르면 기분 9가지를 고르는 창이 열려요.
    //  - 오늘 아직 고르지 않았으면 켤 때 한 번 물어봐요. 닫아도 아무 일 없어요.
    //  - 하루에 몇 번이든 바꿀 수 있고, 보상이나 연속 기록은 없어요.
    //  - [기타]는 한 줄(100자)을 적을 수 있어요. 적은 글은 화면에 보이지 않고 기록에만 남아요.
    public class MoodUI : GardenUIBase
    {
        [Tooltip("기분 그림. EmotionType 순서 (평온, 기쁨, 피곤, 우울, 불안, 화남, 외로움, 무감각, 기타)")]
        [SerializeField] private Sprite[] icons = new Sprite[0];
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private SeedPickerUI messages;     // 안내 문구를 띄워 주는 곳

        private const int MaxLength = 100;

        private readonly List<Image> cells = new List<Image>();     // EmotionType 순서
        private GameObject pill;
        private Image pillIcon;
        private Text pillText;
        private Window choose, write;
        private InputField input;
        private Text counter;

        protected override int SortingOrder { get { return 14; } }

        private void OnEnable()
        {
            if (editor != null) editor.StateChanged += Refresh;
        }

        private void OnDisable()
        {
            if (editor != null) editor.StateChanged -= Refresh;
        }

        private void Start()
        {
            Refresh();
            if (EmotionRecords.Today == null) Open();
        }

        // 켜 둔 채로 날이 바뀌었을 수 있어서, 돌아올 때 다시 그려요
        private void OnApplicationPause(bool paused)
        {
            if (!paused) Refresh();
        }

        public void Open()
        {
            Refresh();
            ShowWindow(choose);
        }

        private Sprite IconOf(EmotionType type)
        {
            int i = (int)type;
            return i < icons.Length ? icons[i] : null;
        }

        private void Refresh()
        {
            if (pill == null) return;
            pill.SetActive(editor == null || !editor.IsActive);

            EmotionEntry today = EmotionRecords.Today;
            pillText.text = today == null ? "지금 마음은 어떤가요?" : "오늘의 마음: " + today.Emotion.ToKorean();
            pillIcon.sprite = IconOf(today == null ? EmotionType.Other : today.Emotion);
            for (int i = 0; i < cells.Count; i++)
                cells[i].color = today != null && today.emotion == i ? Color.white : Color.clear;
        }

        private void Pick(EmotionType type)
        {
            choose.root.SetActive(false);
            if (type == EmotionType.Other)
            {
                input.text = "";
                ShowCount("");
                ShowWindow(write);
                return;
            }
            Record(type, "");
        }

        private void Record(EmotionType type, string memo)
        {
            EmotionRecords.Record(type, memo);
            Refresh();
            messages.Toast("오늘의 마음을 적어 두었어요.");
        }

        private void FinishWriting(bool keepText)
        {
            string memo = keepText ? input.text.Trim() : "";
            write.root.SetActive(false);
            Record(EmotionType.Other, memo);
        }

        private void Skip()
        {
            choose.root.SetActive(false);
            messages.Toast("괜찮아요. 말하지 않아도\n정원은 여기 있어요.");
        }

        private void ShowCount(string text)
        {
            counter.text = text.Length + " / " + MaxLength;
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            BuildPill();
            BuildChoose(canvas);
            BuildWrite(canvas);
        }

        private void BuildPill()
        {
            Button b = MakeButton("Mood", Safe, null, disabledSprite, null, new Vector2(500f, 108f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 1.9f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(30f, -30f));
            b.onClick.AddListener(Open);
            pill = b.gameObject;

            RectTransform icon = NewRect("Icon", b.transform);
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.sizeDelta = new Vector2(78f, 78f);
            icon.anchoredPosition = new Vector2(63f, 4f);
            pillIcon = icon.gameObject.AddComponent<Image>();
            pillIcon.raycastTarget = false;

            pillText = MakeText("Text", b.transform, 36, TextAnchor.MiddleCenter);
            Fill(pillText.rectTransform);
            pillText.rectTransform.offsetMin = new Vector2(110f, 8f);
            pillText.rectTransform.offsetMax = new Vector2(-28f, 0f);
            FitText(pillText, 26);
        }

        private void BuildChoose(RectTransform canvas)
        {
            choose = MakeWindow(canvas, "지금 마음은 어떤가요?", 1150f, () => choose.root.SetActive(false));
            Text note = MakeText("Note", choose.panel, 32, TextAnchor.MiddleCenter);
            note.text = "고르지 않아도 괜찮아요. 몇 번이든 바꿀 수 있어요.";
            TopRow(note.rectTransform, PanelTop + 86f, 50f, 60f);
            FitText(note, 24);

            Array types = Enum.GetValues(typeof(EmotionType));
            for (int i = 0; i < types.Length; i++)
            {
                EmotionType type = (EmotionType)types.GetValue(i);
                Button b = MakeButton("Mood_" + type, choose.panel, null, buttonSprite, null, new Vector2(286f, 220f));
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i % 3 - 1) * 306f, -250f - i / 3 * 232f));
                b.transition = Selectable.Transition.None;      // 칸 색은 "오늘 고른 기분" 표시로 써요
                b.onClick.AddListener(() => Pick(type));
                Image cell = b.GetComponent<Image>();
                SetSliced(cell, buttonSprite, 1.9f);
                cells.Add(cell);

                RectTransform icon = NewRect("Icon", b.transform);
                Row(icon, 78f, 130f, 0f);
                Image img = icon.gameObject.AddComponent<Image>();
                img.sprite = IconOf(type);
                img.preserveAspect = true;
                img.raycastTarget = false;

                Text name = MakeText("Name", b.transform, 38, TextAnchor.MiddleCenter);
                name.text = type.ToKorean();
                Row(name.rectTransform, 24f, 54f, 20f);
            }

            Button skip = MakeButton("Skip", choose.panel, "지금은 말하고 싶지 않아요", pillSprite, null, new Vector2(620f, 118f));
            Anchor(skip.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 62f));
            skip.GetComponentInChildren<Text>().fontSize = 38;
            skip.onClick.AddListener(Skip);
        }

        private void BuildWrite(RectTransform canvas)
        {
            write = MakeWindow(canvas, "한 줄로 적어 볼까요?", 810f, () => write.root.SetActive(false));
            Text note = MakeText("Note", write.panel, 32, TextAnchor.MiddleCenter);
            note.text = "적은 글은 이 기기에만 저장돼요. 안 적어도 괜찮아요.";
            TopRow(note.rectTransform, PanelTop + 86f, 50f, 60f);
            FitText(note, 24);

            RectTransform box = NewRect("Input", write.panel);
            TopRow(box, 258f, 250f, 80f);
            Image bg = box.gameObject.AddComponent<Image>();
            SetSliced(bg, disabledSprite, 1.9f);

            Text hint = MakeText("Placeholder", box, 32, TextAnchor.UpperLeft);
            hint.text = "예: 설명하기 어려운 하루였어요";
            hint.color = new Color(TextDark.r, TextDark.g, TextDark.b, 0.55f);
            Text text = MakeText("Text", box, 32, TextAnchor.UpperLeft);
            text.supportRichText = false;
            foreach (Text t in new[] { hint, text })
            {
                Fill(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(44f, 24f);
                t.rectTransform.offsetMax = new Vector2(-44f, -22f);
            }

            input = box.gameObject.AddComponent<InputField>();
            input.targetGraphic = bg;
            input.textComponent = text;
            input.placeholder = hint;
            input.lineType = InputField.LineType.MultiLineSubmit;   // 길면 다음 줄로 넘어가고, 엔터는 입력 끝
            input.characterLimit = MaxLength;
            input.onValueChanged.AddListener(ShowCount);

            counter = MakeText("Counter", write.panel, 28, TextAnchor.MiddleRight);
            TopRow(counter.rectTransform, 514f, 44f, 110f);

            Button no = MakeButton("NoText", write.panel, "글 없이 기록", disabledSprite, null, new Vector2(400f, 132f));
            Anchor(no.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(80f, 60f));
            no.onClick.AddListener(() => FinishWriting(false));
            Button save = MakeButton("Save", write.panel, "저장", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(save.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-80f, 60f));
            save.onClick.AddListener(() => FinishWriting(true));
        }
    }
}
