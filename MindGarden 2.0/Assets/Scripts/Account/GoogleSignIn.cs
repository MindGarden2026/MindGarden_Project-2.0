using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;

namespace MindGarden
{
    public enum GoogleAnswer { Token, Cancelled, NoAccount, NotReady, Failed }

    // 휴대폰의 구글 계정 고르기 창. 안드로이드에서만 떠요 (Assets/Plugins/Android/MgGoogle.java).
    //  - 받은 확인표는 Firebase 로그인에만 쓰고 어디에도 저장하지 않아요.
    public class GoogleSignIn : MonoBehaviour
    {
        public struct Result
        {
            public GoogleAnswer answer;
            public string token;        // 실패했을 때는 까닭의 번호
        }

        private const string Bridge = "com.mindgarden2026.mg.MgGoogle";
        private static GoogleSignIn instance;
        private TaskCompletionSource<Result> waiting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        public static Task<Result> AskAsync()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (instance == null)
            {
                GameObject go = new GameObject("MgGoogleSignIn");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<GoogleSignIn>();
            }
            return instance.Ask();
#else
            return Task.FromResult(new Result { answer = GoogleAnswer.NotReady });
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private Task<Result> Ask()
        {
            if (waiting != null && !waiting.Task.IsCompleted) return waiting.Task;
            waiting = new TaskCompletionSource<Result>();
            try
            {
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaClass bridge = new AndroidJavaClass(Bridge))
                {
                    string client = bridge.CallStatic<string>("webClientId", activity);
                    if (string.IsNullOrEmpty(client))
                    {
                        Debug.LogWarning("[계정] google-services.json에 구글 로그인 정보가 없어요. Firebase에서 구글 로그인을 켠 뒤 파일을 다시 받아 주세요.");
                        Finish(GoogleAnswer.NotReady);
                    }
                    else bridge.CallStatic("signIn", activity, client, gameObject.name, "OnGoogleAnswer");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[계정] 구글 계정 창을 열지 못했어요: " + e.Message);
                Finish(GoogleAnswer.Failed);
            }
            return waiting.Task;
        }
#endif

        // MgGoogle.java가 불러요
        private void OnGoogleAnswer(string message)
        {
            if (message.StartsWith("token:")) Finish(GoogleAnswer.Token, message.Substring(6));
            else if (message == "cancel") Finish(GoogleAnswer.Cancelled);
            else if (message == "none") Finish(GoogleAnswer.NoAccount);
            else
            {
                Debug.LogWarning("[계정] 구글 로그인이 되지 않았어요. 서명 지문(SHA-1)이 Firebase에 등록됐는지 확인해 주세요. " + message);
                Match number = Regex.Match(message, @"\[(\d+)\]");
                Finish(GoogleAnswer.Failed, number.Success ? number.Groups[1].Value : "");
            }
        }

        private void Finish(GoogleAnswer answer, string token = null)
        {
            if (waiting != null) waiting.TrySetResult(new Result { answer = answer, token = token });
        }

        /// <summary>게임을 껐다가 처음부터 다시 켜요. 에디터에서는 ▶가 꺼져요</summary>
        public static void RestartGame()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#elif UNITY_ANDROID
            using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaClass bridge = new AndroidJavaClass(Bridge))
                bridge.CallStatic("restart", activity);
#else
            Application.Quit();
#endif
        }
    }
}
