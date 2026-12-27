using System;
using System.Collections;
using System.Threading.Tasks;
using Firebase.Auth;
using UnityEngine;
using UnityEngine.Networking;

namespace MindGarden
{
    // 고른 지역의 실제 날씨를 받아 와요 (기상청 → 우리 중간 서버 → 앱)
    //  - 보내는 것은 지역의 격자 번호와, 아무나 쓰지 못하게 막는 이름 없는 로그인 확인표뿐이에요.
    //  - 기상청 열쇠는 중간 서버에만 있어요 (1.0의 cloudflare/worker.js를 그대로 써요).
    //  - 못 받으면 조용히 넘어가고 잠시 뒤에 다시 해요. 정원은 그대로예요.
    public class WeatherService : MonoBehaviour
    {
        [Tooltip("중간 서버 주소 (Cloudflare Workers)")]
        [SerializeField] private string proxyUrl = "https://mindgarden-weather.mindgarden2026.workers.dev";
        [Tooltip("날씨를 다시 받는 간격 (분)")]
        [SerializeField] private float refreshMinutes = 40f;
        [SerializeField] private float retryMinutes = 5f;

        [Serializable]
        private class Reply
        {
            public bool ok;
            public int sky, pty;
            public float t;
        }

        private bool busy;
        private float nextTry;
        private string asked;       // 지금 묻고 있는 지역

        public static WeatherService Instance { get; private set; }
        /// <summary>마지막으로 묻는 데 실패했는지</summary>
        public bool Failed { get; private set; }
        public bool Busy { get { return busy; } }

        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Start() { nextTry = Time.unscaledTime + 1.5f; }

        /// <summary>오래 기다리지 않고 바로 다시 물어봐요 (지역을 골랐을 때)</summary>
        public void AskNow() { nextTry = 0f; }

        private void Update()
        {
            if (busy || Time.unscaledTime < nextTry || !WeatherSettings.Enabled || ServerSession.Closing) return;
            if (WeatherSettings.AgeMinutes < refreshMinutes) { nextTry = Time.unscaledTime + 30f; return; }
            StartCoroutine(Ask());
        }

        private IEnumerator Ask()
        {
            busy = true;
            bool done = false;
            WeatherRegions.Region region = WeatherSettings.Region;
            asked = region.Key;
            Task<string> pass = TokenAsync();
            while (!pass.IsCompleted) yield return null;
            string token = pass.Status == TaskStatus.RanToCompletion ? pass.Result : null;
            if (!string.IsNullOrEmpty(token))
            {
                using (UnityWebRequest req = UnityWebRequest.Get(proxyUrl + "?nx=" + region.nx + "&ny=" + region.ny))
                {
                    req.SetRequestHeader("Authorization", "Bearer " + token);
                    req.timeout = 12;
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success) Debug.LogWarning("[날씨] 받지 못했어요. 잠시 뒤에 다시 해요: " + req.responseCode + " " + req.error);
                    else
                    {
                        Reply r = null;
                        try { r = JsonUtility.FromJson<Reply>(req.downloadHandler.text); } catch (Exception) { }
                        if (r == null || !r.ok || r.sky <= 0) Debug.LogWarning("[날씨] 답을 읽지 못했어요. 잠시 뒤에 다시 해요.");
                        else
                        {
                            done = true;
                            // 기다리는 동안 지역을 바꿨으면 버리고 새 지역으로 다시 물어요
                            WeatherRegions.Region now = WeatherSettings.Region;
                            if (now != null && now.Key == asked) WeatherSettings.SaveWeather(r.sky, r.pty, r.t);
                        }
                    }
                }
            }
            else Debug.LogWarning("[날씨] 로그인하지 못해서 물어보지 못했어요. 잠시 뒤에 다시 해요.");
            Failed = !done;
            busy = false;
            WeatherRegions.Region last = WeatherSettings.Region;
            nextTry = last != null && last.Key != asked ? 0f : Time.unscaledTime + (done ? 30f : retryMinutes * 60f);
        }

        private static async Task<string> TokenAsync()
        {
            try
            {
                if (await ServerSession.SignInAsync() == null) return null;
                FirebaseUser user = FirebaseAuth.DefaultInstance.CurrentUser;
                return user != null ? await user.TokenAsync(false) : null;
            }
            catch (Exception) { return null; }
        }
    }
}
