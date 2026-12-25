using System;
using UnityEngine;

namespace MindGarden
{
    // 기분 기록을 어디서나 같이 쓰는 창구예요.
    //  - 기록은 암호화해서 이 기기에만 저장해요. 진행 상황(ProgressStore)과 섞지 않아요.
    //  - 기록할 때마다 Recorded로 알려요 (일기장·위로 카드·몽이 대사가 쓸 거예요).
    public static class EmotionRecords
    {
        public static event Action<EmotionEntry> Recorded;

        private static IEmotionStore store;

        // 에디터에서 Play를 다시 눌러도 이전 값이 남지 않게 비워요
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            store = null;
            Recorded = null;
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
            if (Recorded != null) Recorded(entry);
        }
    }
}
