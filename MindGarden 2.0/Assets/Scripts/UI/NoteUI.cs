using System;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 글을 적는 창 하나를 여러 곳에서 같이 써요: [기타] 한 줄, 기분을 고른 뒤 일기, 일기 고치기
    //  - 닫기나 창 바깥을 누르면 아무것도 저장하지 않고 닫혀요.
    public class NoteUI : GardenUIBase
    {
        public class Request
        {
            public string title;
            public string note;             // 제목 아래 작은 안내
            public string placeholder = "";
            public string text = "";        // 처음에 들어 있을 글
            public int maxLength = 300;
            public bool singleLine;         // 이름처럼 한 줄만 적을 때
            public string left;             // 왼쪽 버튼 글자
            public Action onLeft;           // 비워 두면 그냥 닫혀요
            public Action<string> onSave;
            public Action<string> onWide;   // 있으면 [넓게 쓰기]가 보여요. 적던 글을 넘겨줘요
            public Action onNever;          // 있으면 [이제 묻지 않기]가 보여요
        }

        private Request now;
        private Window window;
        private InputField input;
        private Text note, hint, counter, leftText;
        private GameObject never, wide;

        protected override int SortingOrder { get { return 18; } }

        public bool IsOpen { get { return window.root.activeSelf; } }

        public void Open(Request r)
        {
            now = r;
            window.title.text = r.title;
            note.text = r.note;
            bool two = r.note != null && r.note.Contains("\n");        // 두 줄이면 자리를 넓혀요
            TopRow(note.rectTransform, PanelTop + (two ? 74f : 86f), two ? 86f : 50f, 60f);
            hint.text = r.placeholder;
            leftText.text = r.left;
            never.SetActive(r.onNever != null);
            wide.SetActive(r.onWide != null);
            input.lineType = r.singleLine ? InputField.LineType.SingleLine : InputField.LineType.MultiLineNewline;
            input.characterLimit = r.maxLength;
            input.text = r.text ?? "";
            ShowCount(input.text);
            ShowWindow(window);
        }

        /// <summary>저장하지 않고 닫아요 (잠금)</summary>
        public void Shut() { if (window.root.activeSelf) Close(); }

        private void Close()
        {
            now = null;
            window.root.SetActive(false);
        }

        private void Left()
        {
            Action act = now != null ? now.onLeft : null;
            Close();
            if (act != null) act();
        }

        private void Save()
        {
            Action<string> act = now != null ? now.onSave : null;
            string text = input.text.Trim();
            Close();
            if (text.Length > 0) AudioManager.Play(SfxId.Write);
            if (act != null) act(text);
        }

        private void Wide()
        {
            Action<string> act = now != null ? now.onWide : null;
            string text = input.text;
            Close();
            if (act != null) act(text);
        }

        private void Never()
        {
            Action act = now != null ? now.onNever : null;
            Close();
            if (act != null) act();
        }

        private void ShowCount(string text)
        {
            counter.text = text.Length + " / " + (now != null ? now.maxLength : 0);
        }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "", 900f, Close);
            KeepAboveKeyboard(window);
            RectTransform panel = window.panel;
            FitText(window.title, 32);
            note = MakeText("Note", panel, 32, TextAnchor.MiddleCenter);
            TopRow(note.rectTransform, PanelTop + 86f, 50f, 60f);
            FitText(note, 24);

            RectTransform box = NewRect("Input", panel);
            TopRow(box, 258f, 330f, 80f);
            Image bg = box.gameObject.AddComponent<Image>();
            SetSliced(bg, disabledSprite, 1.9f);

            hint = MakeText("Placeholder", box, 32, TextAnchor.UpperLeft);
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
            input.lineType = InputField.LineType.MultiLineNewline;
            TypingCare.Apply(input);
            input.onValueChanged.AddListener(ShowCount);

            counter = MakeText("Counter", panel, 28, TextAnchor.MiddleRight);
            TopRow(counter.rectTransform, 604f, 60f, 110f);

            Button n = MakeButton("Never", panel, "이제 묻지 않기", disabledSprite, null, new Vector2(300f, 76f));
            SetSliced(n.GetComponent<Image>(), disabledSprite, 2.4f);
            Anchor(n.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(80f, -600f));
            FontLook.Size(n.GetComponentInChildren<Text>(), 30);
            n.onClick.AddListener(Never);
            never = n.gameObject;

            Button wider = MakeButton("Wide", panel, "넓게 쓰기", disabledSprite, null, new Vector2(240f, 76f));
            SetSliced(wider.GetComponent<Image>(), disabledSprite, 2.4f);
            Anchor(wider.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(392f, -600f));
            FontLook.Size(wider.GetComponentInChildren<Text>(), 30);
            wider.onClick.AddListener(Wide);
            wide = wider.gameObject;

            Button left = MakeButton("Left", panel, " ", disabledSprite, null, new Vector2(400f, 132f));
            Anchor(left.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(80f, 60f));
            left.onClick.AddListener(Left);
            leftText = left.GetComponentInChildren<Text>();
            Button save = MakeButton("Save", panel, "저장", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(save.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-80f, 60f));
            save.onClick.AddListener(Save);
        }
    }
}
