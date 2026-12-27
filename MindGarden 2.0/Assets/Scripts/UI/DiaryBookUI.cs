using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGarden
{
    // 하루 모아보기: 하루를 일기장처럼 한 쪽씩 넘겨 읽어요
    //  - 첫 쪽: 그날 고른 기분들 / 가운데: 기록 한 건이 한 쪽 / 마지막 쪽: 하루를 마치는 한마디
    //  - 좌우로 밀거나 아래 버튼으로 넘겨요. 고치기와 지우기는 일기장 달력에서 해요.
    //  - 한마디는 같은 날짜면 늘 같은 것이 나와요 (DiaryQuoteBank).
    public class DiaryBookUI : GardenUIBase
    {
        [Tooltip("기분 그림 (EmotionType 순서)")]
        [SerializeField] private Sprite[] icons = new Sprite[0];
        [Tooltip("한 쪽을 넘기는 시간(초)")]
        [SerializeField] private float turnSeconds = 0.6f;

        private Window window;
        private Image icon;
        private Text heading, body, author, dots;
        private Button prev, next;
        private List<EmotionEntry> entries = new List<EmotionEntry>();
        private DateTime date;
        private int page;
        private bool turning, pressing;
        private Vector2 pressAt;

        // 첫 쪽 + 기록 수 + 마지막 쪽
        private int PageCount { get { return entries.Count + 2; } }

        protected override int SortingOrder { get { return 16; } }

        public void Open(DateTime day)
        {
            date = day.Date;
            entries = EmotionRecords.OfDay(date);
            page = 0;
            turning = pressing = false;
            Fold(1f);
            ShowWindow(window);
            AudioManager.Play(SfxId.PageTurn);
            Draw();
        }

        private void Close()
        {
            StopAllCoroutines();
            window.root.SetActive(false);
            AudioManager.Play(SfxId.BookClose);
        }

        protected override void Update()
        {
            base.Update();
            Pointer p = Pointer.current;
            if (p == null || !window.root.activeSelf) return;
            Vector2 pos = p.position.ReadValue();
            if (p.press.wasPressedThisFrame)
            {
                pressAt = pos;
                pressing = RectTransformUtility.RectangleContainsScreenPoint(window.panel, pos, null);
            }
            else if (p.press.wasReleasedThisFrame && pressing)
            {
                pressing = false;
                Vector2 d = pos - pressAt;
                if (Mathf.Abs(d.x) > Screen.width * 0.1f && Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.2f) Turn(d.x < 0f ? 1 : -1);
            }
        }

        // ---------- 넘기기 ----------

        private void Turn(int dir)
        {
            int to = page + dir;
            if (turning || to < 0 || to >= PageCount) return;
            StartCoroutine(TurnTo(to));
        }

        // 왼쪽 책등을 축으로 종이가 접혔다가 새 쪽이 펼쳐져요. 가장 얇을 때 내용을 바꿔요
        private IEnumerator TurnTo(int to)
        {
            turning = true;
            AudioManager.Play(SfxId.PageTurn);
            for (float t = 0f; t < turnSeconds; t += Time.unscaledDeltaTime)
            {
                float angle = Mathf.SmoothStep(0f, 3.14159f, t / turnSeconds);
                if (page != to && angle > 1.5708f) { page = to; Draw(); }
                Fold(Mathf.Abs(Mathf.Cos(angle)));
                yield return null;
            }
            if (page != to) { page = to; Draw(); }
            Fold(1f);
            turning = false;
        }

        private void Fold(float width)
        {
            window.panel.localScale = new Vector3(Mathf.Max(0.001f, width), 1f, 1f);
        }

        // ---------- 한 쪽 그리기 ----------

        private void Draw()
        {
            EmotionEntry last = entries.Count > 0 ? entries[entries.Count - 1] : null;
            window.title.text = date.Year + "년 " + date.Month + "월 " + date.Day + "일";
            EmotionEntry shown = page >= 1 && page <= entries.Count ? entries[page - 1] : last;
            icon.enabled = shown != null;
            if (shown != null) icon.sprite = EmotionRecords.IconOf(icons, shown.Emotion);
            author.text = "";
            SetBody(TextAnchor.UpperLeft, 38, 24, 1f);

            if (page == 0)
            {
                heading.text = "이날의 마음";
                StringBuilder sb = new StringBuilder();
                foreach (EmotionEntry e in entries)
                    sb.Append(e.LocalTime.ToString("HH:mm")).Append("   ").Append(e.Emotion.ToKorean()).Append('\n');
                SetBody(TextAnchor.UpperCenter, 40, 22, 1f);
                body.text = entries.Count > 0 ? sb.ToString().TrimEnd() : "이 날은 기록이 없어요.";
            }
            else if (page <= entries.Count)
            {
                heading.text = shown.LocalTime.ToString("HH:mm") + "  " + shown.Emotion.ToKorean();
                bool has = !string.IsNullOrEmpty(shown.memo);
                if (!has) SetBody(TextAnchor.UpperCenter, 38, 24, 0.55f);
                body.text = has ? shown.memo : "적은 글이 없어요";
            }
            else
            {
                heading.text = "하루를 마치며";
                DiaryQuote q = PickQuote(last);
                SetBody(TextAnchor.MiddleCenter, 46, 30, 1f);
                body.text = q != null ? q.text : "";
                author.text = q != null && !string.IsNullOrEmpty(q.author) ? "- " + q.author : "";
            }

            prev.interactable = page > 0;
            next.interactable = page < PageCount - 1;
            if (PageCount > 12) dots.text = (page + 1) + " / " + PageCount;
            else
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < PageCount; i++) sb.Append(i == page ? "•" : "<color=#40241255>•</color>");
                dots.text = sb.ToString();
            }
        }

        private void SetBody(TextAnchor align, int size, int smallest, float alpha)
        {
            body.alignment = align;
            FontLook.Size(body, size);
            body.color = new Color(TextDark.r, TextDark.g, TextDark.b, alpha);
            FitText(body, smallest);
        }

        // 그날 마지막 기분에 어울리는 한마디. 같은 날짜면 늘 같은 것
        private DiaryQuote PickQuote(EmotionEntry last)
        {
            List<DiaryQuote> pool = new List<DiaryQuote>();
            foreach (DiaryQuote q in DiaryQuoteBank.All)
                if (q.emotions == null || q.emotions.Length == 0 || (last != null && Array.IndexOf(q.emotions, last.Emotion) >= 0)) pool.Add(q);
            return pool.Count > 0 ? pool[(date.Year * 400 + date.DayOfYear) % pool.Count] : null;
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "", 1290f, Close);
            RectTransform panel = window.panel;

            // 종이를 위로 올려 아래에 버튼 자리를 만들고, 왼쪽을 축으로 접히게 해요
            panel.pivot = new Vector2(0f, 0.5f);
            Row(panel, 210f, 1290f, 30f);

            RectTransform ir = NewRect("Icon", panel);
            TopRow(ir, 200f, 170f, 0f);
            icon = ir.gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            heading = MakeText("Heading", panel, 46, TextAnchor.MiddleCenter);
            TopRow(heading.rectTransform, 388f, 70f, 100f);
            body = MakeText("Body", panel, 38, TextAnchor.UpperLeft);
            body.supportRichText = false;
            TopRow(body.rectTransform, 490f, 620f, 100f);
            author = MakeText("Author", panel, 34, TextAnchor.MiddleCenter);
            TopRow(author.rectTransform, 1126f, 56f, 100f);

            prev = MakeButton("Prev", window.holder, "이전", buttonSprite, disabledSprite, new Vector2(270f, 132f));
            Anchor(prev.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(50f, 50f));
            prev.onClick.AddListener(() => Turn(-1));
            next = MakeButton("Next", window.holder, "다음", buttonSprite, disabledSprite, new Vector2(270f, 132f));
            Anchor(next.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-50f, 50f));
            next.onClick.AddListener(() => Turn(1));

            RectTransform strip = NewRect("Dots", window.holder);
            strip.sizeDelta = new Vector2(400f, 84f);
            Anchor(strip, new Vector2(0.5f, 0f), new Vector2(0f, 74f));
            Image sb = strip.gameObject.AddComponent<Image>();
            SetSliced(sb, disabledSprite, 2.2f);
            sb.raycastTarget = false;
            dots = MakeText("Text", strip, 34, TextAnchor.MiddleCenter);
            Fill(dots.rectTransform);
            dots.rectTransform.offsetMin = new Vector2(24f, 8f);
            dots.rectTransform.offsetMax = new Vector2(-24f, 0f);
            FitText(dots, 18);
        }
    }
}
