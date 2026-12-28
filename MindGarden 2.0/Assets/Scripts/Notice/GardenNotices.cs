using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 휴대폰 알림: 식물이 다 자랐을 때와 몽이의 안부 (친구의 인사와 선물은 PushMail.cs)
    //  - 게임을 나갈 때 앞으로 보낼 것을 맡기고, 들어오면 모두 거둬요. 게임을 하는 동안에는 뜨지 않아요.
    //  - 식물은 첫 번째가 다 자란 뒤 한 시간 안에 자라는 것까지 모아서 한 번만 알려요.
    //  - 안부는 하루 한 번, 사흘까지만 보내고 다시 들어올 때까지 쉬어요.
    //  - 밤 9시부터 아침 8시까지는 보내지 않아요 (늦게 도착한 것은 MgNotifyReceiver.java가 한 번 더 막아요).
    //  - 처음에는 모두 꺼져 있어요. 튜토리얼이 끝나고 식물을 심었을 때 한 번만 물어봐요.
    public class GardenNotices : MonoBehaviour
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private SeedPickerUI messages;     // 안내 문구를 띄워 주는 곳

        private const string PlantKey = "notice_plant", MongiKey = "notice_mongi", FriendKey = "notice_friend", HourKey = "notice_hour", AskedKey = "notice_asked";
        private const int QuietFrom = 21, QuietTo = 8;      // MgNotifyReceiver.java와 같아야 해요
        private const int PlantId = 1, MongiId = 10, MongiDays = 3;     // 10번부터는 안부예요 (MgNotifyReceiver.java)
        private const float AskDelay = 2.5f;

        private static readonly int[] Hours = { 9, 13, 20 };
        public static readonly string[] HourNames = { "아침 9시", "낮 1시", "저녁 8시" };

        public static GardenNotices Instance { get; private set; }

        public static bool PlantOn { get { return PlayerPrefs.GetInt(PlantKey, 0) == 1; } }
        public static bool MongiOn { get { return PlayerPrefs.GetInt(MongiKey, 0) == 1; } }
        public static bool FriendOn { get { return PlayerPrefs.GetInt(FriendKey, 0) == 1; } }
        /// <summary>안부를 받을 시간 (HourNames의 순서)</summary>
        public static int HourIndex
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(HourKey, 2), 0, Hours.Length - 1); }
            set { PlayerPrefs.SetInt(HourKey, value); }
        }

        /// <summary>켜고 끄거나, 휴대폰의 허용이 바뀌었을 수 있을 때</summary>
        public event Action Changed;
        /// <summary>휴대폰이 알림을 허용했는지</summary>
        public bool Allowed { get { return PhoneNotice.Allowed; } }

        private struct Plan
        {
            public int id;
            public DateTime at;
            public string title, text;
        }

        private readonly List<KeyValuePair<PlantData, float>> growing = new List<KeyValuePair<PlantData, float>>();
        private float askIn = -1f;
        private bool asking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; }

        private void OnEnable()
        {
            Instance = this;
            plants.Planted += OnPlanted;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            plants.Planted -= OnPlanted;
        }

        private void Start() { PhoneNotice.Clear(); }

        // ---------- 켜고 끄기 ----------

        public void SetPlant(bool on) { Set(PlantKey, on); }
        public void SetMongi(bool on) { Set(MongiKey, on); }
        public void SetFriend(bool on) { Set(FriendKey, on); }

        private void Set(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 1 : 0);
            PlayerPrefs.SetInt(AskedKey, 1);        // 직접 골랐으니 다시 묻지 않아요
            PlayerPrefs.Save();
            if (on) StartCoroutine(Permit(null));
            else if (Changed != null) Changed();
        }

        public void OpenPhoneSettings() { PhoneNotice.OpenSettings(); }

        private IEnumerator Permit(Action<bool> done)
        {
            if (asking) yield break;
            asking = true;
            bool ok = false;
            yield return PhoneNotice.Ask(r => ok = r);
            asking = false;
            if (Changed != null) Changed();
            if (done != null) done(ok);
        }

        // ---------- 한 번 물어보기 ----------

        private void OnPlanted(PlantData p)
        {
            if (PlayerPrefs.GetInt(AskedKey, 0) == 1 || TutorialState.Running || TutorialState.Due || RestMode.On) return;
            askIn = AskDelay;
        }

        private void Update()
        {
            if (askIn < 0f) return;
            if (TutorialState.Running) { askIn = -1f; return; }
            // 심는 중이거나 창이 열려 있으면 기다렸다가, 조용해지면 물어봐요
            if (GardenUIBase.AnyWindowOpen || mover.Busy || mover.InputLocked || LoadingScreen.Covering) { askIn = AskDelay; return; }
            askIn -= Time.unscaledDeltaTime;
            if (askIn >= 0f) return;
            askIn = -1f;
            PlayerPrefs.SetInt(AskedKey, 1);
            PlayerPrefs.Save();
            confirm.Open("다 자라면 알려 줄까요?", "식물이 다 자랐을 때 휴대폰으로 살짝 알려 줄게요.\n늦게 와도 시들지 않으니 천천히 봐도 돼요.\n설정에서 언제든 끌 수 있어요.",
                "알려 주세요", "괜찮아요", Accept, () => messages.Toast("알겠어요. [설정 > 알림]에서\n언제든 켤 수 있어요."));
        }

        private void Accept()
        {
            PlayerPrefs.SetInt(PlantKey, 1);
            PlayerPrefs.Save();
            StartCoroutine(Permit(ok => messages.Toast(ok ? "다 자라면 살짝 알려 줄게요." : "휴대폰에서 알림이 막혀 있어요.\n[설정 > 알림]에서 바꿀 수 있어요.")));
        }

        // ---------- 맡기고 거두기 ----------

        private void OnApplicationPause(bool paused)
        {
            if (paused) { Leave(); return; }
            PhoneNotice.Clear();
            if (Changed != null) Changed();     // 휴대폰 설정에서 허용을 바꾸고 돌아왔을 수 있어요
        }

        private void OnApplicationQuit() { Leave(); }

        private void Leave()
        {
            PhoneNotice.Clear();
            List<Plan> plans = MakePlans(DateTime.Now);
            if (plans.Count == 0 || !PhoneNotice.Allowed) return;
            foreach (Plan p in plans) PhoneNotice.Schedule(p.id, p.at, p.title, p.text);
        }

        private List<Plan> MakePlans(DateTime now)
        {
            List<Plan> plans = new List<Plan>();
            if (RestMode.On || TutorialState.Running) return plans;
            if (PlantOn) AddPlants(plans, now);
            if (MongiOn) AddMongi(plans, now);
            return plans;
        }

        private void AddPlants(List<Plan> plans, DateTime now)
        {
            plants.Growing(growing);
            if (growing.Count == 0) return;
            growing.Sort((a, b) => a.Value.CompareTo(b.Value));

            // 첫 번째가 자란 뒤 한 시간 안에 자라는 것까지 모아요
            float until = growing[0].Value + 3600f, last = growing[0].Value;
            foreach (KeyValuePair<PlantData, float> g in growing) if (g.Value <= until) last = g.Value;
            DateTime at = Loud(now.AddSeconds(Mathf.Max(last, 300f)));

            // 밤을 넘겨 아침에 알릴 때는, 그 사이에 자란 것도 함께 적어요
            float reach = (float)(at - now).TotalSeconds;
            List<string> names = new List<string>();
            foreach (KeyValuePair<PlantData, float> g in growing)
                if (g.Value <= reach && !names.Contains(g.Key.displayName)) names.Add(g.Key.displayName);
            if (names.Count > 0) plans.Add(new Plan { id = PlantId, at = at, title = NoticeLines.GrownTitle(names), text = NoticeLines.GrownText() });
        }

        private static void AddMongi(List<Plan> plans, DateTime now)
        {
            DateTime at = now.Date.AddHours(Hours[HourIndex]);
            if (at < now.AddHours(3)) at = at.AddDays(1);       // 방금 다녀갔으면 다음 날부터
            List<string> lines = NoticeLines.Mongi(HourIndex, MongiDays);
            for (int i = 0; i < lines.Count; i++) plans.Add(new Plan { id = MongiId + i, at = at.AddDays(i), title = NoticeLines.MongiTitle, text = lines[i] });
        }

        // 조용한 시간이면 아침으로 미뤄요
        private static DateTime Loud(DateTime t)
        {
            if (t.Hour >= QuietFrom) return t.Date.AddDays(1).AddHours(QuietTo);
            return t.Hour < QuietTo ? t.Date.AddHours(QuietTo) : t;
        }

        /// <summary>시험용 (DEV 패널): 10초 뒤에 하나 띄우고, 지금 나가면 보낼 알림을 Console에 적어요</summary>
        public void Test()
        {
            List<Plan> plans = MakePlans(DateTime.Now);
            string log = "[몽이네 정원] 지금 나가면 보낼 알림 " + plans.Count + "개 (휴대폰 허용: " + (PhoneNotice.Allowed ? "예" : "아니요") + ")";
            foreach (Plan p in plans) log += "\n" + p.at.ToString("MM-dd HH:mm") + "  " + p.title + " / " + p.text;
            Debug.Log(log);
            if (Application.isEditor) { messages.Toast("보낼 알림 " + plans.Count + "개를 Console에 적었어요."); return; }
            StartCoroutine(Permit(ok =>
            {
                if (ok) PhoneNotice.Test(10, NoticeLines.MongiTitle, NoticeLines.Mongi(HourIndex, 1)[0]);
                messages.Toast(ok ? "홈 화면으로 나가서\n10~20초 기다려 주세요." : "휴대폰에서 알림이 막혀 있어요.");
            }));
        }
    }
}
