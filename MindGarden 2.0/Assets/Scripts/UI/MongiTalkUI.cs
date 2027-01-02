using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 몽이의 말풍선
    //  - 몽이를 톡 누르면 폴짝 뛰고, 지금에 어울리는 혼잣말을 해요 (시간, 계절, 오늘의 기분, 정원 모습).
    //  - 정원에 들어왔을 때, 기분을 골랐을 때, 심고·물 주고·거뒀을 때 한마디 해요.
    //  - 몽이를 꾹 누르면 몽이가 불러 줄 내 이름을 정할 수 있어요. 이름은 이 기기에만 저장돼요.
    //  - 말풍선은 몇 초 뒤 저절로 사라지고, 누르면 바로 닫혀요. 다른 창이 열려 있으면 닫힐 때까지 기다려요.
    //  - 문구는 CharacterDialogue에 모여 있어요.
    public class MongiTalkUI : GardenUIBase
    {
        [Header("연결")]
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private Transform player;
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private NoteUI note;
        [SerializeField] private HomeController home;
        [SerializeField] private GardenDecorEditor gardenDecor;
        [SerializeField] private AvatarUI avatar;
        [SerializeField] private PetKeeper pets;

        [Header("말풍선 그림")]
        [SerializeField] private Sprite bubbleSprite;
        [SerializeField] private Sprite tailSprite;

        // 말풍선과 글씨의 크기. 1이면 글씨 40, 0.5면 20이에요. 이 숫자 하나만 바꾸면 전체가 같이 커지고 작아져요
        private const float K = 1f;
        private const float MaxTextWidth = 610f * K;
        private const float PadX = 62f * K, PadTop = 44f * K, PadBottom = 52f * K;
        private const float FadeSeconds = 0.25f;
        private const float ChatterGap = 9f;        // 밭을 여러 개 돌볼 때 이보다 자주 말하지 않아요
        private const string LastOpenKey = "char_last_open_unix";
        private const long BackAfterSeconds = 3L * 24 * 3600;

        private class Line
        {
            public string text;
            public Action onTap;        // 비어 있으면 누를 때 그냥 닫혀요
            public float wait;          // 말하기 전에 쉬는 시간
        }

        private readonly Queue<Line> lines = new Queue<Line>();
        private readonly Dictionary<string, List<int>> bags = new Dictionary<string, List<int>>();
        private string lastText;
        private Line showing;
        private RectTransform canvasRect, bubble, tail;
        private CanvasGroup fade;
        private Text label;
        private Camera cam;
        private float timeLeft, age, restBefore, side, lastChatter = -100f;
        private bool closing, firstEver, hadName, greeted;

        protected override int SortingOrder { get { return 4; } }

        /// <summary>말풍선이 떠 있는지 (부탁 클로버가 비켜 줘요)</summary>
        public bool Talking { get { return showing != null || fade != null && fade.alpha > 0f; } }

        // 창이 열려 있거나 밭을 옮기는 중에는 말하지 않아요
        private bool Quiet { get { return AnyWindowOpen || Hidden || TutorialState.Running || (editor != null && editor.IsBusy) || (home != null && home.Decorating); } }

        private void OnEnable()
        {
            EmotionRecords.Recorded += OnEmotion;
            PlayerProfile.MyNameChanged += OnNameChanged;
            if (plants != null)
            {
                plants.Planted += OnPlanted;
                plants.Watered += OnWatered;
                plants.Harvested += OnHarvested;
            }
            if (editor != null) editor.Transplanted += OnTransplanted;
            if (home != null) home.InsideChanged += OnHome;
            MeadowController.Changed += OnWalk;
            VisitController.Changed += OnVisit;
            WalkRest.Sat += OnSat;
            SeaTrip.Spoke += Say;
            Fishing.Spoke += Say;
            WalkFinds.Picked += OnPicked;
            if (home != null && home.Decor != null) home.Decor.Finished += OnDecorated;
            if (gardenDecor != null) gardenDecor.Finished += OnGardenDecorated;
            if (avatar != null) { avatar.Closed += OnDressed; avatar.MongiDressed += OnMongiDressed; }
            if (pets != null) pets.Adopted += OnAdopted;
        }

        private void OnDisable()
        {
            EmotionRecords.Recorded -= OnEmotion;
            PlayerProfile.MyNameChanged -= OnNameChanged;
            if (plants != null)
            {
                plants.Planted -= OnPlanted;
                plants.Watered -= OnWatered;
                plants.Harvested -= OnHarvested;
            }
            if (editor != null) editor.Transplanted -= OnTransplanted;
            if (home != null) home.InsideChanged -= OnHome;
            MeadowController.Changed -= OnWalk;
            VisitController.Changed -= OnVisit;
            WalkRest.Sat -= OnSat;
            SeaTrip.Spoke -= Say;
            Fishing.Spoke -= Say;
            WalkFinds.Picked -= OnPicked;
            if (home != null && home.Decor != null) home.Decor.Finished -= OnDecorated;
            if (gardenDecor != null) gardenDecor.Finished -= OnGardenDecorated;
            if (avatar != null) { avatar.Closed -= OnDressed; avatar.MongiDressed -= OnMongiDressed; }
            if (pets != null) pets.Adopted -= OnAdopted;
        }

        private void Start()
        {
            cam = Camera.main;
            hadName = PlayerProfile.HasMyName;
            firstEver = EmotionRecords.Store.Entries.Count == 0;
            bool back = StampLastOpen();
            if (TutorialState.Due) return;  // 인사는 튜토리얼에서 해요
            if (RestMode.On) return;        // 쉬어 가는 중이면 먼저 말하지 않아요

            int hour = DateTime.Now.Hour;
            string text;
            if (firstEver) text = Named("greet_first", CharacterDialogue.GreetingFirst, CharacterDialogue.GreetingFirstNamed, 0.6f);
            else if (back) text = Named("greet_back", CharacterDialogue.GreetingBack, CharacterDialogue.GreetingBackNamed, 0.4f);
            else if (UnityEngine.Random.value < 0.25f) text = Named("season", SeasonLines(), CharacterDialogue.GreetingNamed, 0.4f);
            else text = Named("greet_time" + TimeBucket(hour), GreetingLines(hour), CharacterDialogue.GreetingNamed, 0.4f);
            Later(text, 1f);
            AskNameOnce();
        }

        /// <summary>튜토리얼을 마쳤을 때. 그동안 밀린 말은 지우고, 처음이면 이름을 물어봐요</summary>
        public void AfterTutorial(bool first)
        {
            lines.Clear();
            showing = null;
            greeted = true;
            if (!first || RestMode.On) return;
            Later("이제 천천히 둘러보세요. 저는 옆에 있을게요.", 0.8f);
            AskNameOnce();
        }

        // ---------- 몽이를 눌렀을 때 (PlotInteraction이 불러요) ----------

        /// <summary>이 자리를 누르면 몽이가 눌리는지. distance는 화면에서 몽이까지의 거리예요.</summary>
        public bool Hit(Ray ray, out float distance)
        {
            distance = 0f;
            if (mongi == null) return false;
            Bounds b = mongi.Body;
            b.Expand(0.12f);                // 손가락으로 누르기 쉽게 조금 넉넉하게
            return b.IntersectRay(ray, out distance);
        }

        /// <summary>톡: 폴짝 뛰고 혼잣말</summary>
        public void Poke()
        {
            // 물어보는 중에 몽이를 누르면 대답하겠다는 뜻이에요
            if (showing != null && showing.onTap != null) { TapBubble(); return; }
            mongi.Hop();
            AudioManager.Play(SfxId.MongiHop);
            Say(PickIdle());
        }

        /// <summary>꾹: 내 이름 정하기</summary>
        public void AskName()
        {
            bool has = PlayerProfile.HasMyName;
            note.Open(new NoteUI.Request
            {
                title = "제가 뭐라고 불러 드리면 될까요?",
                note = "몽이가 나를 부를 때 쓰는 이름이에요. 이 휴대폰에만 저장돼요.",
                placeholder = "예: 지수",
                text = PlayerProfile.MyName,
                maxLength = PlayerProfile.MyNameMaxLength,
                singleLine = true,
                left = has ? "이름 지우기" : "다음에요",
                onLeft = () => { PlayerProfile.ClearMyName(); hadName = false; Say(Pick("name_skip", CharacterDialogue.NameSkipped)); },
                onSave = SaveName
            });
        }

        private void SaveName(string text)
        {
            string before = PlayerProfile.MyName;
            string after = PlayerProfile.SanitizeName(text);
            if (after == before) return;
            if (after != null) PlayerProfile.SetMyName(after);      // 바뀌면 OnNameChanged에서 인사해요
            else if (before == "") Say(Pick("name_skip", CharacterDialogue.NameSkipped));
        }

        // 처음 한 번만 물어봐요. 대답하지 않으면 다시 묻지 않아요 (꾹 누르면 언제든 정할 수 있어요)
        private void AskNameOnce()
        {
            if (PlayerProfile.HasMyName || PlayerProfile.NamePrompted) return;
            lines.Enqueue(new Line { text = "그런데, 제가 뭐라고 불러 드리면 될까요? 저를 눌러서 알려 주세요.", onTap = AskName, wait = 0.8f });
        }

        // ---------- 정원에서 일어난 일 ----------

        private void OnEmotion(EmotionEntry entry)
        {
            if (entry == null) return;
            string[] pool = entry.Emotion == EmotionType.Other ? CharacterDialogue.OtherLines
                : Join(CharacterDialogue.ForEmotion(entry.Emotion), CharacterDialogue.ForEmotionMore(entry.Emotion));
            string text = Named("emo" + (int)entry.Emotion, pool, CharacterDialogue.EmotionNamed, 0.3f);
            // 아직 인사 전이면 기분 이야기부터 해요. 처음 만난 날에는 인사와 이름 묻기도 이어서 해요
            if (!greeted && firstEver) { Later(text, 0.6f, true); return; }
            bool ask = !greeted;
            Say(text);
            if (ask && !RestMode.On) AskNameOnce();
        }

        private void OnNameChanged()
        {
            Say(Pick("name_set", hadName ? CharacterDialogue.NameChanged : CharacterDialogue.NameSet));
            hadName = true;
        }

        private void OnPlanted(PlantData plant)
        {
            Chatter(Named("planted", CharacterDialogue.Planted, CharacterDialogue.PlantedNamed, 0.3f));
        }

        private void OnWatered(int sunshine)
        {
            if (sunshine > 0) Chatter(Named("water", Join(CharacterDialogue.Water, CharacterDialogue.WaterMore), CharacterDialogue.WaterNamed, 0.25f));
            else Chatter(Pick("water_again", Join(CharacterDialogue.WaterAgain, CharacterDialogue.WaterAgainMore)));
        }

        private void OnHarvested(PlantData plant)
        {
            Chatter(Named("harvest", Join(CharacterDialogue.Harvest, CharacterDialogue.HarvestMore), CharacterDialogue.HarvestNamed, 0.3f));
        }

        private void OnTransplanted(GardenPlants.HarvestResult got, Vector3 at)
        {
            Say(Pick("tree_moved", CharacterDialogue.TreeMoved));
        }

        private void OnHome()
        {
            if (!RestMode.On) Chatter(home.Inside ? Pick("home_in", CharacterDialogue.HomeEnter) : Pick("home_out", CharacterDialogue.HomeLeave));
        }

        private void OnWalk()
        {
            if (!RestMode.On) Chatter(MeadowController.Active ? Pick("walk_out", CharacterDialogue.WalkEnter) : Pick("walk_back", CharacterDialogue.WalkLeave));
        }

        private void OnVisit()
        {
            if (!RestMode.On) Chatter(VisitController.Active ? Pick("visit_in", CharacterDialogue.VisitEnter) : Pick("visit_out", CharacterDialogue.VisitLeave));
        }

        private void OnSat(WalkRest.Place place) { Chatter(Pick("sat" + (int)place, CharacterDialogue.SatAt(place))); }

        private void OnPicked(FindInfo info, bool first) { Chatter(first ? Pick("find_new", CharacterDialogue.FindNew) : Pick("find_again", CharacterDialogue.FindAgain)); }

        private void OnDecorated(bool changed)
        {
            if (changed) Say(Pick("decorated", CharacterDialogue.Decorated));
        }

        private void OnGardenDecorated(bool changed)
        {
            if (changed) Say(Pick("garden_decorated", CharacterDialogue.GardenDecorated));
        }

        private void OnAdopted(Pet pet)
        {
            Say(Pick("pet_new", CharacterDialogue.PetArrived));
        }

        /// <summary>수확물을 선물 받았어요. back은 보답으로 드린 씨앗 (없으면 null)</summary>
        public void Thank(string item, PlantData back)
        {
            mongi.Hop();
            AudioManager.Play(SfxId.MongiHop);
            Say(KoreanJosa.Fill(Pick("gift", CharacterDialogue.Gift), item));
            if (back != null) Later(KoreanJosa.Fill(Pick("gift_back", CharacterDialogue.GiftBack), back.displayName), 0.3f);
        }

        private void OnDressed(bool changed)
        {
            if (changed) Say(Pick("dressed", CharacterDialogue.Dressed));
        }

        private void OnMongiDressed()
        {
            mongi.Hop();
            Say(Pick("mongi_dressed", CharacterDialogue.MongiDressed));
        }

        // ---------- 혼잣말 고르기 ----------

        private readonly List<string> keys = new List<string>();
        private readonly List<string[]> pools = new List<string[]>();
        private readonly List<int> weights = new List<int>();

        private void Add(string key, string[] pool, int weight)
        {
            if (pool == null || pool.Length == 0) return;
            keys.Add(key);
            pools.Add(pool);
            weights.Add(weight);
        }

        private string PickIdle()
        {
            if (UnityEngine.Random.value < 0.05f) return Pick("rare", CharacterDialogue.IdleRare);     // 아주 가끔 엉뚱한 말

            keys.Clear();
            pools.Clear();
            weights.Clear();
            int hour = DateTime.Now.Hour;
            Add("idle", Join(CharacterDialogue.Idle, CharacterDialogue.IdleMore), 4);
            Add("time" + TimeBucket(hour), TimeLines(hour), 3);
            Add("season", SeasonLines(), 2);
            if (PlayerProfile.HasMyName) Add("named", CharacterDialogue.IdleNamed, 4);
            else Add("no_name", CharacterDialogue.IdleNoName, 1);
            EmotionEntry today = EmotionRecords.Today;
            if (today != null) Add("today" + (int)today.Emotion, CharacterDialogue.IdleForEmotion(today.Emotion), 3);
            if (!VisitController.Active && pets != null && pets.Pets.Count > 0) Add("pets", CharacterDialogue.IdlePets, 2);
            AddWeather(hour);
            if (MeadowController.Active)
            {
                if (SeaTrip.Out) Add("boat", CharacterDialogue.IdleBoat, 60);
                if (WalkRest.Resting) Add("rest", CharacterDialogue.IdleRest, 24);
                else Add("walk", CharacterDialogue.IdleWalk, 7);
                if (!SeaTrip.Out && MeadowController.Instance.Nav.ToSea(player.position) < 13f) Add("sea", CharacterDialogue.IdleSea, 24);
            }
            else if (VisitController.Active) Add("visit", CharacterDialogue.IdleVisit, 14);
            else if (home != null && home.Inside) Add("room", CharacterDialogue.IdleRoom, 5);
            else if (!RestMode.On) AddGarden();      // 쉬어 가는 중이면 할 일 이야기는 하지 않아요

            int total = 0;
            foreach (int w in weights) total += w;
            int r = UnityEngine.Random.Range(0, total), pick = 0;
            while (r >= weights[pick]) r -= weights[pick++];
            return Pick(keys[pick], pools[pick]);
        }

        // 지금 정원 날씨에 어울리는 말. 시간과 어긋나는 말(한낮의 "저녁", 저녁의 "아침")은 빼요
        private void AddWeather(int hour)
        {
            if (GardenWeather.Instance == null) return;
            bool dark = DayLight.Night > 0.3f;
            EnvironmentId id = GardenWeather.Id;
            if (!dark && (id == EnvironmentId.FireflyForest || id == EnvironmentId.SunsetStars)) return;
            if (dark && (id == EnvironmentId.ClearMorning || id == EnvironmentId.FlowerDay)) return;
            List<string> fit = new List<string>();
            foreach (string s in CharacterDialogue.ForEnvironment(id))
            {
                if (s.Contains("아침") && hour >= 12) continue;
                if (s.Contains("저녁") && (hour < 17 || hour >= 22)) continue;
                fit.Add(s);
            }
            // 낮과 밤에 쓰는 말이 달라서 섞어 둔 순서도 따로 기억해요
            Add("env" + (int)id + "_" + fit.Count, fit.ToArray(), 3);
        }

        private void AddGarden()
        {
            int planted = 0, ready = 0, trees = 0;
            foreach (GardenPlots.Plot p in plots.All)
            {
                if (plots.HasPlant(p)) planted++;
                if (plants.IsReady(p)) ready++;
                if (plants.IsGrownTree(p)) trees++;
            }
            if (GuestbookServer.Instance.HasNew) Add("mail", CharacterDialogue.IdleMail, 6);
            if (ready > 0) Add("ready", CharacterDialogue.IdleHasReady, 2);
            if (trees > 0) Add("ready_tree", CharacterDialogue.IdleTreeReady, 2);
            if (ready > 0 || trees > 0) return;
            if (planted == 0) Add("no_plants", CharacterDialogue.IdleNoPlants, 2);
            else if (planted < plots.Count) Add("empty_plots", CharacterDialogue.IdleEmptyPlots, 1);
            else Add("growing", CharacterDialogue.IdleAllGrowing, 1);
        }

        private static int TimeBucket(int hour) { return hour < 5 || hour >= 22 ? 3 : hour < 11 ? 0 : hour < 18 ? 1 : 2; }

        private static string[] GreetingLines(int hour)
        {
            switch (TimeBucket(hour))
            {
                case 0: return CharacterDialogue.GreetingMorning;
                case 1: return CharacterDialogue.GreetingDay;
                case 2: return CharacterDialogue.GreetingEvening;
                default: return CharacterDialogue.GreetingNight;
            }
        }

        private static string[] TimeLines(int hour)
        {
            switch (TimeBucket(hour))
            {
                case 0: return CharacterDialogue.IdleMorning;
                case 1: return CharacterDialogue.IdleDay;
                case 2: return CharacterDialogue.IdleEvening;
                default: return CharacterDialogue.IdleNight;
            }
        }

        private static string[] SeasonLines()
        {
            int m = DateTime.Now.Month;
            return m >= 3 && m <= 5 ? CharacterDialogue.IdleSpring
                : m >= 6 && m <= 8 ? CharacterDialogue.IdleSummer
                : m >= 9 && m <= 11 ? CharacterDialogue.IdleAutumn
                : CharacterDialogue.IdleWinter;
        }

        private static string[] Join(string[] a, string[] b)
        {
            string[] r = new string[a.Length + b.Length];
            a.CopyTo(r, 0);
            b.CopyTo(r, a.Length);
            return r;
        }

        // 이름이 있으면 가끔 이름을 불러요
        private string Named(string key, string[] pool, string[] named, float chance)
        {
            return PlayerProfile.HasMyName && UnityEngine.Random.value < chance ? Pick("n_" + key, named) : Pick(key, pool);
        }

        // 섞어 둔 순서대로 꺼내서, 한 바퀴를 다 돌 때까지 같은 말이 다시 나오지 않아요
        private string Pick(string key, string[] pool)
        {
            List<int> bag;
            if (!bags.TryGetValue(key, out bag)) bags[key] = bag = new List<int>();
            if (bag.Count == 0)
            {
                for (int i = 0; i < pool.Length; i++) bag.Insert(UnityEngine.Random.Range(0, i + 1), i);
                if (bag.Count > 1 && pool[bag[bag.Count - 1]] == lastText) bag.Reverse();     // 방금 한 말은 뒤로
            }
            int at = bag[bag.Count - 1];
            bag.RemoveAt(bag.Count - 1);
            return lastText = pool[at];
        }

        // 마지막으로 연 때를 기억해서, 오랜만이면 true. 며칠인지는 세지도 말하지도 않아요
        private static bool StampLastOpen()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), before;
            bool back = long.TryParse(PlayerPrefs.GetString(LastOpenKey, ""), out before) && before > 0 && now - before >= BackAfterSeconds;
            PlayerPrefs.SetString(LastOpenKey, now.ToString());
            PlayerPrefs.Save();
            return back;
        }

        // ---------- 말하기 ----------

        /// <summary>하던 말을 멈추고 바로 말해요</summary>
        public void Say(string text)
        {
            lines.Clear();
            showing = null;
            greeted = true;
            lines.Enqueue(new Line { text = text });
            restBefore = 0f;
        }

        // 정원 일을 할 때의 한마디. 묻거나 이야기하는 중에는 끼어들지 않아요
        private void Chatter(string text)
        {
            if (showing != null && showing.onTap != null || lines.Count > 0 || Time.unscaledTime - lastChatter < ChatterGap) return;
            lastChatter = Time.unscaledTime;
            Say(text);
        }

        // 앞의 말이 끝난 뒤에 이어서 말해요. second면 첫 줄 바로 다음에 끼워요
        private void Later(string text, float wait, bool second = false)
        {
            Line line = new Line { text = text, wait = wait };
            if (!second || lines.Count < 2) { lines.Enqueue(line); return; }
            Line[] old = lines.ToArray();
            lines.Clear();
            lines.Enqueue(old[0]);
            lines.Enqueue(line);
            for (int i = 1; i < old.Length; i++) lines.Enqueue(old[i]);
        }

        private void TapBubble()
        {
            if (showing == null || closing) return;
            Action act = showing.onTap;
            closing = true;
            timeLeft = 0f;
            if (act != null) act();
        }

        private void LateUpdate()
        {
            if (cam == null || mongi == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool quiet = Quiet;

            if (showing == null)
            {
                fade.alpha = Mathf.MoveTowards(fade.alpha, 0f, dt / FadeSeconds);
                if (quiet) restBefore = 0f;
                else if (lines.Count > 0)
                {
                    restBefore += dt;
                    if (restBefore >= lines.Peek().wait) Show(lines.Dequeue());
                }
            }
            else
            {
                age += dt;
                timeLeft -= dt;
                if (quiet || timeLeft <= 0f) closing = true;
                fade.alpha = Mathf.MoveTowards(fade.alpha, closing ? 0f : 1f, dt / FadeSeconds);
                if (closing && fade.alpha <= 0f) { showing = null; restBefore = 0f; }
            }

            fade.blocksRaycasts = showing != null && !closing;
            if (fade.alpha > 0f) Place(dt, false);
        }

        private void Show(Line line)
        {
            showing = line;
            closing = false;
            greeted = true;
            age = 0f;
            if (line.onTap != null) PlayerProfile.MarkNamePrompted();

            label.text = Wrap(KoreanJosa.Fill(line.text, PlayerProfile.MyName));
            Vector2 size = new Vector2(label.preferredWidth, label.preferredHeight);
            bubble.sizeDelta = new Vector2(Mathf.Max(size.x, 180f * K) + PadX * 2f, size.y + PadTop + PadBottom);
            timeLeft = Mathf.Clamp(2.4f + line.text.Length * 0.09f, 4f, 8f) + (line.onTap != null ? 5f : 0f);
            mongi.LookAt(cam.transform.position, timeLeft);     // 화면 쪽을 보며 말해요
            fade.alpha = 0f;
            Place(0f, true);
        }

        // 낱말 가운데에서 끊기지 않게, 줄 길이가 비슷하도록 나눠요
        private string Wrap(string text)
        {
            float full = Width(text);
            if (full <= MaxTextWidth) return text;
            // 두 문장이면 문장 사이에서 나누는 게 가장 읽기 편해요
            int cut = text.IndexOfAny(new[] { '.', '?', '!' });
            if (cut > 0 && cut + 2 < text.Length && text[cut + 1] == ' ')
            {
                string first = text.Substring(0, cut + 1), rest = text.Substring(cut + 2);
                if (Width(first) <= MaxTextWidth && Width(rest) <= MaxTextWidth) return first + "\n" + rest;
            }
            int want = Mathf.CeilToInt(full / MaxTextWidth);
            string best = null;
            for (float limit = full / want; limit <= MaxTextWidth + 1f; limit += 20f * K)
            {
                int count;
                string s = Break(text, limit, out count);
                if (count <= want) return s;
                best = s;
            }
            int n;
            return best != null ? Break(text, MaxTextWidth, out n) : text;
        }

        private string Break(string text, float limit, out int count)
        {
            string done = "", row = "";
            count = 1;
            foreach (string word in text.Split(' '))
            {
                string longer = row == "" ? word : row + " " + word;
                if (row != "" && Width(longer) > limit)
                {
                    done += row + "\n";
                    row = word;
                    count++;
                }
                else row = longer;
            }
            return done + row;
        }

        private float Width(string text)
        {
            return label.cachedTextGeneratorForLayout.GetPreferredWidth(text, label.GetGenerationSettings(Vector2.zero)) / label.pixelsPerUnit;
        }

        // ---------- 자리 잡기 ----------

        // 몽이 머리 위에 붙어 다니고, 화면 밖으로 나가거나 내 캐릭터를 가리지 않아요
        private void Place(float dt, bool snap)
        {
            Bounds body = mongi.Body;
            Vector2 head, me;
            if (!ToCanvas(new Vector3(body.center.x, body.max.y + 0.05f, body.center.z), out head)) return;
            Vector2 size = bubble.sizeDelta;
            float goal = 0f;
            if (player != null && ToCanvas(player.position + Vector3.up * 0.8f, out me) && me.y > head.y - 10f && Mathf.Abs(me.x - head.x) < size.x * 0.5f + 60f)
                goal = (me.x < head.x ? 1f : -1f) * Mathf.Max(0f, size.x * 0.5f - 100f * K);
            side = snap ? goal : Mathf.Lerp(side, goal, 1f - Mathf.Exp(-6f * dt));

            Rect r = canvasRect.rect;
            Vector2 at = new Vector2(head.x + side, head.y + 26f * K);
            at.x = Mathf.Clamp(at.x, r.xMin + size.x * 0.5f + 30f, r.xMax - size.x * 0.5f - 30f);
            at.y = Mathf.Clamp(at.y, r.yMin + 420f, r.yMax - size.y - 420f);
            bubble.anchoredPosition = at;
            tail.anchoredPosition = new Vector2(Mathf.Clamp(head.x - at.x, -size.x * 0.5f + 96f * K, size.x * 0.5f - 96f * K), 24f * K);

            float pop = Accessibility.ReduceMotion ? 1f : 1f - 0.16f * Mathf.Exp(-age * 9f) * Mathf.Cos(age * 16f);
            bubble.localScale = new Vector3(pop, pop, 1f);
        }

        private bool ToCanvas(Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            Vector3 s = cam.WorldToScreenPoint(world);
            return s.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, s, null, out local);
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            canvasRect = canvas;
            bubble = NewRect("Bubble", canvas);
            bubble.anchorMin = bubble.anchorMax = new Vector2(0.5f, 0.5f);
            bubble.pivot = new Vector2(0.5f, 0f);
            Image bg = bubble.gameObject.AddComponent<Image>();
            SetSliced(bg, bubbleSprite, 2f / K);
            bg.raycastPadding = Vector4.one * -24f;     // 작아도 손가락으로 누르기 쉽게
            Button b = bubble.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(TapBubble);
            fade = bubble.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 0f;
            fade.blocksRaycasts = false;

            tail = NewRect("Tail", bubble);
            tail.anchorMin = tail.anchorMax = new Vector2(0.5f, 0f);
            tail.pivot = new Vector2(0.5f, 1f);
            tail.sizeDelta = new Vector2(64f, 48f) * K;
            Image t = tail.gameObject.AddComponent<Image>();
            t.sprite = tailSprite;
            t.raycastTarget = false;

            label = MakeText("Text", bubble, Mathf.RoundToInt(40f * K), TextAnchor.MiddleCenter);
            Fill(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(PadX, PadBottom);
            label.rectTransform.offsetMax = new Vector2(-PadX, -PadTop);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;      // 줄은 Wrap에서 나눠요
            FontLook.Lines(label, 1.05f);
        }
    }
}
