using System;
using UnityEngine;

namespace MindGarden
{
    // 정원의 날씨 (1.0과 같은 규칙)
    //  - 오늘 마음을 기록했으면 그 마음에 맞춰 풍경이 바뀌어요 (EnvironmentMapper).
    //  - 아직 기록하지 않았거나 [기타]면 우리 동네의 실제 날씨가 보여요 (WeatherSettings). 켜지 않았으면 맑아요.
    //  - 켤 때는 바로, 마음을 새로 고르면 몇 초에 걸쳐 부드럽게 바뀌어요.
    //  - 풍경 이름에는 감정 이름을 쓰지 않아요. 밖에서 보이는 것은 날씨뿐이에요.
    //  - 눈은 천천히 쌓이고 천천히 녹아요.
    // 색을 고치려면 LookOf()의 값을 바꾸세요. 하늘과 빛은 DayLight가 시간대와 섞어서 그려요.
    [DefaultExecutionOrder(-50)]
    public class GardenWeather : MonoBehaviour
    {
        public struct Look
        {
            public Vector3 light;                   // 맑은 낮의 색에 곱해요 (linear)
            public float mute;                      // 색을 차분하게
            public Color top, mid, low, cloud;      // 하늘 위 / 가운데 / 아래, 구름
            public float sky;                       // 새 하늘색을 섞는 정도 (0 = 낮 그림 그대로)
            public float overcast;                  // 흐린 정도 (밤에 별과 달을 가려요)
            public float stars, fog;
            public Color fogColor;
            public float wind, gust;

            public static Look Lerp(Look a, Look b, float k)
            {
                Look l = new Look();
                l.light = Vector3.Lerp(a.light, b.light, k);
                l.mute = Mathf.Lerp(a.mute, b.mute, k);
                l.sky = Mathf.Lerp(a.sky, b.sky, k);
                // 하늘색을 쓰지 않던 쪽의 색은 섞지 않아요 (맑은 하늘이 하얗게 번지지 않게)
                float c = a.sky < 0.01f ? 1f : b.sky < 0.01f ? 0f : k;
                l.top = Color.Lerp(a.top, b.top, c);
                l.mid = Color.Lerp(a.mid, b.mid, c);
                l.low = Color.Lerp(a.low, b.low, c);
                l.cloud = Color.Lerp(a.cloud, b.cloud, c);
                l.overcast = Mathf.Lerp(a.overcast, b.overcast, k);
                l.stars = Mathf.Lerp(a.stars, b.stars, k);
                l.fog = Mathf.Lerp(a.fog, b.fog, k);
                l.fogColor = Color.Lerp(a.fogColor, b.fogColor, a.fog < 0.01f ? 1f : b.fog < 0.01f ? 0f : k);
                l.wind = Mathf.Lerp(a.wind, b.wind, k);
                l.gust = Mathf.Lerp(a.gust, b.gust, k);
                return l;
            }
        }

        [Tooltip("날씨가 바뀌는 데 걸리는 시간 (초)")]
        [SerializeField] private float changeSeconds = 2.5f;
        [Tooltip("눈이 다 쌓이는 / 녹는 시간 (초)")]
        [SerializeField] private float snowSeconds = 40f, meltSeconds = 20f;

        private Look from, to;
        private float progress = 1f;

        public static GardenWeather Instance { get; private set; }
        /// <summary>지금 화면의 날씨 색 (바뀌는 중이면 섞인 값)</summary>
        public static Look Now { get; private set; }
        /// <summary>눈이 쌓인 정도 (0~1)</summary>
        public static float Snow { get; private set; }

        public static EnvironmentId Id { get; private set; }
        public static bool Raining { get { return Id == EnvironmentId.RainyEvening || Id == EnvironmentId.Shower; } }
        /// <summary>비나 눈이 오는 중 (나비와 꽃가루가 쉬어요)</summary>
        public static bool Falling { get { return Raining || Id == EnvironmentId.Snow; } }

        /// <summary>날씨가 바뀌기 시작할 때. 두 번째 값이 true면 바로 바꿔요.</summary>
        public static event Action<EnvironmentId, bool> Changed;

        // 에디터에서 Play를 다시 눌러도 이전 값이 남지 않게 비워요
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Changed = null;
            Id = EnvironmentId.ClearMorning;
            Now = LookOf(Id);
            Snow = 0f;
        }

        private void Awake()
        {
            Instance = this;
            decided = Wanted();
            Apply(decided, true);
        }

        private EnvironmentId decided;      // 마지막으로 정한 날씨 (시험용으로 바꿔 본 날씨를 덮지 않게 따로 기억해요)
        private float decideTime;

        /// <summary>오늘 기록한 마음을 따르는 중인지 (아니면 동네 날씨나 맑은 날씨)</summary>
        public static bool FollowsMood
        {
            get
            {
                EmotionEntry today = EmotionRecords.Today;
                return today != null && today.Emotion != EmotionType.Other;
            }
        }

        private static EnvironmentId Wanted()
        {
            if (FollowsMood) return EnvironmentMapper.FromEmotion(EmotionRecords.Today.Emotion);
            EnvironmentId real;
            return WeatherSettings.TryGet(out real) ? real : EnvironmentId.ClearMorning;
        }

        // 새 날씨를 받았거나, 날이 바뀌었거나, 기록을 지웠을 때
        private void Decide()
        {
            EnvironmentId want = Wanted();
            if (want == decided) return;
            decided = want;
            Apply(want, false);
        }

        private void OnEnable()
        {
            EmotionRecords.Recorded += OnEmotion;
            EmotionRecords.Changed += Decide;       // 일기에서 기분을 고르거나 고쳤을 때
            WeatherSettings.Changed += Decide;
        }

        private void OnDisable()
        {
            EmotionRecords.Recorded -= OnEmotion;
            EmotionRecords.Changed -= Decide;
            WeatherSettings.Changed -= Decide;
            Now = LookOf(EnvironmentId.ClearMorning);
            Snow = 0f;
        }

        private void OnEmotion(EmotionEntry entry)
        {
            if (entry == null) return;
            decided = Wanted();
            Apply(decided, false);
        }

        /// <summary>이 날씨로 바꿔요. instant면 바로, 아니면 부드럽게.</summary>
        public void Apply(EnvironmentId id, bool instant)
        {
            if (!instant && id == Id) return;
            from = Now;
            to = LookOf(id);
            Id = id;
            progress = instant ? 1f : 0f;
            if (instant)
            {
                Now = to;
                Snow = id == EnvironmentId.Snow ? 1f : 0f;
            }
            if (WindController.Instance != null) WindController.Instance.SetWind(to.wind, to.gust, instant ? 0f : changeSeconds);
            if (Changed != null) Changed(id, instant);
        }

        // 바람 조절기가 준비된 다음에 한 번 더 맞춰요
        private void Start()
        {
            if (WindController.Instance != null) WindController.Instance.SetWind(to.wind, to.gust, 0f);
        }

        private void Update()
        {
            if (progress < 1f)
            {
                progress = Mathf.Min(1f, progress + Time.deltaTime / Mathf.Max(0.01f, changeSeconds));
                Now = Look.Lerp(from, to, Mathf.SmoothStep(0f, 1f, progress));
            }
            decideTime -= Time.unscaledDeltaTime;
            if (decideTime <= 0f)
            {
                decideTime = 20f;
                Decide();
            }
            bool snowing = Id == EnvironmentId.Snow;
            Snow = Mathf.MoveTowards(Snow, snowing ? 1f : 0f, Time.deltaTime / Mathf.Max(1f, snowing ? snowSeconds : meltSeconds));
        }

        // ---------- 날씨마다의 색 ----------

        private static Look LookOf(EnvironmentId id)
        {
            switch (id)
            {
                case EnvironmentId.FlowerDay:
                    return Make(1.05f, 1.01f, 0.99f, 0f, 0f, 0xFFFFFF, 0xFFFFFF, 0xFFFFFF, 0xFFFFFF, 0f, 0f, 0f, 0xFFFFFF, 0.36f, 0.28f);
                case EnvironmentId.LightMist:
                    return Make(0.90f, 0.94f, 0.98f, 0.16f, 0.80f, 0xBCCDD6, 0xD8E4E8, 0xEEF2F2, 0xFFFFFF, 0.5f, 0f, 0.34f, 0xDFE9EC, 0.18f, 0.10f);
                case EnvironmentId.RainyEvening:
                    return Make(0.50f, 0.58f, 0.70f, 0.24f, 1f, 0x566A80, 0x8395A9, 0xA6B4C5, 0xAEBAC8, 1f, 0f, 0.14f, 0xA9B8C8, 0.32f, 0.22f);
                case EnvironmentId.FireflyForest:
                    return Make(0.44f, 0.58f, 0.50f, 0.10f, 0.92f, 0x1C3838, 0x35625A, 0x5B8272, 0x6F9A8C, 0.3f, 0.35f, 0.05f, 0x7FA598, 0.20f, 0.12f);
                case EnvironmentId.Shower:
                    return Make(0.40f, 0.46f, 0.55f, 0.30f, 1f, 0x515C68, 0x76828F, 0x97A1AD, 0xA2ABB5, 1f, 0f, 0.18f, 0x98A4B0, 0.62f, 0.55f);
                case EnvironmentId.SunsetStars:
                    return Make(1.0f, 0.64f, 0.66f, 0.10f, 0.94f, 0x3B3068, 0x9C6289, 0xF4A67E, 0xECAEA4, 0f, 0.45f, 0.03f, 0xE9B7A0, 0.26f, 0.18f);
                case EnvironmentId.QuietMorning:
                    return Make(0.88f, 0.88f, 0.86f, 0.28f, 0.88f, 0xCFD3D0, 0xE3E3DC, 0xF2F0E9, 0xFCFBF6, 0.6f, 0f, 0.46f, 0xE9E8E1, 0.10f, 0.05f);
                case EnvironmentId.Cloudy:
                    return Make(0.95f, 0.97f, 0.99f, 0.05f, 0.50f, 0x9FBFD6, 0xC6DAE6, 0xE6EEF1, 0xFFFFFF, 0.4f, 0f, 0f, 0xE3ECF0, 0.30f, 0.20f);
                case EnvironmentId.Overcast:
                    return Make(0.82f, 0.86f, 0.91f, 0.18f, 0.90f, 0xA3AFBA, 0xC2CCD4, 0xDBE1E5, 0xE9EDF0, 0.9f, 0f, 0.07f, 0xD3DBE1, 0.26f, 0.18f);
                case EnvironmentId.Snow:
                    return Make(0.80f, 0.87f, 0.97f, 0.16f, 0.92f, 0xAFC2D7, 0xCFDDEA, 0xEAF1F8, 0xF7FAFD, 0.8f, 0f, 0.14f, 0xDDE8F2, 0.16f, 0.10f);
                default:
                    return Make(1f, 1f, 1f, 0f, 0f, 0xFFFFFF, 0xFFFFFF, 0xFFFFFF, 0xFFFFFF, 0f, 0f, 0f, 0xFFFFFF, 0.30f, 0.20f);
            }
        }

        private static Look Make(float r, float g, float b, float mute, float sky, int top, int mid, int low, int cloud,
                                 float overcast, float stars, float fog, int fogColor, float wind, float gust)
        {
            Look l = new Look();
            l.light = new Vector3(r, g, b);
            l.mute = mute;
            l.sky = sky;
            l.top = Hex(top);
            l.mid = Hex(mid);
            l.low = Hex(low);
            l.cloud = Hex(cloud);
            l.overcast = overcast;
            l.stars = stars;
            l.fog = fog;
            l.fogColor = Hex(fogColor);
            l.wind = wind;
            l.gust = gust;
            return l;
        }

        private static Color Hex(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f); }
    }
}
