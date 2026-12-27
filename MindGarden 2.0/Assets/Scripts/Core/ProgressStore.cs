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
            Saved = null;
            frozen = false;
            testing = -1;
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
            if (frozen) return;
            ProgressData d = Data;
            d.lastSeenUnixSeconds = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            repo.Save(d);
            if (Saved != null) Saved();
        }

        /// <summary>기기에 저장할 때마다 (서버 저장이 알아차리게)</summary>
        public static event System.Action Saved;

        /// <summary>정원을 통째로 바꿔요. 바꾸기 전 정원은 progress.json.before로 남겨 둬요. 부른 뒤에는 게임을 다시 시작해야 해요.</summary>
        public static void Replace(ProgressData other)
        {
            Save();
            string file = System.IO.Path.Combine(Application.persistentDataPath, "progress.json");
            if (System.IO.File.Exists(file)) System.IO.File.Copy(file, file + ".before", true);
            repo.Save(other);
            frozen = true;          // 꺼지면서 지금 정원을 다시 저장하지 않게
        }

        private static bool frozen;
        private static int testing = -1;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private static string FilePath { get { return System.IO.Path.Combine(Application.persistentDataPath, "progress.json"); } }
        private static string KeepPath { get { return FilePath + ".keep"; } }

        /// <summary>시험용: 원래 정원을 치워 두고 새 정원으로 시험하는 중인지</summary>
        public static bool IsTesting
        {
            get
            {
                if (testing < 0) testing = System.IO.File.Exists(KeepPath) ? 1 : 0;
                return testing == 1;
            }
        }

        /// <summary>시험용: 원래 정원을 치워 두거나(다음에 켜면 처음부터 시작) 되돌려 놓아요. 끝나면 게임을 꺼 주세요.</summary>
        public static void SwapTestGarden()
        {
            bool back = IsTesting;
            if (!back)
            {
                Save();
                if (!System.IO.File.Exists(FilePath)) return;
                System.IO.File.Copy(FilePath, KeepPath, false);
            }
            frozen = true;          // 꺼지면서 지금 정원을 다시 저장하지 않게
            System.IO.File.Delete(FilePath);
            System.IO.File.Delete(FilePath + ".bak");
            if (back) System.IO.File.Move(KeepPath, FilePath);
        }
#else
        public static bool IsTesting { get { return false; } }
#endif
    }
}
