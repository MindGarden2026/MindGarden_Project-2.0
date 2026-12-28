using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 일기장: 한 달 달력 + 고른 날의 기록 읽기
    //  - 날짜 칸에는 그날 마지막으로 고른 기분 그림이 보여요. 기록이 없는 날은 날짜만 있어요.
    //  - 연속 기록, 통계, 빠뜨린 날 같은 표시는 만들지 않아요.
    //  - 기분을 고르면 잠시 뒤 "오늘 있었던 일을 적어 볼래요?" 하고 물어봐요 (끌 수 있어요).
    public class JournalUI : GardenUIBase
    {
        [Tooltip("기분 그림 (EmotionType 순서)")]
        [SerializeField] private Sprite[] icons = new Sprite[0];
        [SerializeField] private NoteUI note;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private DiaryBookUI book;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private LockUI locker;
        [Tooltip("기분을 고른 뒤 이만큼(초) 쉬었다가 물어봐요")]
        [SerializeField] private float askDelay = 1.5f;

        private const int MaxLength = 300;
        private const float RowWidth = 880f;
        private const string LocalOnly = "적은 글은 이 기기에만 저장돼요. 안 적어도 괜찮아요.";
        private static readonly string[] Weekdays = { "일", "월", "화", "수", "목", "금", "토" };

        private class Cell
        {
            public DateTime date;
            public Button button;
            public Image back, icon;
            public Text label;
        }

        private readonly List<Cell> cells = new List<Cell>();
        private Window window;
        [SerializeField] private HelpUI help;
        private Text monthText, dayText, emptyText, askText;
        private GameObject prev, next, bookButton;
        private RectTransform list;
        private DateTime month, selected;

        protected override int SortingOrder { get { return 15; } }

        private void OnEnable()
        {
            EmotionRecords.Recorded += OnRecorded;
            EmotionRecords.Changed += OnChanged;
        }

        private void OnDisable()
        {
            EmotionRecords.Recorded -= OnRecorded;
            EmotionRecords.Changed -= OnChanged;
        }

        private void OnChanged()
        {
            if (window.root.activeSelf) Refresh();
        }

        // ---------- 기분을 고른 뒤 물어보기 ----------

        private void OnRecorded(EmotionEntry entry)
        {
            StopAllCoroutines();
            if (entry.Emotion == EmotionType.Other) return;     // [기타]는 고르면서 이미 적었어요
            if (!JournalSettings.AskAfterCheckIn || RestMode.On) return;
            StartCoroutine(AskLater(entry));
        }

        private IEnumerator AskLater(EmotionEntry entry)
        {
            yield return new WaitForSecondsRealtime(askDelay);
            if (window.root.activeSelf || note.IsOpen || (editor != null && editor.IsBusy)) yield break;   // 다른 일을 시작했으면 묻지 않아요
            note.Open(new NoteUI.Request
            {
                title = "오늘 있었던 일을 적어 볼래요?",
                note = LocalOnly,
                placeholder = "짧게 적어도 좋아요",
                text = entry.memo,
                maxLength = MaxLength,
                left = "다음에",
                onSave = text => { if (text.Length > 0) { string before = entry.memo; EmotionRecords.UpdateMemo(entry, text); if (!help.AskAfter(text, before)) messages.Toast("일기장에 적어 두었어요."); } },
                onNever = () => { JournalSettings.AskAfterCheckIn = false; messages.Toast("이제 묻지 않을게요.\n일기장에서 다시 켤 수 있어요."); }
            });
        }

        // ---------- 열고 닫기 ----------

        /// <summary>일기장이 열려 있는지 (펼친 책과 고쳐 쓰는 창도 이 위에 떠요)</summary>
        public bool IsOpen { get { return window.root.activeSelf; } }

        public void Open() { locker.Guard("일기장을 열까요?", OpenNow); }

        /// <summary>펼친 책과 적던 창까지 모두 닫아요 (잠금)</summary>
        public void CloseAll()
        {
            note.Shut();
            book.Shut();
            Close();
        }

        private void OpenNow()
        {
            StopAllCoroutines();
            selected = DateTime.Now.Date;
            month = FirstOf(selected);
            ShowWindow(window);
            Refresh();
        }

        private void Close() { window.root.SetActive(false); }

        private static DateTime FirstOf(DateTime d) { return new DateTime(d.Year, d.Month, 1); }

        // 가장 오래된 기록이 있는 달. 그보다 앞은 비어 있어서 넘기지 않아요
        private static DateTime EarliestMonth()
        {
            DateTime min = FirstOf(DateTime.Now);
            foreach (EmotionEntry e in EmotionRecords.Store.Entries)
                if (e.LocalTime < min) min = FirstOf(e.LocalTime);
            return min;
        }

        private void ChangeMonth(int delta)
        {
            DateTime to = month.AddMonths(delta), last = FirstOf(DateTime.Now);
            if (to > last || to < EarliestMonth()) return;
            month = to;
            selected = to == last ? DateTime.Now.Date : to;
            Refresh();
        }

        // ---------- 다시 그리기 ----------

        private void Refresh()
        {
            DrawCalendar();
            DrawDay();
            askText.text = "기분을 고른 뒤 일기 물어보기: " + (JournalSettings.AskAfterCheckIn ? "켜짐" : "꺼짐");
        }

        private void DrawCalendar()
        {
            DateTime today = DateTime.Now.Date;
            monthText.text = month.Year + "년 " + month.Month + "월";
            prev.SetActive(month > EarliestMonth());
            next.SetActive(month < FirstOf(today));

            Dictionary<DateTime, EmotionEntry> latest = new Dictionary<DateTime, EmotionEntry>();
            foreach (EmotionEntry e in EmotionRecords.Store.Entries)
            {
                EmotionEntry old;
                DateTime d = e.LocalTime.Date;
                if (!latest.TryGetValue(d, out old) || e.createdUnixSeconds >= old.createdUnixSeconds) latest[d] = e;
            }

            int days = DateTime.DaysInMonth(month.Year, month.Month);
            for (int i = 0; i < cells.Count; i++)
            {
                Cell c = cells[i];
                int day = i - (int)month.DayOfWeek + 1;
                bool inMonth = day >= 1 && day <= days;
                c.button.gameObject.SetActive(inMonth);
                if (!inMonth) continue;

                c.date = month.AddDays(day - 1);
                c.button.interactable = c.date <= today;
                c.back.color = c.date == selected ? Color.white : Color.clear;
                c.label.text = c.date == today ? "오늘" : day.ToString();
                c.label.color = new Color(TextDark.r, TextDark.g, TextDark.b, c.date > today ? 0.35f : 1f);

                EmotionEntry e;
                bool has = latest.TryGetValue(c.date, out e);
                c.icon.enabled = has;
                if (has) c.icon.sprite = EmotionRecords.IconOf(icons, e.Emotion);
            }
        }

        private void DrawDay()
        {
            dayText.text = selected.Month + "월 " + selected.Day + "일 " + Weekdays[(int)selected.DayOfWeek] + "요일";
            for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);

            List<EmotionEntry> entries = EmotionRecords.OfDay(selected);
            emptyText.gameObject.SetActive(entries.Count == 0);
            emptyText.text = EmotionRecords.Store.Waiting ? "지난 기록을 잠시 열 수 없어요. 기록은 그대로 있어요.\n휴대폰을 다시 켠 뒤에 들러 주세요." : "이 날은 기록이 없어요.";
            bookButton.SetActive(entries.Count > 0);

            float y = 0f;
            foreach (EmotionEntry e in entries) y += MakeEntry(e, y);
            list.sizeDelta = new Vector2(0f, y);
            list.anchoredPosition = Vector2.zero;
        }

        // 기록 한 건을 만들고 높이를 돌려줘요
        private float MakeEntry(EmotionEntry entry, float top)
        {
            RectTransform row = NewRect("Entry", list);

            RectTransform icon = NewRect("Icon", row);
            icon.sizeDelta = new Vector2(76f, 76f);
            Anchor(icon, new Vector2(0f, 1f), new Vector2(0f, -4f));
            Image img = icon.gameObject.AddComponent<Image>();
            img.sprite = EmotionRecords.IconOf(icons, entry.Emotion);
            img.raycastTarget = false;

            Text head = MakeText("Head", row, 36, TextAnchor.MiddleLeft);
            head.text = entry.LocalTime.ToString("HH:mm") + "  " + entry.Emotion.ToKorean();
            head.rectTransform.sizeDelta = new Vector2(420f, 76f);
            Anchor(head.rectTransform, new Vector2(0f, 1f), new Vector2(96f, -4f));

            SmallButton(row, "지우기", 0f, () => confirm.Open("이 기록을 지울까요?",
                "고른 기분과 적은 글이 함께 사라져요.\n지우면 되돌릴 수 없어요.", "지우기", "그대로 두기", () => EmotionRecords.Remove(entry)));
            SmallButton(row, "고치기", -170f, () => Edit(entry));

            bool has = !string.IsNullOrEmpty(entry.memo);
            Text memo = MakeText("Memo", row, 32, TextAnchor.UpperLeft);
            memo.supportRichText = false;
            memo.text = has ? entry.memo : "적은 글이 없어요";
            if (!has) memo.color = new Color(TextDark.r, TextDark.g, TextDark.b, 0.55f);
            memo.rectTransform.sizeDelta = new Vector2(RowWidth - 96f, 0f);
            float h = memo.preferredHeight + 6f;
            memo.rectTransform.sizeDelta = new Vector2(RowWidth - 96f, h);
            Anchor(memo.rectTransform, new Vector2(0f, 1f), new Vector2(96f, -84f));

            float height = 84f + h + 28f;
            TopRow(row, top, height, 0f);
            return height;
        }

        private void SmallButton(Transform row, string label, float x, UnityEngine.Events.UnityAction act)
        {
            Button b = MakeButton(label, row, label, disabledSprite, null, new Vector2(160f, 76f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2.4f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 30);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(x, -4f));
            b.onClick.AddListener(act);
        }

        private void Edit(EmotionEntry entry)
        {
            note.Open(new NoteUI.Request
            {
                title = "기록 고치기",
                note = entry.LocalTime.ToString("M월 d일 HH:mm") + "  " + entry.Emotion.ToKorean(),
                placeholder = "비워 두면 적은 글이 지워져요",
                text = entry.memo,
                maxLength = Mathf.Max(MaxLength, (entry.memo ?? "").Length),
                left = "그대로 두기",
                onSave = text => { string before = entry.memo; EmotionRecords.UpdateMemo(entry, text); help.AskAfter(text, before); }
            });
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "일기장", 1606f, Close);
            RectTransform panel = window.panel;

            monthText = MakeText("Month", panel, 42, TextAnchor.MiddleCenter);
            TopRow(monthText.rectTransform, 186f, 84f, 300f);
            prev = MonthButton("◀", -1);
            next = MonthButton("▶", 1);

            const float w = RowWidth / 7f;
            for (int i = 0; i < 7; i++)
            {
                Text t = MakeText("Weekday", panel, 28, TextAnchor.MiddleCenter);
                t.text = Weekdays[i];
                t.rectTransform.sizeDelta = new Vector2(w, 42f);
                Anchor(t.rectTransform, new Vector2(0.5f, 1f), new Vector2((i - 3) * w, -278f));
            }
            for (int i = 0; i < 42; i++) MakeCell(i, w);

            dayText = MakeText("Day", panel, 40, TextAnchor.MiddleLeft);
            TopRow(dayText.rectTransform, 930f, 84f, 70f);
            Button b = MakeButton("Book", panel, "하루 모아보기", pillSprite, null, new Vector2(330f, 92f));
            SetSliced(b.GetComponent<Image>(), pillSprite, 2f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 34);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-70f, -926f));
            b.onClick.AddListener(() => book.Open(selected));
            bookButton = b.gameObject;

            // 기록 목록 (길면 위아래로 밀어서 봐요)
            RectTransform view = NewRect("Entries", panel);
            TopRow(view, 1030f, 416f, 70f);
            view.gameObject.AddComponent<Image>().color = Color.clear;
            RectMask2D mask = view.gameObject.AddComponent<RectMask2D>();
            list = NewRect("List", view);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = list.pivot = new Vector2(1f, 1f);
            list.sizeDelta = Vector2.zero;
            ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = list;
            scroll.horizontal = false;
            ListFade.Add(scroll, mask);

            emptyText = MakeText("Empty", view, 34, TextAnchor.MiddleCenter);
            emptyText.text = "이 날은 기록이 없어요.";
            Fill(emptyText.rectTransform);

            Button ask = MakeButton("Ask", panel, " ", disabledSprite, null, new Vector2(590f, 84f));
            SetSliced(ask.GetComponent<Image>(), disabledSprite, 2.2f);
            Anchor(ask.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(70f, 60f));
            askText = ask.GetComponentInChildren<Text>();
            FontLook.Size(askText, 32);
            askText.rectTransform.offsetMin = new Vector2(20f, 8f);
            askText.rectTransform.offsetMax = new Vector2(-20f, 0f);
            FitText(askText, 22);
            Button talk = MakeButton("Help", panel, "도움받을 곳", disabledSprite, null, new Vector2(276f, 84f));
            SetSliced(talk.GetComponent<Image>(), disabledSprite, 2.2f);
            Anchor(talk.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-70f, 60f));
            FontLook.Size(talk.GetComponentInChildren<Text>(), 32);
            talk.onClick.AddListener(() => help.Open());
            ask.onClick.AddListener(() => { JournalSettings.AskAfterCheckIn = !JournalSettings.AskAfterCheckIn; Refresh(); });
        }

        private GameObject MonthButton(string label, int delta)
        {
            Button b = MakeButton("Month" + delta, window.panel, label, disabledSprite, null, new Vector2(130f, 84f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2.2f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 34);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(delta * 260f, -186f));
            b.onClick.AddListener(() => ChangeMonth(delta));
            return b.gameObject;
        }

        private void MakeCell(int i, float w)
        {
            Cell c = new Cell();
            c.button = MakeButton("Day_" + i, window.panel, null, buttonSprite, null, new Vector2(w - 6f, 96f));
            c.button.transition = Selectable.Transition.None;
            Anchor(c.button.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i % 7 - 3) * w, -324f - i / 7 * 99f));
            c.back = c.button.GetComponent<Image>();
            SetSliced(c.back, buttonSprite, 3.2f);
            c.button.onClick.AddListener(() => { selected = c.date; Refresh(); });

            RectTransform icon = NewRect("Icon", c.button.transform);
            Row(icon, 42f, 48f, 0f);
            c.icon = icon.gameObject.AddComponent<Image>();
            c.icon.preserveAspect = true;
            c.icon.raycastTarget = false;
            c.label = MakeText("Label", c.button.transform, 26, TextAnchor.MiddleCenter);
            Row(c.label.rectTransform, 12f, 30f, 0f);
            cells.Add(c);
        }
    }
}
