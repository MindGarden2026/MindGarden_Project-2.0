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
    //  - 맨 아래 [많이 힘들다면, 도움받을 곳]은 상담 전화를 보여 줘요. 어떤 기분을 골라도 먼저 권하지는 않아요.
    //  - [기타]는 한 줄(100자)을 적을 수 있어요. 적은 글은 화면에 보이지 않고 기록에만 남아요.
    public class MoodUI : GardenUIBase
    {
        [Tooltip("기분 그림. EmotionType 순서 (평온, 기쁨, 피곤, 우울, 불안, 화남, 외로움, 무감각, 기타)")]
        [SerializeField] private Sprite[] icons = new Sprite[0];
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private NoteUI note;
        [SerializeField] private HelpUI help;
        [SerializeField] private SeedPickerUI messages;     // 안내 문구를 띄워 주는 곳

        private readonly List<Image> cells = new List<Image>();     // EmotionType 순서
        private GameObject pill;
        private Image pillIcon;
        private Text pillText;
        private Window choose;

        protected override int SortingOrder { get { return 14; } }
        protected override int RestingOrder { get { return 0; } }        // 왼쪽 위 표시는 다른 창 아래에

        private void OnEnable()
        {
            if (editor != null) editor.StateChanged += Refresh;
            MeadowController.Changed += Refresh;
            VisitController.Changed += Refresh;
            EmotionRecords.Changed += Refresh;      // 일기장에서 지웠을 때도 맞춰요
        }

        private void OnDisable()
        {
            if (editor != null) editor.StateChanged -= Refresh;
            MeadowController.Changed -= Refresh;
            VisitController.Changed -= Refresh;
            EmotionRecords.Changed -= Refresh;
        }

        private void Start()
        {
            Refresh();
            // 시작 화면이 끝난 뒤에. 처음에는 튜토리얼부터 해요
            TitleUI.WhenDone(() => { if (EmotionRecords.Today == null && !TutorialState.Due && !TutorialState.Running) Open(); });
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

        private void Refresh()
        {
            if (pill == null) return;
            pill.SetActive((editor == null || !editor.IsBusy) && !MeadowController.Active && !VisitController.Active);

            EmotionEntry today = EmotionRecords.Today;
            pillText.text = today == null ? "지금 마음은 어떤가요?" : "오늘의 마음: " + today.Emotion.ToKorean();
            pillIcon.sprite = EmotionRecords.IconOf(icons, today == null ? EmotionType.Other : today.Emotion);
            for (int i = 0; i < cells.Count; i++)
                cells[i].color = today != null && today.emotion == i ? Color.white : Color.clear;
        }

        private void Pick(EmotionType type)
        {
            choose.root.SetActive(false);
            if (type == EmotionType.Other)
            {
                note.Open(new NoteUI.Request
                {
                    title = "한 줄로 적어 볼까요?",
                    note = "적은 글은 이 휴대폰에만 저장돼요. 안 적어도 괜찮아요.",
                    placeholder = "예: 설명하기 어려운 하루였어요",
                    maxLength = 100,
                    left = "글 없이 기록",
                    onLeft = () => Record(type, ""),
                    onSave = text => Record(type, text)
                });
                return;
            }
            Record(type, "");
        }

        private void Record(EmotionType type, string memo)
        {
            EmotionRecords.Record(type, memo);
            if (!help.AskAfter(memo)) messages.Toast("오늘의 마음을 적어 두었어요.");
        }

        private void Skip()
        {
            choose.root.SetActive(false);
            messages.Toast("괜찮아요. 말하지 않아도\n정원은 여기 있어요.");
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            BuildPill();
            BuildChoose(canvas);
        }

        private void BuildPill()
        {
            Button b = MakeButton("Mood", Safe, null, pillSprite, null, new Vector2(540f, 108f));
            SetSliced(b.GetComponent<Image>(), pillSprite, 1.9f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(Edge, -52f));
            b.onClick.AddListener(Open);
            pill = b.gameObject;
            Spots["mood"] = b.GetComponent<RectTransform>();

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
            choose = MakeWindow(canvas, "지금 마음은 어떤가요?", 1246f, () => choose.root.SetActive(false));
            Text sub = MakeText("Note", choose.panel, 32, TextAnchor.MiddleCenter);
            sub.text = "고르지 않아도 괜찮아요. 몇 번이든 바꿀 수 있어요.";
            TopRow(sub.rectTransform, PanelTop + 86f, 50f, 60f);
            FitText(sub, 24);

            Array types = Enum.GetValues(typeof(EmotionType));
            for (int i = 0; i < types.Length; i++)
            {
                EmotionType type = (EmotionType)types.GetValue(i);
                if (type == EmotionType.Note) continue;         // 기분 없이 쓴 일기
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
                img.sprite = EmotionRecords.IconOf(icons, type);
                img.preserveAspect = true;
                img.raycastTarget = false;

                Text name = MakeText("Name", b.transform, 38, TextAnchor.MiddleCenter);
                name.text = type.ToKorean();
                Row(name.rectTransform, 24f, 54f, 20f);
            }

            Button skip = MakeButton("Skip", choose.panel, "지금은 말하고 싶지 않아요", pillSprite, null, new Vector2(620f, 118f));
            Anchor(skip.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 162f));
            FontLook.Size(skip.GetComponentInChildren<Text>(), 38);
            skip.onClick.AddListener(Skip);

            Button talk = MakeButton("Help", choose.panel, "많이 힘들다면, 도움받을 곳", disabledSprite, null, new Vector2(520f, 84f));
            SetSliced(talk.GetComponent<Image>(), disabledSprite, 2.4f);
            Anchor(talk.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 64f));
            FontLook.Size(talk.GetComponentInChildren<Text>(), 32);
            talk.onClick.AddListener(() => help.Open());
        }
    }
}
