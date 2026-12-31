using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 지난 오늘: 한 달 전, 반년 전, 일 년 전 오늘의 일기를 골라 펼쳐요.
    //  - 저절로 뜨거나 알리지 않아요. 펼치기 전에는 기분과 글을 보여 주지 않고 날짜와 그날의 정원만 보여요.
    //  - [다른 날 하나 펼치기]는 힘들었던 날(우울, 불안, 화남, 외로움을 골랐거나 힘든 말을 적은 날)을 빼고 골라요.
    public class DiaryPastUI : GardenUIBase
    {
        [SerializeField] private DiaryBookUI book;
        [SerializeField] private SeedPickerUI messages;

        private static readonly int[] Months = { 1, 6, 12 };
        private static readonly string[] Names = { "한 달 전", "반년 전", "일 년 전" };

        private Window window;
        private RectTransform list;
        private Text empty;
        private DateTime lastDay;

        protected override int SortingOrder { get { return 16; } }

        public void Open()
        {
            Draw();
            ShowWindow(window);
        }

        public void Shut() { window.root.SetActive(false); }

        private static bool Has(DateTime day) { return DiaryStore.PageOf(day) != null || EmotionRecords.OfDay(day).Count > 0; }

        private void Draw()
        {
            for (int i = list.childCount - 1; i >= 0; i--) { list.GetChild(i).gameObject.SetActive(false); Destroy(list.GetChild(i).gameObject); }
            float y = 0f;
            for (int i = 0; i < Months.Length; i++)
            {
                DateTime day = DateTime.Now.Date.AddMonths(-Months[i]);     // 31일처럼 그 달에 없는 날이면 마지막 날이 돼요
                if (!Has(day)) continue;
                Card(Names[i], day, y);
                y += 236f;
            }
            empty.text = y > 0f ? "" : "아직 지난 오늘의 일기가 없어요.\n오늘 쓴 일기는 한 달 뒤에 여기에서 만날 수 있어요.";
        }

        private void Card(string name, DateTime day, float y)
        {
            RectTransform card = NewRect("Card", list);
            TopRow(card, y, 220f, 0f);
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            string garden = DiaryStore.LineOf(day);
            Text head = MakeText("Name", card, 42, TextAnchor.MiddleLeft), date = MakeText("Date", card, 31, TextAnchor.MiddleLeft), line = MakeText("Line", card, 31, TextAnchor.MiddleLeft);
            head.text = name;
            date.text = day.Year + "년 " + day.Month + "월 " + day.Day + "일 " + "일월화수목금토"[(int)day.DayOfWeek] + "요일";
            line.text = garden;
            float top = garden.Length > 0 ? 28f : 50f;
            foreach (Text t in new[] { head, date, line })
            {
                TopRow(t.rectTransform, t == head ? top : t == date ? top + 62f : top + 108f, t == head ? 60f : 46f, 0f);
                t.rectTransform.offsetMin = new Vector2(40f, t.rectTransform.offsetMin.y);
                t.rectTransform.offsetMax = new Vector2(-276f, t.rectTransform.offsetMax.y);
                FitText(t, 21);
                if (t != head) t.color = TextSoft;
            }
            Button b = MakeButton("Show", card, "펼쳐 보기", buttonSprite, null, new Vector2(224f, 104f));
            SetSliced(b.GetComponent<Image>(), buttonSprite, 2.1f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 35);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-28f, 3f));
            b.onClick.AddListener(() => book.Open(day));
        }

        // ---------- 다른 날 하나 ----------

        private void Another()
        {
            HashSet<DateTime> days = new HashSet<DateTime>(), hard = new HashSet<DateTime>();
            foreach (EmotionEntry e in EmotionRecords.Store.Entries)
            {
                DateTime d = e.LocalTime.Date;
                if (!string.IsNullOrEmpty(e.memo)) days.Add(d);
                EmotionType m = e.Emotion;
                if (m == EmotionType.Sad || m == EmotionType.Anxious || m == EmotionType.Angry || m == EmotionType.Lonely || HeavyWords.In(e.memo)) hard.Add(d);
            }
            foreach (DiaryPage p in DiaryStore.All.pages)
            {
                DateTime d;
                if (!DiaryPage.TryDay(p.day, out d)) continue;
                days.Add(d);
                if (p.items.Exists(i => i.kind == DiaryItem.Words && HeavyWords.In(i.text))) hard.Add(d);
            }
            days.ExceptWith(hard);
            days.Remove(DateTime.Now.Date);
            if (days.Count > 1) days.Remove(lastDay);       // 방금 본 날이 또 나오지 않게
            if (days.Count == 0) { messages.Toast("아직 펼쳐 볼 지난 일기가 없어요."); return; }
            List<DateTime> pick = new List<DateTime>(days);
            lastDay = pick[UnityEngine.Random.Range(0, pick.Count)];
            book.Open(lastDay);
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "지난 오늘", 1180f, Shut);
            Text sub = MakeText("Note", window.panel, 32, TextAnchor.MiddleCenter);
            sub.text = "보고 싶은 날만 펼쳐 보세요.";
            sub.color = TextSoft;
            TopRow(sub.rectTransform, PanelTop + 84f, 50f, 60f);
            list = NewRect("List", window.panel);
            TopRow(list, 252f, 700f, 62f);
            empty = MakeText("Empty", window.panel, 36, TextAnchor.MiddleCenter);
            TopRow(empty.rectTransform, 252f, 660f, 70f);
            Button b = MakeButton("Another", window.panel, "다른 날 하나 펼치기", pillSprite, null, new Vector2(520f, 110f));
            SetSliced(b.GetComponent<Image>(), pillSprite, 2f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 37);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 60f));
            b.onClick.AddListener(Another);
        }
    }
}
