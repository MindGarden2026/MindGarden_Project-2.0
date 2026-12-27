using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

namespace MindGarden
{
    // 내 공개 정보를 서버에 올려요 (친구 기능을 켰을 때만)
    //  - 옷차림, 가구, 집, 나무, 반려동물, 닉네임, 방문 설정이 바뀌면 잠깐 기다렸다가 한 번에 올려요.
    //  - 지난번에 올린 것과 같으면 올리지 않아요 (서버 사용량을 아껴요).
    //  - 실패하면 조금씩 더 기다렸다가 다시 해요. 게임은 멈추지 않아요.
    // 저장 위치
    //   users/{내 번호}   : 닉네임 단어 번호, 친구 코드, 옷차림, 방문과 방명록을 받는지
    //   gardens/{내 번호} : 정원 모습. 친구로 맺어진 사람만 읽을 수 있어요
    public class GardenPublisher : MonoBehaviour
    {
        [SerializeField] private ShopKeeper keeper;
        [SerializeField] private GardenHouse house;
        [SerializeField] private GardenTrees trees;
        [SerializeField] private PetKeeper pets;
        [Tooltip("바뀐 뒤 이만큼(초) 더 바뀌지 않으면 올려요")]
        [SerializeField] private float delay = 5f;

        private const string SentKey = "server_sent";
        private const float FirstRetry = 20f, LongestRetry = 600f;

        private static bool busy;
        private bool dirty;

        /// <summary>지금 올리는 중인지 (서버 정보를 지우기 전에 기다려요)</summary>
        public static bool Busy { get { return busy; } }
        private float wait, retry = FirstRetry;

        /// <summary>마지막으로 올린 결과 (시험용 표시)</summary>
        public static string Last { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Last = ""; busy = false; }

        /// <summary>서버 정보를 지웠을 때: 다음에 켜면 처음부터 다시 올려요</summary>
        public static void Forget()
        {
            PlayerPrefs.DeleteKey(SentKey);
            Last = "";
        }

        private void Start()
        {
            keeper.Shop.Changed += Mark;
            house.Changed += Mark;
            trees.Changed += Mark;
            pets.Adopted += OnAdopted;
            PlayerProfile.Changed += Mark;
            GuestbookSettings.Changed += Mark;
            ServerConfig.Changed += OnSwitch;
            Mark();
        }

        private void OnDestroy()
        {
            if (keeper != null) keeper.Shop.Changed -= Mark;
            if (house != null) house.Changed -= Mark;
            if (trees != null) trees.Changed -= Mark;
            if (pets != null) pets.Adopted -= OnAdopted;
            PlayerProfile.Changed -= Mark;
            GuestbookSettings.Changed -= Mark;
            ServerConfig.Changed -= OnSwitch;
        }

        private void OnAdopted(Pet p) { Mark(); }

        private void Mark()
        {
            dirty = true;
            wait = Mathf.Max(wait, delay);
        }

        private void OnSwitch()
        {
            dirty = true;
            wait = 0.5f;
            retry = FirstRetry;
        }

        private void Update()
        {
            if (!dirty || busy || !ServerConfig.UseServer || ServerSession.Closing || ProgressStore.IsTesting) return;       // 시험용 새 정원은 올리지 않아요
            wait -= Time.unscaledDeltaTime;
            if (wait <= 0f) Send();
        }

        private async void Send()
        {
            busy = true;
            dirty = false;
            bool done = false;
            try { done = await SendAsync(); }
            catch (Exception e)
            {
                Last = "failed";
                Debug.LogWarning("[서버] 공개 정보를 올리지 못했어요. 나중에 다시 시도해요: " + e.Message);
            }
            busy = false;
            if (this == null) return;       // 그 사이 게임이 꺼졌어요
            if (done) { retry = FirstRetry; return; }
            dirty = true;
            wait = retry;
            retry = Mathf.Min(LongestRetry, retry * 2f);
        }

        // 지난번과 같은 내용인지 알아보는 짧은 표시
        private static string Fingerprint(string text)
        {
            ulong h = 14695981039346656037UL;
            unchecked { foreach (char c in text) h = (h ^ c) * 1099511628211UL; }
            return h.ToString("x");
        }

        private async Task<bool> SendAsync()
        {
            string uid = await ServerSession.EnsureReadyAsync();
            if (uid == null || this == null) return false;
            string code = await FriendCodeService.EnsureClaimedAsync(uid);
            if (code == null || this == null) return false;

            PublicGardenData d = PublicGardenBuilder.Build(keeper.Shop, house, trees);
            string look = JsonUtility.ToJson(d.look), garden = JsonUtility.ToJson(d);
            int adj = PlayerProfile.AdjIndex, animal = PlayerProfile.AnimalIndex;
            string all = uid + code + adj + "," + animal + PlayerProfile.VisitClosed + GuestbookSettings.Closed + garden;
            string mark = Fingerprint(all);
            if (PlayerPrefs.GetString(SentKey, "") == mark) { Last = "same"; return true; }

            FirebaseFirestore db = FirebaseFirestore.DefaultInstance;
            WriteBatch batch = db.StartBatch();
            batch.Set(db.Collection("users").Document(uid), new Dictionary<string, object>
            {
                { "version", PublicGardenData.CurrentVersion },
                { "adj", adj },
                { "animal", animal },
                { "friendCode", code },
                { "look", look },
                { "visitClosed", PlayerProfile.VisitClosed },
                { "guestbookClosed", GuestbookSettings.Closed },
                { "updatedAt", FieldValue.ServerTimestamp },
            });
            batch.Set(db.Collection("gardens").Document(uid), new Dictionary<string, object>
            {
                { "garden", garden },
                { "updatedAt", FieldValue.ServerTimestamp },
            });
            Task commit = batch.CommitAsync();
            if (await Task.WhenAny(commit, Task.Delay(20000)) != commit) { Last = "no answer"; return false; }
            await commit;       // 규칙이 막았으면 여기서 알 수 있어요
            PlayerPrefs.SetString(SentKey, mark);
            Last = "sent";
            return true;
        }
    }
}
