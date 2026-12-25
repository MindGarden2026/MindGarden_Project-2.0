using UnityEngine;

namespace MindGarden
{
    // 진행 상황(밭·식물·햇살 등)을 어디서나 같이 쓰는 창구예요.
    //  - ProgressStore.Data 를 고친 뒤 ProgressStore.Save() 를 부르면 기기에 저장돼요.
    //  - 감정 기록은 여기 들어가지 않아요 (따로 암호화해서 저장).
    public static class ProgressStore
    {
        private static IProgressRepository repo;
        private static ProgressData data;

        // 에디터에서 Play를 다시 눌러도 이전 값이 남지 않게 비워요
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            repo = null;
            data = null;
        }

        public static ProgressData Data
        {
            get
            {
                if (data == null)
                {
                    if (repo == null) repo = new LocalProgressRepository();
                    data = repo.Load();
                }
                return data;
            }
        }

        public static void Save()
        {
            ProgressData d = Data;
            d.lastSeenUnixSeconds = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            repo.Save(d);
        }
    }
}
