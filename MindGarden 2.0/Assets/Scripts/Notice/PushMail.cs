using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Auth;
using Firebase.Firestore;
using UnityEngine;
using UnityEngine.Networking;

namespace MindGarden
{
    // 친구의 인사와 선물을 휴대폰 알림으로
    //  - 받는 쪽: [설정 > 알림]에서 켜면 이 휴대폰의 알림 주소를 서버의 pushTokens/{번호}에 적어요. 본인만 읽을 수 있어요.
    //  - 남기는 쪽: 인사나 선물을 넣은 뒤 중계 서버(server/push/worker.js)에 "이 친구에게 남겼어요" 하고 알려요.
    //    중계 서버는 정말 남겼는지 확인한 다음 알림을 보내요. 받는 친구가 알림을 켰는지는 알려 주지 않아요.
    //  - 알림에는 누가, 무엇을 남겼는지 적지 않아요. 밤과 [쉬어 가기]는 받는 휴대폰에서 지켜요 (MgPushService.java).
    //  - GardenNotices와 같은 오브젝트에 있어야 해요 (안드로이드가 "GardenNotices"라는 이름으로 불러요).
    public class PushMail : MonoBehaviour
    {
        [SerializeField] private GardenNotices notices;

        private const string Relay = "https://mindgarden-push.mindgarden2026.workers.dev";
        private const string Self = "GardenNotices", SentKey = "push_sent", UidKey = "push_uid", DayKey = "push_day";
        private const int RenewDays = 7;

        private bool asked;         // 이번에 주소를 이미 물어봤는지
        private float syncIn = 4f;

        private void OnEnable()
        {
            notices.Changed += Soon;
            ServerConfig.Changed += Soon;
            RestMode.Changed += Soon;
        }

        private void OnDisable()
        {
            notices.Changed -= Soon;
            ServerConfig.Changed -= Soon;
            RestMode.Changed -= Soon;
        }

        private void Soon() { syncIn = 0.5f; }

        private void Update()
        {
            if (syncIn < 0f) return;
            syncIn -= Time.unscaledDeltaTime;
            if (syncIn < 0f) Sync();
        }

        // ---------- 받는 쪽 ----------

        private void Sync()
        {
            bool want = GardenNotices.FriendOn && ServerConfig.UseServer;
            Call("setOn", want && !RestMode.On);
            if (!want)
            {
                if (PlayerPrefs.HasKey(SentKey)) Forget();
                asked = false;
                return;
            }
            if (asked || !notices.Allowed) return;
            asked = true;
            Call("fetch", false, Self, "OnPushToken");
        }

        // 껐을 때: 서버에 적은 주소를 지우고, 주소 자체도 못 쓰게 해요
        private async void Forget()
        {
            foreach (string k in new[] { SentKey, UidKey, DayKey }) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            Call("forget");
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me != null) await Place(me).DeleteAsync();
            }
            catch (Exception e) { Debug.LogWarning("[알림] 알림 주소를 지우지 못했어요: " + e.Message); }
        }

        private static DocumentReference Place(string uid) { return FirebaseFirestore.DefaultInstance.Collection("pushTokens").Document(uid); }

        // MgPush.java가 불러요. 주소를 못 받았으면 빈 글자예요
        private async void OnPushToken(string token)
        {
            if (string.IsNullOrEmpty(token) || !GardenNotices.FriendOn) { asked = false; return; }
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me == null) { asked = false; return; }
                string before = PlayerPrefs.GetString(UidKey, "");
                if (before.Length > 0 && before != me)
                {
                    // 다른 계정으로 바뀌었어요. 앞 계정의 소식이 오지 않게 주소를 새로 받아요
                    PlayerPrefs.DeleteKey(UidKey);
                    PlayerPrefs.Save();
                    Call("fetch", true, Self, "OnPushToken");
                    return;
                }
                int today = (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400);
                if (before == me && PlayerPrefs.GetString(SentKey, "") == token && today - PlayerPrefs.GetInt(DayKey, 0) < RenewDays) return;
                await Place(me).SetAsync(new Dictionary<string, object> { { "token", token }, { "updatedAt", FieldValue.ServerTimestamp } });
                PlayerPrefs.SetString(SentKey, token);
                PlayerPrefs.SetString(UidKey, me);
                PlayerPrefs.SetInt(DayKey, today);
                PlayerPrefs.Save();
                Debug.Log("[알림] 친구 소식을 받을 준비가 됐어요.");
            }
            catch (Exception e)
            {
                asked = false;
                Debug.LogWarning("[알림] 알림 주소를 적지 못했어요. 다음에 다시 해요: " + e.Message);
            }
        }

        // MgPushService.java가 불러요: 게임을 하는 중에 소식이 왔어요. 알림 대신 우편함 깃발이 올라가요
        private void OnPushMail(string nothing)
        {
            if (ServerConfig.UseServer) GuestbookServer.Instance.RefreshAsync();
        }

        // ---------- 남기는 쪽 ----------

        [Serializable]
        private class Note
        {
            public string to, kind;
        }

        /// <summary>친구에게 인사나 선물을 넣은 뒤에 불러요. 실패해도 인사는 그대로 우편함에 있어요</summary>
        public static async void Tell(string friendId, bool gift)
        {
            try
            {
                FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;
                if (user == null) return;
                string pass = await user.TokenAsync(false);
                byte[] body = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Note { to = friendId, kind = gift ? "gift" : "greeting" }));
                UnityWebRequest req = new UnityWebRequest(Relay, UnityWebRequest.kHttpVerbPOST);
                req.uploadHandler = new UploadHandlerRaw(body);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.SetRequestHeader("Authorization", "Bearer " + pass);
                req.timeout = 12;
                req.SendWebRequest().completed += op =>
                {
                    if (req.result != UnityWebRequest.Result.Success) Debug.LogWarning("[알림] 중계 서버에 알리지 못했어요 (인사는 잘 남았어요): " + req.responseCode + " " + req.error);
                    else if (Debug.isDebugBuild) Debug.Log("[알림] 중계 서버에 알렸어요.");
                    req.Dispose();
                };
            }
            catch (Exception e) { Debug.LogWarning("[알림] 중계 서버에 알리지 못했어요 (인사는 잘 남았어요): " + e.Message); }
        }

        // ---------- 안드로이드 ----------

        private static void Call(string name, params object[] args)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass java = new AndroidJavaClass("com.mindgarden2026.mg.MgPush")) java.CallStatic(name, args);
            }
            catch (Exception e) { Debug.LogWarning("[알림] " + name + ": " + e.Message); }
#endif
        }
    }
}
