using System;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using UnityEngine;

namespace MindGarden
{
    // 서버 로그인 (익명)
    //  - 가입 없이 기기마다 번호(uid) 하나를 받고, 다음 실행 때도 같은 번호를 써요.
    //  - 인터넷이 안 되면 조용히 실패하고 나중에 다시 시도해요. 게임은 막지 않아요.
    //  - 친구 기능(ServerConfig)과 동네 날씨(WeatherSettings)가 모두 꺼져 있으면 로그인도 하지 않아요.
    public static class ServerSession
    {
        private static bool initialized;
        private static Task<string> pending;

        /// <summary>서버 정보를 지우는 중 (이때는 정원을 다시 올리지 않아요)</summary>
        public static bool Closing { get; set; }

        /// <summary>마지막으로 있었던 일 (시험용 표시)</summary>
        public static string Status { get; private set; } = "off";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            initialized = false;
            pending = null;
            Closing = false;
            Status = "off";
        }

        /// <summary>지금 로그인된 번호. 로그인 전이면 null</summary>
        public static string Uid
        {
            get
            {
                if (!initialized) return null;
                FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;
                return user != null ? user.UserId : null;
            }
        }

        public static bool IsReady { get { return !string.IsNullOrEmpty(Uid); } }

        /// <summary>친구 기능용. 로그인이 끝나면 번호를, 꺼져 있거나 실패하면 null을 돌려줘요</summary>
        public static Task<string> EnsureReadyAsync()
        {
            return ServerConfig.UseServer ? SignInAsync() : Task.FromResult<string>(null);
        }

        /// <summary>날씨용. 친구 기능이 꺼져 있어도 로그인만 해요 (정원이나 이름은 올리지 않아요)</summary>
        public static Task<string> SignInAsync()
        {
            if (IsReady) return Task.FromResult(Uid);
            if (pending == null || pending.IsCompleted) pending = Run();
            return pending;
        }

        private static async Task<string> Run()
        {
            try
            {
                Status = "connecting";
                DependencyStatus ready = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (ready != DependencyStatus.Available)
                {
                    Status = "not ready: " + ready;
                    Debug.LogWarning("[서버] Firebase를 준비하지 못했어요: " + ready);
                    return null;
                }
                initialized = true;
                FirebaseAuth auth = FirebaseAuth.DefaultInstance;
                if (auth.CurrentUser == null) await auth.SignInAnonymouslyAsync();
                Status = IsReady ? "online" : "sign-in failed";
                return Uid;
            }
            catch (Exception e)
            {
                Status = "failed";
                Debug.LogWarning("[서버] 로그인하지 못했어요. 인터넷과 google-services.json을 확인해 주세요. 나중에 다시 시도해요: " + e.Message);
                return null;
            }
        }
    }
}
