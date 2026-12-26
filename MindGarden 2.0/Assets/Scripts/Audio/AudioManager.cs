using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 소리 재생: 배경음, 환경음, 효과음
    //  - 배경음은 정원 / 집 안 / 기분 음악 중 하나가 흘러요. 두 곡이 번갈아 나와요.
    //  - 환경음은 날씨를 따라 부드럽게 바뀌고, 맑은 밤에는 풀벌레 소리로 바뀌어요.
    //    집 안에서는 들리지 않아요. 비가 올 때만 창밖의 빗소리가 작고 먹먹하게 들려요.
    //  - 숨 고르기를 여는 동안에는 다른 소리가 작아지고, 바람 소리가 숨을 따라 움직여요.
    // 소리 바꾸기: Assets/Data/Audio/AudioLibrary 를 눌러 인스펙터에서 파일을 끌어다 놓으세요.
    // 효과음 내기: AudioManager.Play(SfxId.Water);
    public class AudioManager : MonoBehaviour
    {
        [SerializeField] private AudioLibrary library;
        [SerializeField] private HomeController home;

        [Header("부드럽게 바뀌는 시간 (초)")]
        [SerializeField] private float musicFadeIn = 2.5f;
        [SerializeField] private float musicFadeOut = 1f;
        [SerializeField] private float ambientFade = 3f;
        [SerializeField] private float breatheFade = 2f;

        [Header("집 안에서 들리는 빗소리")]
        [Range(0f, 1f)] [SerializeField] private float indoorRain = 0.7f;
        [SerializeField] private float indoorCutoff = 750f;
        [Tooltip("숨 고르기 동안 배경음과 환경음을 이만큼으로 줄여요")]
        [Range(0f, 1f)] [SerializeField] private float otherWhileBreathing = 0f;

        private const string MusicKey = "vol_bgm", SfxKey = "vol_sfx";     // 1.0과 같은 이름
        private const int VoiceCount = 10;

        private struct Waiting
        {
            public SfxId id;
            public float at, volume;
        }

        private static AudioManager instance;
        private static float musicVolume = -1f, sfxVolume = -1f;

        private readonly AudioSource[] voices = new AudioSource[VoiceCount];
        private readonly AudioSource[] air = new AudioSource[2];        // 환경음 두 줄 (번갈아 바꿔요)
        private readonly float[] airFade = new float[2], airVolume = new float[2];
        private readonly List<Waiting> waiting = new List<Waiting>();
        private AudioSource music, breathMusic, breathWind;
        private AudioLowPassFilter muffle;
        private AudioClip first, second;        // 지금 흐르는 배경음 두 곡
        private float musicBase, musicFade, distance = 1f, calm = 1f, breathing, indoor;
        private int nextVoice, airNow;
        private bool night, tapped, played;
        private EmotionType? mood;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            musicVolume = sfxVolume = -1f;
            Breathing = false;
            BreathLevel = 0f;
        }

        // ---------- 소리 크기 ----------

        /// <summary>배경음과 환경음의 크기 (0~1)</summary>
        public static float MusicVolume
        {
            get { return Load(MusicKey, 0.7f, ref musicVolume); }
            set { Store(MusicKey, value, ref musicVolume); }
        }

        /// <summary>효과음의 크기 (0~1)</summary>
        public static float SfxVolume
        {
            get { return Load(SfxKey, 0.8f, ref sfxVolume); }
            set { Store(SfxKey, value, ref sfxVolume); }
        }

        private static float Load(string key, float first, ref float cache)
        {
            if (cache < 0f) cache = Mathf.Clamp01(PlayerPrefs.GetFloat(key, first));
            return cache;
        }

        private static void Store(string key, float value, ref float cache)
        {
            cache = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(key, cache);
        }

        // ---------- 다른 곳에서 쓰는 것 ----------

        /// <summary>효과음을 내요. delay초 뒤에 낼 수도 있어요. 소리 파일이 없으면 조용히 넘어가요.</summary>
        public static void Play(SfxId id, float delay = 0f, float volume = 1f)
        {
            if (instance == null) return;
            if (delay > 0f) instance.waiting.Add(new Waiting { id = id, at = Time.unscaledTime + delay, volume = volume });
            else instance.PlayNow(id, volume);
        }

        /// <summary>버튼을 눌렀을 때. 그 버튼이 다른 소리를 내면 누르는 소리는 나지 않아요.</summary>
        public static void Tap() { if (instance != null) instance.tapped = true; }

        /// <summary>숨 고르기를 하는 중인지. BreatheUI가 켜고 꺼요.</summary>
        public static bool Breathing { get; set; }
        /// <summary>숨을 따라 움직이는 바람 소리의 크기 (0~1)</summary>
        public static float BreathLevel { get; set; }

        /// <summary>따로 트는 환경음(파도 소리)에 곱할 크기. 설정한 소리 크기와 숨 고르기를 따라가요.</summary>
        public static float AmbientLevel { get { return instance != null ? instance.calm * MusicVolume : 0f; } }

        /// <summary>기분 음악이 흐르는 중이면 그 기분</summary>
        public static EmotionType? Mood { get { return instance != null ? instance.mood : null; } }

        public static bool HasMoodMusic(EmotionType type)
        {
            return instance != null && instance.library != null && instance.library.FindMoodBgm(type) != null;
        }

        /// <summary>기분에 어울리는 차분한 음악을 틀어요. null이면 원래 음악으로 돌아가요.</summary>
        public static void SetMood(EmotionType? type) { if (instance != null) instance.mood = type; }

        // ---------- 준비 ----------

        private void Awake()
        {
            instance = this;
            for (int i = 0; i < VoiceCount; i++) voices[i] = NewSource(gameObject, false);
            music = NewSource(gameObject, false);
            music.priority = 0;
            breathMusic = NewSource(gameObject, true);
            breathWind = NewSource(gameObject, true);

            // 먹먹하게 만드는 필터는 환경음에만 걸려야 해서 따로 둬요
            GameObject go = new GameObject("Ambient");
            go.transform.SetParent(transform, false);
            for (int i = 0; i < 2; i++) air[i] = NewSource(go, true);
            muffle = go.AddComponent<AudioLowPassFilter>();
            muffle.enabled = false;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private static AudioSource NewSource(GameObject go, bool loop)
        {
            AudioSource s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.volume = 0f;
            return s;
        }

        private void OnApplicationPause(bool paused)
        {
            AudioListener.pause = paused;
            if (paused) PlayerPrefs.Save();
        }

        private void Update()
        {
            if (library == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            calm = Mathf.MoveTowards(calm, Breathing ? otherWhileBreathing : 1f, dt / 1.5f);
            UpdateMusic(dt);
            UpdateAmbient(dt);
            UpdateBreath(dt);

            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                Waiting w = waiting[i];
                if (Time.unscaledTime < w.at) continue;
                waiting.RemoveAt(i);
                PlayNow(w.id, w.volume);
            }
        }

        private void LateUpdate()
        {
            if (tapped && !played) PlayNow(SfxId.UiTap, 1f);
            tapped = played = false;
        }

        // ---------- 효과음 ----------

        private void PlayNow(SfxId id, float volume)
        {
            SfxEntry e = library != null ? library.Find(id) : null;
            if (e == null || e.clips == null || e.clips.Length == 0) return;
            AudioClip clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)];
            if (clip == null) return;
            bool step = id == SfxId.StepGrass || id == SfxId.StepFloor || id == SfxId.StepSnow || id == SfxId.StepSand;
            if (!step) played = true;

            // 쉬고 있는 자리를 찾고, 없으면 가장 오래된 것을 써요
            AudioSource s = null;
            for (int i = 0; i < VoiceCount && s == null; i++)
            {
                AudioSource v = voices[(nextVoice + i) % VoiceCount];
                if (v.isPlaying) continue;
                s = v;
                nextVoice = (nextVoice + i + 1) % VoiceCount;
            }
            if (s == null)
            {
                if (step) return;
                s = voices[nextVoice];
                nextVoice = (nextVoice + 1) % VoiceCount;
            }
            s.clip = clip;
            s.pitch = 1f + UnityEngine.Random.Range(-e.pitchVariation, e.pitchVariation);
            s.volume = e.volume * volume * SfxVolume;
            s.Play();
        }

        // ---------- 배경음 ----------

        private void UpdateMusic(float dt)
        {
            AudioClip a, b;
            float volume;
            MoodBgmEntry m = mood.HasValue ? library.FindMoodBgm(mood.Value) : null;
            if (m != null) { a = m.clip; b = m.clip2; volume = m.volume; }
            else if (MeadowController.Active && library.walkBgm != null) { a = night && library.walkNightBgm != null ? library.walkNightBgm : library.walkBgm; b = null; volume = library.walkBgmVolume; }
            else if (home != null && home.Inside && library.roomBgm != null) { a = library.roomBgm; b = library.roomBgm2; volume = library.roomBgmVolume; }
            else { a = library.bgm; b = library.bgm2; volume = library.bgmVolume; }

            if (a != first || b != second)
            {
                // 흐르던 곡을 줄인 다음 새 곡을 틀어요
                musicFade = Mathf.MoveTowards(musicFade, 0f, dt / Mathf.Max(0.05f, musicFadeOut));
                if (musicFade <= 0f || !music.isPlaying)
                {
                    first = a;
                    second = b;
                    musicBase = volume;
                    StartSong(b != null && UnityEngine.Random.value < 0.5f ? b : a);
                }
            }
            else
            {
                musicFade = Mathf.MoveTowards(musicFade, 1f, dt / Mathf.Max(0.05f, musicFadeIn));
                if (first != null && !music.isPlaying && !AudioListener.pause)
                    StartSong(second == null ? first : music.clip == first ? second : first);
            }
            // 산책 중: 바다가 가까울수록, 앉아 쉬는 동안에도 음악이 물러나고 자연 소리가 앞으로 나와요
            float far = 1f;
            if (MeadowController.Active)
            {
                far = Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(4f, 16f, MeadowController.Instance.SeaDistance));
                if (WalkRest.Resting) far *= 0.65f;
            }
            distance = Mathf.MoveTowards(distance, far, dt / 4f);
            music.volume = musicBase * musicFade * calm * distance * MusicVolume;
        }

        private void StartSong(AudioClip clip)
        {
            musicFade = 0f;
            music.Stop();
            music.clip = clip;
            music.loop = second == null;        // 한 곡뿐이면 끊김 없이 이어서 틀어요
            music.volume = 0f;
            if (clip != null) music.Play();
        }

        // ---------- 환경음 ----------

        private void UpdateAmbient(float dt)
        {
            AmbientEntry e = library.FindAmbient(GardenWeather.Id);
            // 해 질 무렵 왔다 갔다 하지 않게, 켜지는 때와 꺼지는 때를 조금 다르게 해요
            night = DayLight.Night > (night ? 0.4f : 0.6f);
            AudioClip want = e != null ? e.clip : null;
            float volume = e != null ? e.volume : 0f;
            if (e != null && e.nightSwap && night && library.nightAmbient != null)
            {
                want = library.nightAmbient;
                volume = library.nightAmbientVolume;
            }

            // 줄어들던 소리가 아직 들리면, 다 사라진 다음에 새 소리로 바꿔요 (갑자기 끊기지 않게)
            int other = 1 - airNow;
            if (air[airNow].clip != want && (air[other].clip == want || airFade[other] < 0.02f))
            {
                airNow = other;
                AudioSource s = air[airNow];
                if (s.clip != want)
                {
                    s.Stop();
                    s.clip = want;
                    airFade[airNow] = 0f;
                    if (want != null)
                    {
                        s.Play();
                        s.time = UnityEngine.Random.Range(0f, want.length * 0.9f);  // 켤 때마다 다른 곳부터
                    }
                }
                airVolume[airNow] = volume;
            }

            bool inside = home != null && home.Inside;
            indoor = Mathf.MoveTowards(indoor, !inside ? 1f : GardenWeather.Raining ? indoorRain : 0f, dt / 0.8f);
            if (muffle.enabled != inside) muffle.enabled = inside;
            muffle.cutoffFrequency = indoorCutoff;
            for (int i = 0; i < 2; i++)
            {
                airFade[i] = Mathf.MoveTowards(airFade[i], i == airNow ? 1f : 0f, dt / Mathf.Max(0.05f, ambientFade));
                // 두 소리가 겹칠 때 가운데가 꺼지지 않게 둥글게 섞어요
                air[i].volume = Mathf.Sin(airFade[i] * 1.5708f) * airVolume[i] * indoor * calm * MusicVolume;
                if (i != airNow && airFade[i] <= 0f && air[i].clip != null)
                {
                    air[i].Stop();
                    air[i].clip = null;
                }
            }
        }

        // ---------- 숨 고르기 ----------

        private void UpdateBreath(float dt)
        {
            breathing = Mathf.MoveTowards(breathing, Breathing ? 1f : 0f, dt / Mathf.Max(0.05f, breatheFade));
            if (breathing <= 0f)
            {
                if (breathMusic.isPlaying) breathMusic.Stop();
                if (breathWind.isPlaying) breathWind.Stop();
                return;
            }
            Loop(breathMusic, library.breatheMusic, library.breatheMusicVolume * breathing * MusicVolume);
            Loop(breathWind, library.breatheWind, library.breatheWindVolume * breathing * MusicVolume * BreathLevel);
        }

        private static void Loop(AudioSource s, AudioClip clip, float volume)
        {
            s.volume = volume;
            if (clip == null || (s.isPlaying && s.clip == clip)) return;
            s.clip = clip;
            s.Play();
        }
    }
}
