using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

namespace MindGarden
{
    // 구글 계정을 연결했을 때 정원을 서버에 저장해요 (saves/{내 번호})
    //  - 바뀐 것이 있으면 3분에 한 번쯤, 그리고 게임을 내려놓을 때 저장해요. 인터넷이 끊겨도 게임은 그대로 되고 나중에 다시 저장해요.
    //  - 저장할 때마다 차례 번호(rev)가 1씩 커져요. 내가 아는 번호와 다르면 다른 휴대폰에서 저장한 것이라, 덮어쓰지 않고 어느 정원을 쓸지 물어봐요.
    public class CloudSave : MonoBehaviour
    {
        public class Remote
        {
            public CloudGarden garden;
            public long rev;
            public bool tooNew;         // 더 새로운 앱에서 저장했거나 깨져서 읽을 수 없어요
        }

        public enum State { Off, Checking, Ready, Conflict }

        [Tooltip("바뀐 뒤 이만큼(초) 지나면 저장해요")]
        [SerializeField] private float delay = 180f;

        private const string UidKey = "cloud_uid", RevKey = "cloud_rev", DeviceKey = "cloud_device", TimeKey = "cloud_time";
        private const int TimeoutMs = 20000;
        private const float FirstRetry = 60f, LongestRetry = 900f;

        public State Now { get; private set; }
        /// <summary>다른 휴대폰에서 저장한 정원을 찾았을 때</summary>
        public event Action<Remote> ConflictFound;
        public event Action Changed;

        private bool dirty, busy;
        private float wait, retry = FirstRetry;

        /// <summary>계정에 연결해 정원을 저장하기로 했는지 (로그인 전에도 알 수 있어요)</summary>
        public static bool On { get { return PlayerPrefs.GetString(UidKey, "").Length > 0; } }

        /// <summary>마지막으로 저장한 때. 아직이면 빈 글자</summary>
        public static string LastSaved
        {
            get
            {
                long at;
                return long.TryParse(PlayerPrefs.GetString(TimeKey, ""), out at) && at > 0 ? DateTimeOffset.FromUnixTimeSeconds(at).ToLocalTime().ToString("M월 d일 HH:mm") : "";
            }
        }

        private static string Device
        {
            get
            {
                string id = PlayerPrefs.GetString(DeviceKey, "");
                if (id.Length == 0)
                {
                    id = Guid.NewGuid().ToString("N").Substring(0, 16);
                    PlayerPrefs.SetString(DeviceKey, id);
                }
                return id;
            }
        }

        private static DocumentReference Doc(string uid) { return FirebaseFirestore.DefaultInstance.Collection("saves").Document(uid); }

        private void OnEnable() { ProgressStore.Saved += Mark; }
        private void OnDisable() { ProgressStore.Saved -= Mark; }

        private void Start()
        {
            ReadNote();
            if (On && !ProgressStore.IsTesting) Check();
        }

        private void Mark()
        {
            if (dirty) return;
            dirty = true;
            wait = Mathf.Max(wait, delay);
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused || Now != State.Ready) return;
            dirty = true;
            Send();
        }

        private void Update()
        {
            if (!On || busy || ProgressStore.IsTesting || ServerSession.Closing) return;
            wait -= Time.unscaledDeltaTime;
            if (wait > 0f) return;
            if (Now == State.Off) Check();                      // 처음에 인터넷이 안 됐으면 다시 해 봐요
            else if (Now == State.Ready && dirty) Send();
        }

        private void Set(State s)
        {
            Now = s;
            if (Changed != null) Changed();
        }

        private void Later()
        {
            wait = retry;
            retry = Mathf.Min(LongestRetry, retry * 2f);
        }

        // ---------- 확인하기 ----------

        // 켤 때 한 번: 그 사이 다른 휴대폰에서 저장했는지 봐요
        private async void Check()
        {
            busy = true;
            Set(State.Checking);
            Remote found = null;
            State next = State.Off;
            try
            {
                string uid = await ServerSession.SignInAsync();
                if (uid != null && uid == PlayerPrefs.GetString(UidKey, "") && AccountService.Linked)
                {
                    DocumentSnapshot d = await Answer(Doc(uid).GetSnapshotAsync(Source.Server));
                    found = Read(d);
                    if (found == null || !found.tooNew && Mine(d)) { Remember(uid, found != null ? found.rev : 0); found = null; next = State.Ready; }
                    else next = State.Conflict;
                }
                else if (uid != null) Debug.LogWarning("[저장] 연결했던 계정과 지금 로그인이 달라요. 설정에서 다시 연결해 주세요.");
            }
            catch (Exception e) { Debug.LogWarning("[저장] 서버의 정원을 확인하지 못했어요. 나중에 다시 해요: " + e.Message); }
            busy = false;
            if (this == null) return;
            if (next == State.Off) Later(); else { retry = FirstRetry; wait = 5f; }
            Set(next);
            if (next == State.Conflict && ConflictFound != null) ConflictFound(found);
        }

        // 이 휴대폰이 마지막으로 저장한 것이거나, 내가 아는 차례 번호와 같으면 이어서 저장해도 돼요
        private static bool Mine(DocumentSnapshot d)
        {
            string device;
            long rev;
            return d.TryGetValue("rev", out rev) && rev == Known || Known >= 0 && d.TryGetValue("device", out device) && device == Device;
        }

        // 모르면 -1 (어느 정원을 쓸지 아직 고르지 않았어요)
        private static long Known
        {
            get { long r; return long.TryParse(PlayerPrefs.GetString(RevKey, "-1"), out r) ? r : -1; }
        }

        private static void Remember(string uid, long rev)
        {
            PlayerPrefs.SetString(UidKey, uid);
            PlayerPrefs.SetString(RevKey, rev.ToString());
            PlayerPrefs.Save();
        }

        // 불러온 정원의 차례 번호를 파일에도 적어 둬요.
        // 불러온 뒤 바로 게임을 다시 켜서, PlayerPrefs가 아직 적히지 않았으면 같은 것을 또 물어보게 돼요.
        private static string NotePath { get { return Path.Combine(Application.persistentDataPath, "cloud_loaded.txt"); } }

        private static void WriteNote(string uid, long rev)
        {
            try { File.WriteAllText(NotePath, uid + "\n" + rev); }
            catch (Exception e) { Debug.LogWarning("[저장] 불러온 표시를 남기지 못했어요: " + e.Message); }
        }

        private static void ReadNote()
        {
            try
            {
                if (!File.Exists(NotePath)) return;
                string[] lines = File.ReadAllText(NotePath).Split('\n');
                long rev;
                if (lines.Length == 2 && lines[0].Length > 0 && long.TryParse(lines[1], out rev)) Remember(lines[0], rev);
                File.Delete(NotePath);
            }
            catch (Exception e) { Debug.LogWarning("[저장] 불러온 표시를 읽지 못했어요: " + e.Message); }
        }

        private static Remote Read(DocumentSnapshot d)
        {
            if (!d.Exists) return null;
            Remote r = new Remote();
            long version;
            string json;
            d.TryGetValue("rev", out r.rev);
            if (d.TryGetValue("version", out version) && version > CloudGarden.CurrentVersion) { r.tooNew = true; return r; }
            if (d.TryGetValue("garden", out json)) r.garden = JsonUtility.FromJson<CloudGarden>(json);
            r.tooNew = r.garden == null || r.garden.progress == null;
            return r;
        }

        /// <summary>서버에 저장된 내 정원. 없으면 null, 인터넷이 안 되면 예외</summary>
        public async Task<Remote> FetchAsync()
        {
            string uid = await ServerSession.SignInAsync();
            if (uid == null) throw new Exception("로그인하지 못했어요");
            Remember(uid, -1);          // 고르기 전에 게임이 꺼지면 다음에 다시 물어봐요
            return Read(await Answer(Doc(uid).GetSnapshotAsync(Source.Server)));
        }

        // ---------- 저장하기 ----------

        /// <summary>이 휴대폰의 정원을 쓰기로 했어요. over: 지금 서버에 있는 차례 번호 (없으면 0)</summary>
        public async Task<bool> UseThisAsync(long over)
        {
            for (int i = 0; i < 200 && busy; i++) await Task.Delay(100);       // 확인하던 것이 끝난 뒤에 정해요
            Remember(ServerSession.Uid, over);
            Set(State.Ready);
            return await SaveNowAsync();
        }

        /// <summary>바로 저장해요. 되면 true</summary>
        public async Task<bool> SaveNowAsync()
        {
            for (int i = 0; i < 100 && busy; i++) await Task.Delay(100);
            if (busy || Now != State.Ready) return false;
            return await SendAsync();
        }

        private async void Send() { if (!busy) await SendAsync(); }

        private async Task<bool> SendAsync()
        {
            busy = true;
            dirty = false;
            bool ok = false;
            Remote other = null;
            try
            {
                string uid = await ServerSession.SignInAsync();
                if (uid != null && uid == PlayerPrefs.GetString(UidKey, ""))
                {
                    string json = JsonUtility.ToJson(CloudGarden.Now());
                    long known = Known, wrote = 0;
                    string device = Device;
                    DocumentReference doc = Doc(uid);
                    DocumentSnapshot d = await Answer(doc.GetSnapshotAsync(Source.Server));
                    long rev = 0;
                    string from = "";
                    if (d.Exists) { d.TryGetValue("rev", out rev); d.TryGetValue("device", out from); }
                    if (d.Exists && rev != known && from != device) other = Read(d);
                    else
                    {
                        // 그 사이 다른 휴대폰이 저장했으면 차례 번호가 맞지 않아 보안 규칙이 막아 줘요
                        await Answer(doc.SetAsync(new Dictionary<string, object>
                        {
                            { "version", CloudGarden.CurrentVersion },
                            { "rev", rev + 1 },
                            { "device", device },
                            { "garden", json },
                            { "updatedAt", FieldValue.ServerTimestamp },
                        }));
                        wrote = rev + 1;
                    }
                    ok = wrote > 0;
                    if (ok)
                    {
                        PlayerPrefs.SetString(TimeKey, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString());
                        Remember(uid, wrote);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[저장] 정원을 저장하지 못했어요. 나중에 다시 해요: " + e.Message); }
            busy = false;
            if (this == null) return ok;
            if (ok) { retry = FirstRetry; wait = delay; }
            else { dirty = true; Later(); }
            Set(other != null ? State.Conflict : Now);
            if (other != null && ConflictFound != null) ConflictFound(other);
            return ok;
        }

        // ---------- 불러오기·끝내기 ----------

        /// <summary>서버의 정원으로 바꾸고 게임을 다시 시작해요. 친구 기능을 쓰던 계정이면 닉네임과 친구 코드도 되찾아요.</summary>
        public async Task UseRemoteAsync(Remote remote)
        {
            ServerSession.Closing = true;           // 다시 켤 때까지 지금 정원을 올리지 않게
            string uid = ServerSession.Uid;
            try
            {
                DocumentSnapshot me = await Answer(FirebaseFirestore.DefaultInstance.Collection("users").Document(uid).GetSnapshotAsync(Source.Server));
                string code;
                long adj, animal;
                bool closed;
                if (me.Exists && me.TryGetValue("friendCode", out code) && PlayerProfile.SetFriendCode(code))
                {
                    if (me.TryGetValue("adj", out adj) && me.TryGetValue("animal", out animal)) PlayerProfile.SetNickname((int)adj, (int)animal);
                    if (me.TryGetValue("visitClosed", out closed)) PlayerProfile.VisitClosed = closed;
                    if (me.TryGetValue("guestbookClosed", out closed)) GuestbookSettings.Closed = closed;
                    GardenPublisher.Forget();
                    ServerConfig.UseServer = true;
                }
            }
            catch (Exception e)
            {
                ServerSession.Closing = false;
                throw new Exception("친구 정보를 확인하지 못했어요: " + e.Message);
            }
            remote.garden.Apply();
            Remember(uid, remote.rev);
            WriteNote(uid, remote.rev);
            GoogleSignIn.RestartGame();
        }

        /// <summary>서버에 저장한 정원을 지우고 저장을 멈춰요</summary>
        public async Task<bool> StopAsync()
        {
            for (int i = 0; i < 100 && busy; i++) await Task.Delay(100);
            if (busy) return false;
            busy = true;
            bool ok = false;
            try
            {
                await Answer(Doc(ServerSession.Uid).DeleteAsync());
                ok = true;
            }
            catch (Exception e) { Debug.LogWarning("[저장] 서버의 정원을 지우지 못했어요: " + e.Message); }
            busy = false;
            if (ok) Forget();
            return ok;
        }

        /// <summary>연결한 기억을 지워요</summary>
        public void Forget()
        {
            foreach (string k in new[] { UidKey, RevKey, TimeKey }) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            Set(State.Off);
        }

        private static async Task<T> Answer<T>(Task<T> task)
        {
            await Answer((Task)task);
            return task.Result;
        }

        private static async Task Answer(Task task)
        {
            if (await Task.WhenAny(task, Task.Delay(TimeoutMs)) != task) throw new TimeoutException("서버의 답이 없어요");
            await task;
        }
    }
}
