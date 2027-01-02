using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 일기장: 한 달 달력 + 고른 날의 기록 읽기
    //  - 날짜 칸에는 그날 마지막으로 고른 기분 그림이 보여요. 기록이 없는 날은 날짜만 있어요.
    //  - 하루에 한 장씩 사진과 스티커로 꾸밀 수 있어요 (DiaryEditUI). 사진을 붙인 날은 달력에 작은 사진이 보여요.
    //  - 연속 기록, 통계, 빠뜨린 날 같은 표시는 만들지 않아요.
    //  - [일기 쓰기]로 기분 없이도, 지난 날도 쓸 수 있어요 (DiaryWriteUI). 달 이름을 누르면 연도와 달을 골라 바로 가요.
    //  - 기분을 고르면 잠시 뒤 "오늘 있었던 일을 적어 볼래요?" 하고 물어봐요 (끌 수 있어요).
    public class JournalUI : GardenUIBase
    {
        [Tooltip("기분 그림 (EmotionType 순서)")]
        [SerializeField] private Sprite[] icons = new Sprite[0];
        [SerializeField] private NoteUI note;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private DiaryBookUI book;
        [SerializeField] private DiaryEditUI edit;
        [SerializeField] private DiaryWriteUI write;
        [SerializeField] private DiaryFindUI find;
        [SerializeField] private DiaryPastUI past;
        [SerializeField] private DiaryArt art;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private LockUI locker;
        [Tooltip("기분을 고른 뒤 이만큼(초) 쉬었다가 물어봐요")]
        [SerializeField] private float askDelay = 1.5f;

        private const int MaxLength = EncryptedEmotionStore.MaxMemoLength;
        private const float RowWidth = 880f, SmallWidth = 280f;
        private const string LocalOnly = "적은 글은 이 휴대폰에만 저장돼요. 안 적어도 괜찮아요.";
        private static readonly string[] Weekdays = { "일", "월", "화", "수", "목", "금", "토" };

        private class Cell
        {
            public DateTime date;
            public Button button;
            public Image back, icon, mark;
            public Text label;
        }

        private readonly List<Cell> cells = new List<Cell>();
        private Window window;
        [SerializeField] private HelpUI help;
        private Text monthText, dayText, emptyText, askText, writeText, yearText;
        private GameObject prev, next, bookButton;
        private Window jump;                // 달 고르기
        private readonly Button[] months = new Button[12];
        private Button lastYear, nextYear;
        private int year;
        private RectTransform list, view, small, smallPage;
        private DiaryPageView smallView;
        private DateTime month, selected;

        protected override int SortingOrder { get { return 15; } }

        private void OnEnable()
        {
            EmotionRecords.Recorded += OnRecorded;
            EmotionRecords.Changed += OnChanged;
            DiaryStore.Changed += OnChanged;
            write.Closed += OnChanged;
        }

        private void OnDisable()
        {
            EmotionRecords.Recorded -= OnRecorded;
            EmotionRecords.Changed -= OnChanged;
            DiaryStore.Changed -= OnChanged;
            write.Closed -= OnChanged;
        }

        private void OnChanged()
        {
            if (window.root.activeSelf) Refresh();
        }

        // ---------- 기분을 고른 뒤 물어보기 ----------

        private void OnRecorded(EmotionEntry entry)
        {
            StopAllCoroutines();
            if (entry.Emotion == EmotionType.Other || !string.IsNullOrEmpty(entry.memo)) return;     // [기타]는 고르면서 이미 적었어요
            if (!JournalSettings.AskAfterCheckIn || RestMode.On) return;
            StartCoroutine(AskLater(entry));
        }

        private IEnumerator AskLater(EmotionEntry entry)
        {
            yield return new WaitForSecondsRealtime(askDelay);
            if (window.root.activeSelf || note.IsOpen || write.IsOpen || (editor != null && editor.IsBusy)) yield break;   // 다른 일을 시작했으면 묻지 않아요
            note.Open(new NoteUI.Request
            {
                title = "오늘 있었던 일을 적어 볼래요?",
                note = LocalOnly,
                placeholder = "짧게 적어도 좋아요",
                text = entry.memo,
                maxLength = MaxLength,
                left = "다음에",
                onWide = text => write.Fix(entry, text),
                onSave = text => { if (text.Length > 0) { string before = entry.memo; EmotionRecords.UpdateMemo(entry, text); if (!help.AskAfter(text, before)) messages.Toast("일기장에 적어 두었어요."); } },
                onNever = () => { JournalSettings.AskAfterCheckIn = false; messages.Toast("이제 묻지 않을게요.\n일기장에서 다시 켤 수 있어요."); }
            });
        }

        // ---------- 열고 닫기 ----------

        /// <summary>일기장이 열려 있는지 (펼친 책과 고쳐 쓰는 창도 이 위에 떠요)</summary>
        public bool IsOpen { get { return window.root.activeSelf || write.IsOpen; } }

        public void Open() { locker.Guard("일기장을 열까요?", OpenNow); }

        /// <summary>펼친 책과 적던 창까지 모두 닫아요 (잠금)</summary>
        public void CloseAll()
        {
            note.Shut();
            write.Shut();
            find.Shut();
            past.Shut();
            edit.Shut();
            jump.root.SetActive(false);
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

        private void Close()
        {
            window.root.SetActive(false);
            DiaryPageView.Clear(smallPage);
            DiaryStore.DropTextures();
        }

        private static DateTime FirstOf(DateTime d) { return new DateTime(d.Year, d.Month, 1); }

        // 지난 날의 일기를 쓸 수 있게 작년 1월까지는 늘 갈 수 있어요. 더 오래된 기록이 있으면 그 달까지 가요
        private static DateTime EarliestMonth()
        {
            DateTime min = new DateTime(DateTime.Now.Year - 1, 1, 1);
            foreach (EmotionEntry e in EmotionRecords.Store.Entries)
                if (e.LocalTime < min) min = FirstOf(e.LocalTime);
            foreach (DiaryPage p in DiaryStore.All.pages)
            {
                DateTime d;
                if (DiaryPage.TryDay(p.day, out d) && d < min) min = FirstOf(d);
            }
            return min;
        }

        private void ChangeMonth(int delta) { GoTo(month.AddMonths(delta)); }

        private void GoTo(DateTime to)
        {
            DateTime last = FirstOf(DateTime.Now);
            if (to > last || to < EarliestMonth()) return;
            month = to;
            selected = to == last ? DateTime.Now.Date : to;
            Refresh();
        }

        // ---------- 달 고르기 ----------

        private void OpenJump()
        {
            year = month.Year;
            DrawJump();
            ShowWindow(jump);
        }

        private void DrawJump()
        {
            DateTime last = FirstOf(DateTime.Now), first = EarliestMonth();
            yearText.text = year + "년";
            lastYear.gameObject.SetActive(year > first.Year);
            nextYear.gameObject.SetActive(year < last.Year);
            lastYear.GetComponentInChildren<Text>().text = (year - 1) + "년";
            nextYear.GetComponentInChildren<Text>().text = (year + 1) + "년";
            for (int i = 0; i < 12; i++)
            {
                DateTime m = new DateTime(year, i + 1, 1);
                bool can = m >= first && m <= last;
                months[i].interactable = can;
                SetSliced(months[i].GetComponent<Image>(), m == month ? buttonSprite : disabledSprite, 2f);
                months[i].GetComponentInChildren<Text>().color = new Color(TextDark.r, TextDark.g, TextDark.b, can ? 1f : 0.35f);
            }
        }

        private void BuildJump(RectTransform canvas)
        {
            jump = MakeWindow(canvas, "어느 달로 갈까요?", 880f, () => jump.root.SetActive(false));
            yearText = MakeText("Year", jump.panel, 46, TextAnchor.MiddleCenter);
            TopRow(yearText.rectTransform, 204f, 92f, 330f);
            lastYear = YearButton(-1);
            nextYear = YearButton(1);
            for (int i = 0; i < 12; i++)
            {
                int m = i + 1;
                Button b = months[i] = MakeButton("Month_" + m, jump.panel, m + "월", disabledSprite, null, new Vector2(212f, 112f));
                b.transition = Selectable.Transition.None;
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i % 4 - 1.5f) * 224f, -322f - i / 4 * 124f));
                b.onClick.AddListener(() => { jump.root.SetActive(false); GoTo(new DateTime(year, m, 1)); });
            }
            Button now = MakeButton("Today", jump.panel, "오늘로 가기", pillSprite, null, new Vector2(400f, 104f));
            SetSliced(now.GetComponent<Image>(), pillSprite, 2f);
            FontLook.Size(now.GetComponentInChildren<Text>(), 38);
            Anchor(now.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 62f));
            now.onClick.AddListener(() => { jump.root.SetActive(false); GoTo(FirstOf(DateTime.Now)); });
        }

        private Button YearButton(int delta)
        {
            Button b = MakeButton("Year" + delta, jump.panel, " ", disabledSprite, null, new Vector2(200f, 92f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2.2f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 34);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(delta * 290f, -204f));
            b.onClick.AddListener(() => { year += delta; DrawJump(); });
            return b;
        }

        // ---------- 다시 그리기 ----------

        private void Refresh()
        {
            DrawCalendar();
            DrawDay();
            askText.text = "일기 물어보기: " + (JournalSettings.AskAfterCheckIn ? "켜짐" : "꺼짐");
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
                // 기분을 고른 기록이 먼저예요. 기분 없이 쓴 일기만 있는 날은 연필 그림이 보여요
                bool feel = e.Emotion != EmotionType.Note;
                if (!latest.TryGetValue(d, out old) || (feel == (old.Emotion != EmotionType.Note) ? e.createdUnixSeconds >= old.createdUnixSeconds : feel)) latest[d] = e;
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
                DiaryPage p = c.date <= today ? DiaryStore.PageOf(c.date) : null;
                c.mark.enabled = p != null && p.Photos > 0;
                c.mark.rectTransform.anchoredPosition = new Vector2(has ? 36f : 0f, has ? 24f : 14f);
            }
        }

        private void DrawDay()
        {
            writeText.text = DiaryStore.DraftOf(selected) != null ? "이어 쓰기" : "일기 쓰기";
            dayText.text = selected.Day + "일 " + Weekdays[(int)selected.DayOfWeek] + "요일";
            for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);

            List<EmotionEntry> entries = EmotionRecords.OfDay(selected);
            emptyText.gameObject.SetActive(entries.Count == 0);
            DiaryPage page = DiaryStore.PageOf(selected);
            emptyText.text = EmotionRecords.Store.Waiting ? "지난 기록을 잠시 열 수 없어요. 기록은 그대로 있어요.\n휴대폰을 다시 켠 뒤에 들러 주세요." : page != null ? "적은 글이 없어요." : "이 날은 기록이 없어요.";
            bookButton.SetActive(entries.Count > 0 || page != null);
            view.offsetMin = new Vector2(page != null ? 70f + SmallWidth + 40f : 70f, view.offsetMin.y);
            small.gameObject.SetActive(page != null);
            DiaryStore.KeepOnly(page);
            if (page != null) smallView.Draw(smallPage, page, selected); else DiaryPageView.Clear(smallPage);

            float y = 0f;
            foreach (EmotionEntry e in entries) y += MakeEntry(e, y, page != null);
            list.sizeDelta = new Vector2(0f, y);
            list.anchoredPosition = Vector2.zero;
        }

        // 기록 한 건을 만들고 높이를 돌려줘요
        private float MakeEntry(EmotionEntry entry, float top, bool narrow)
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

            float width = narrow ? RowWidth - SmallWidth - 40f : RowWidth, left = narrow ? 0f : 96f;       // 꾸민 쪽이 옆에 있으면 좁게
            Button erase = SmallButton(row, "지우기", 0f, () => confirm.Open("이 기록을 지울까요?",
                "고른 기분과 적은 글이 함께 사라져요.\n지우면 되돌릴 수 없어요.", "지우기", "그대로 두기", () => EmotionRecords.Remove(entry)));
            Button fix = SmallButton(row, "고치기", -170f, () => write.Fix(entry));

            bool has = !string.IsNullOrEmpty(entry.memo);
            float down = 84f;
            if (has && !string.IsNullOrEmpty(entry.ask))
            {
                Text asked = MakeText("Ask", row, 28, TextAnchor.MiddleLeft);
                asked.text = entry.ask;
                asked.color = TextSoft;
                asked.rectTransform.sizeDelta = new Vector2(width - left, 44f);
                Anchor(asked.rectTransform, new Vector2(0f, 1f), new Vector2(left, -down));
                FitText(asked, 20);
                down += 50f;
            }
            Text memo = MakeText("Memo", row, 32, TextAnchor.UpperLeft);
            memo.supportRichText = false;
            memo.text = has ? entry.memo : "적은 글이 없어요";
            if (!has) memo.color = new Color(TextDark.r, TextDark.g, TextDark.b, 0.55f);
            memo.rectTransform.sizeDelta = new Vector2(width - left, 0f);
            float h = memo.preferredHeight + 6f;
            memo.rectTransform.sizeDelta = new Vector2(width - left, h);
            Anchor(memo.rectTransform, new Vector2(0f, 1f), new Vector2(left, -down));

            float height = down + h + 28f;
            if (narrow)
            {
                Anchor(fix.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(0f, -height + 10f));
                Anchor(erase.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(172f, -height + 10f));
                height += 96f;
            }
            TopRow(row, top, height, 0f);
            return height;
        }

        private Button SmallButton(Transform row, string label, float x, UnityEngine.Events.UnityAction act)
        {
            Button b = MakeButton(label, row, label, disabledSprite, null, new Vector2(160f, 76f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2.4f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 30);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(x, -4f));
            b.onClick.AddListener(act);
            return b;
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "일기장", 1606f, Close);
            RectTransform panel = window.panel;

            Button mb = MakeButton("Month", panel, " ", disabledSprite, null, new Vector2(390f, 92f));
            SetSliced(mb.GetComponent<Image>(), disabledSprite, 2f);
            Anchor(mb.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -182f));
            mb.onClick.AddListener(OpenJump);
            monthText = mb.GetComponentInChildren<Text>();
            monthText.rectTransform.offsetMin = new Vector2(20f, 8f);
            monthText.rectTransform.offsetMax = new Vector2(-66f, 0f);
            RectTransform tip = NewRect("Down", mb.transform);
            tip.sizeDelta = new Vector2(38f, 38f);
            Anchor(tip, new Vector2(1f, 0.5f), new Vector2(-34f, 3f));
            Image ti = tip.gameObject.AddComponent<Image>();
            ti.sprite = art.downSprite;
            ti.preserveAspect = true;
            ti.raycastTarget = false;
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
            dayText.rectTransform.offsetMax = new Vector2(-690f, dayText.rectTransform.offsetMax.y);
            FitText(dayText, 26);
            Button wr = MakeButton("Write", panel, "일기 쓰기", buttonSprite, null, new Vector2(202f, 92f));
            SetSliced(wr.GetComponent<Image>(), buttonSprite, 2f);
            FontLook.Size(wr.GetComponentInChildren<Text>(), 33);
            Anchor(wr.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-480f, -926f));
            wr.onClick.AddListener(() => write.Write(selected));
            writeText = wr.GetComponentInChildren<Text>();
            Button deco = MakeButton("Decorate", panel, "꾸미기", disabledSprite, null, new Vector2(194f, 92f));
            SetSliced(deco.GetComponent<Image>(), disabledSprite, 2f);
            FontLook.Size(deco.GetComponentInChildren<Text>(), 33);
            Anchor(deco.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-276f, -926f));
            deco.onClick.AddListener(() => edit.Open(selected));
            Button b = MakeButton("Book", panel, "하루 보기", pillSprite, null, new Vector2(196f, 92f));
            SetSliced(b.GetComponent<Image>(), pillSprite, 2f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 33);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-70f, -926f));
            b.onClick.AddListener(() => book.Open(selected));
            bookButton = b.gameObject;

            // 기록 목록 (길면 위아래로 밀어서 봐요)
            view = NewRect("Entries", panel);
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

            // 꾸민 쪽을 작게. 누르면 책으로 펼쳐요
            small = NewRect("Small", panel);
            small.sizeDelta = new Vector2(SmallWidth, SmallWidth * DiaryPage.Height / DiaryPage.Width);
            Anchor(small, new Vector2(0f, 1f), new Vector2(76f, -1044f));
            RectTransform sh = NewRect("Shade", small);
            Fill(sh);
            sh.offsetMin = new Vector2(-14f, -20f);
            sh.offsetMax = new Vector2(14f, 10f);
            Image shade = sh.gameObject.AddComponent<Image>();
            shade.sprite = art.shadow;
            shade.color = new Color(0.24f, 0.15f, 0.07f, 0.4f);
            shade.raycastTarget = false;
            smallPage = NewRect("Page", small);
            smallPage.sizeDelta = new Vector2(DiaryPage.Width, DiaryPage.Height);
            Anchor(smallPage, new Vector2(0f, 1f), Vector2.zero);
            smallPage.localScale = Vector3.one * (SmallWidth / DiaryPage.Width);
            smallPage.gameObject.AddComponent<RectMask2D>();
            RectTransform press = NewRect("Press", small);
            Fill(press);
            press.gameObject.AddComponent<Image>().color = Color.clear;
            Button open = press.gameObject.AddComponent<Button>();
            open.transition = Selectable.Transition.None;
            open.onClick.AddListener(() => book.Open(selected));
            smallView = new DiaryPageView(art, MakeText);

            emptyText = MakeText("Empty", view, 34, TextAnchor.MiddleCenter);
            emptyText.text = "이 날은 기록이 없어요.";
            Fill(emptyText.rectTransform);

            Button ask = MakeButton("Ask", panel, " ", disabledSprite, null, new Vector2(420f, 84f));
            SetSliced(ask.GetComponent<Image>(), disabledSprite, 2.2f);
            Anchor(ask.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(70f, 60f));
            askText = ask.GetComponentInChildren<Text>();
            FontLook.Size(askText, 32);
            askText.rectTransform.offsetMin = new Vector2(20f, 8f);
            askText.rectTransform.offsetMax = new Vector2(-20f, 0f);
            FitText(askText, 22);
            Button talk = MakeButton("Help", panel, "도움받을 곳", disabledSprite, null, new Vector2(222f, 84f));
            SetSliced(talk.GetComponent<Image>(), disabledSprite, 2.2f);
            Anchor(talk.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-70f, 60f));
            FontLook.Size(talk.GetComponentInChildren<Text>(), 31);
            Button old = MakeButton("Past", panel, "지난 오늘", buttonSprite, null, new Vector2(214f, 84f));
            SetSliced(old.GetComponent<Image>(), buttonSprite, 2.2f);
            Anchor(old.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-304f, 60f));
            FontLook.Size(old.GetComponentInChildren<Text>(), 32);
            old.onClick.AddListener(() => past.Open());
            Button seek = MakeButton("Find", panel, "찾기", pillSprite, null, new Vector2(160f, 84f));
            SetSliced(seek.GetComponent<Image>(), pillSprite, 2.3f);
            Anchor(seek.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(56f, -88f));
            FontLook.Size(seek.GetComponentInChildren<Text>(), 34);
            seek.onClick.AddListener(() => find.Open());
            talk.onClick.AddListener(() => help.Open());
            BuildJump(canvas);
            ask.onClick.AddListener(() => { JournalSettings.AskAfterCheckIn = !JournalSettings.AskAfterCheckIn; Refresh(); });
        }

        private GameObject MonthButton(string label, int delta)
        {
            Button b = MakeButton("Month" + delta, window.panel, label, disabledSprite, null, new Vector2(130f, 84f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2.2f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 34);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(delta * 278f, -186f));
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
            RectTransform mark = NewRect("Photo", c.button.transform);
            mark.anchorMin = mark.anchorMax = new Vector2(0.5f, 0.5f);
            mark.sizeDelta = new Vector2(40f, 40f);
            c.mark = mark.gameObject.AddComponent<Image>();
            c.mark.sprite = art.photoMark;
            c.mark.preserveAspect = true;
            c.mark.raycastTarget = false;
            cells.Add(c);
        }
    }
}
