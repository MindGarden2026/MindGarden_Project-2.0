using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 기분 기록을 어디서나 같이 쓰는 창구예요.
    //  - 기록은 암호화해서 이 기기에만 저장해요. 진행 상황(ProgressStore)과 섞지 않아요.
    //  - 기록할 때마다 Recorded로 알려요 (일기장·위로 카드·몽이 대사가 쓸 거예요).
    public static class EmotionRecords
    {
        public static event Action<EmotionEntry> Recorded;
        /// <summary>기록이 늘거나, 고쳐지거나, 지워졌을 때</summary>
        public static event Action Changed;

        private static IEmotionStore store;

        // 에디터에서 Play를 다시 눌러도 이전 값이 남지 않게 비워요
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            store = null;
            Recorded = null;
            Changed = null;
        }

        public static IEmotionStore Store
        {
            get
            {
                if (store == null)
                {
                    EncryptedEmotionStore s = new EncryptedEmotionStore();
                    s.Load();
                    store = s;
                }
                return store;
            }
        }

        /// <summary>오늘 마지막으로 고른 기분. 없으면 null.</summary>
        public static EmotionEntry Today { get { return Store.GetLatestToday(); } }

        public static void Record(EmotionType type, string memo = "")
        {
            EmotionEntry entry = EmotionEntry.Create(type, 2, memo);
            Store.Add(entry);
            if (Changed != null) Changed();
            if (Recorded != null) Recorded(entry);
        }

        public static void UpdateMemo(EmotionEntry entry, string memo)
        {
            Store.UpdateMemo(entry, memo);
            if (Changed != null) Changed();
        }

        /// <summary>일기를 써요. 지난 날도 돼요. 기분을 고르지 않았으면 type은 Note예요. (Recorded는 부르지 않아요: 몽이가 말을 걸거나 음악을 묻지 않게)</summary>
        public static EmotionEntry Write(DateTime day, EmotionType type, string memo, string ask)
        {
            EmotionEntry entry = EmotionEntry.Create(type, 2, memo);
            entry.ask = ask ?? "";
            DateTime now = DateTime.Now;
            if (day.Date != now.Date) entry.createdUnixSeconds = new DateTimeOffset(DateTime.SpecifyKind(day.Date + now.TimeOfDay, DateTimeKind.Local)).ToUnixTimeSeconds();
            Store.Add(entry);
            if (Changed != null) Changed();
            return entry;
        }

        public static void Rewrite(EmotionEntry entry, EmotionType type, string memo, string ask)
        {
            Store.Rewrite(entry, type, memo, ask);
            if (Changed != null) Changed();
        }

        public static void Remove(EmotionEntry entry)
        {
            if (Store.Remove(entry) && Changed != null) Changed();
        }

        /// <summary>백업에서 불러온 기록을 더해요. 새로 더한 개수를 돌려줘요</summary>
        public static int Merge(IReadOnlyList<EmotionEntry> entries)
        {
            int added = Store.MergeFrom(entries);
            if (Changed != null) Changed();
            return added;
        }

        /// <summary>모든 기록을 지워요. 되돌릴 수 없으니 먼저 꼭 물어봐 주세요.</summary>
        public static void Clear()
        {
            Store.Clear();
            DiaryStore.Clear();         // 꾸민 쪽과 붙인 사진도 함께 지워요
            if (Changed != null) Changed();
        }

        /// <summary>그날의 기록 (이른 것이 앞)</summary>
        public static List<EmotionEntry> OfDay(DateTime day)
        {
            List<EmotionEntry> list = new List<EmotionEntry>();
            foreach (EmotionEntry e in Store.Entries) if (e.LocalTime.Date == day.Date) list.Add(e);
            list.Sort((a, b) => a.createdUnixSeconds.CompareTo(b.createdUnixSeconds));
            return list;
        }

        /// <summary>EmotionType 순서로 담긴 그림 중 이 기분의 그림</summary>
        public static Sprite IconOf(Sprite[] icons, EmotionType type)
        {
            int i = (int)type;
            return i >= 0 && i < icons.Length ? icons[i] : null;
        }
    }
}
