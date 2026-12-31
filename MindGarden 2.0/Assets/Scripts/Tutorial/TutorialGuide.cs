using System;
using System.Collections;
using UnityEngine;

namespace MindGarden
{
    // 튜토리얼을 진행해요. 말하는 이는 몽이예요. 문구는 아래에 모여 있어요.
    //  - 처음 켰을 때: 이야기 네 장면 → 밭 놓기 → 집 자리 → 돌길 → 민들레 심기·물주기·수확 → 화면 안내 → 선물로 받은 햇살로 옷 골라 보기
    //  - 처음 집에 들어왔을 때: 방 꾸미기와 반려동물 안내 (한 번만)
    //  - 시간제한도 점수도 없어요. 언제든 [건너뛰기]를 누를 수 있고, [설정 > 안내]에서 다시 볼 수 있어요.
    //  - 이야기 장면은 그림 대신 진짜 정원을 카메라로 비춰요 (Film).
    public class TutorialGuide : MonoBehaviour
    {
        [SerializeField] private TutorialUI ui;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private GardenDecorEditor decor;
        [SerializeField] private SeedPickerUI picker;
        [SerializeField] private HomeController home;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private MongiTalkUI talk;
        [SerializeField] private PetUI petUi;
        [SerializeField] private PetKeeper pets;

        // ---------- 문구 ----------

        private static readonly string[] StoryTexts =
        {
            "아주 오래전, 이 땅에는\n작은 정원이 하나 있었어요.\n\n누군가 매일 돌봐 주던\n따뜻한 곳이었죠.",
            "그런데 어느 날부터\n정원지기가 오지 않았어요.\n\n정원은 시들었다기보다\n조용히 쉬고 있었다고 해요.",
            "그 땅 아래에서 두더지 몽이가\n오랫동안 기다렸어요.\n\n서두르지 않아도 되는 사람이\n찾아오기를요.",
            "그리고 오늘, 당신이 왔어요.\n\n\"어서 와요! 여긴 천천히 해도 되는 곳이에요.\n같이 정원을 다시 깨워 볼까요?\"",
        };

        private const string PlotsMore = "잘했어요! 더 놓아도 좋고,\n[완료]를 누르면 다음으로 넘어가요.";
        private const string HouseText = "이번에는 집이에요.\n옮기고 싶으면 집을 누른 다음 밝은 칸을 눌러 보세요.";
        private const string PathText = "돌길을 놓아 볼까요?\n밝은 칸을 누르면 한 칸씩 깔려요.";
        private const string PathMore = "예쁜 길이 생겼어요!\n더 놓아도 좋고, 다 되면 [완료]를 눌러 주세요.";
        private const string PlantText = "빛나는 밭을 톡 눌러 보세요.\n민들레를 심어 볼 거예요.";
        private const string SeedText = "민들레 씨앗을 톡 눌러 주세요.";
        private const string WaterText = "심은 자리를 다시 눌러서\n물을 줘 보세요. 한 번이면 충분해요.";
        private const string HarvestText = "와, 벌써 다 자랐어요!\n민들레를 톡 눌러서 거둬 보세요.";
        private const string GrowText = "이번 민들레는 특별히 빨리 자랐어요.\n식물은 원래 몇 시간에 걸쳐 천천히 자라요.\n앱을 꺼 둔 동안에도 자라니까\n기다리지 않아도 괜찮아요.";
        private const string SunText = "물을 주거나 수확하면 햇살이 모여요.\n씨앗과 가구, 옷을 만날 때 쓸 수 있어요.\n모자라도 불이익은 없어요.";
        private const string MenuText = "정원을 가꾸고 꾸미는 메뉴예요.\n남은 밭을 놓거나 집을 옮기는 건\n[정원 가꾸기]에서 언제든 할 수 있어요.";
        private const string CareText = "마음을 돌보고 싶을 때는 여기예요.\n일기를 쓰고, 위로 카드를 뽑고,\n천천히 숨을 골라 보세요.";
        private const string OutText = "저와 산책을 나가거나\n친구 정원에 놀러 갈 수도 있어요.";
        private const string MoodText = "마음이 무거운 날엔\n지금 기분을 살짝 알려 주세요.\n기록은 이 기기에만 저장돼요.\n안 해도 괜찮아요. 저는 여기 있을게요.";
        private const string DressText = "처음 오신 선물로 햇살을 조금 모아 뒀어요.\n[꾸미기]에서 마음에 드는 옷을\n하나 골라 볼까요? 입어 보는 건 공짜예요.";
        private const string SkipToast = "[설정 > 안내]에서 언제든\n다시 볼 수 있어요.";

        private const string RoomText = "여기가 우리 집이에요.\n서두를 것 없이 천천히 둘러봐요.";
        private const string RoomDecorText = "[방 꾸미기]에서 가구를 놓을 수 있어요.\n마음에 안 들면 언제든 옮겨도 돼요.";
        private const string RoomPetFirst = "[반려동물]에서 함께 지낼 친구를\n만날 수 있어요. 첫 친구는 무료예요.";
        private const string RoomPetMore = "[반려동물]에서 새 친구를 만날 수 있어요.\n마음이 내킬 때 들러 보세요.";

        // ---------- 진행 ----------

        private static readonly Vector3 PlayerSpot = new Vector3(-0.28f, 0f, -1.2f), MongiSpot = new Vector3(-0.7f, 0f, -0.55f);
        private const float AfterAction = 1f;       // 한 일의 결과를 잠깐 보여 주는 시간

        private Coroutine running;
        private bool first, storyOnly, next, pass, done, planted, watered, harvested;
        private int step, steps;

        private void OnEnable()
        {
            ui.Next += OnNext;
            ui.Pass += OnPass;
            ui.Skip += OnSkip;
            TutorialState.DoneClicked += OnDone;
            plants.Planted += OnPlanted;
            plants.Watered += OnWatered;
            plants.Harvested += OnHarvested;
            home.InsideChanged += OnHome;
        }

        private void OnDisable()
        {
            ui.Next -= OnNext;
            ui.Pass -= OnPass;
            ui.Skip -= OnSkip;
            TutorialState.DoneClicked -= OnDone;
            plants.Planted -= OnPlanted;
            plants.Watered -= OnWatered;
            plants.Harvested -= OnHarvested;
            home.InsideChanged -= OnHome;
        }

        private void OnNext() { next = true; }
        private void OnPass() { pass = true; }
        private void OnDone() { done = true; }
        private void OnPlanted(PlantData p) { planted = true; }
        private void OnWatered(int sunshine) { watered = true; }
        private void OnHarvested(PlantData p) { harvested = true; }

        private void Start()
        {
            TitleUI.WhenDone(() => { if (TutorialState.Due) Begin(true, false); });
        }

        /// <summary>설정에서 다시 보기. onlyStory면 이야기만</summary>
        public void Replay(bool onlyStory)
        {
            if (running != null) return;
            if (home.Inside)
            {
                picker.Toast("정원으로 나가면 볼 수 있어요.");
                return;
            }
            Begin(false, onlyStory);
        }

        private void Begin(bool isFirst, bool onlyStory)
        {
            first = isFirst;
            storyOnly = onlyStory;
            if (first)
            {
                ProgressStore.Data.tutorialState = 1;
                ProgressStore.Save();
            }
            running = StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            TutorialState.Set(TutorialStage.Story);
            ui.ShowOnly(u => false);
            yield return null;          // 정원 지도와 물건이 모두 준비된 다음에
            yield return Story();
            if (storyOnly) { Finish(false); yield break; }

            bool layout = first && plots.Count < TutorialState.FirstPlots;
            GardenPlots.Plot empty = FindEmpty();
            steps = (layout ? 3 : 0) + (layout || empty != null ? 3 : 0) + (first ? 7 : 6);
            step = 0;
            if (layout) yield return Layout();
            if (layout || empty != null) yield return Dandelion();
            yield return Tour();
            if (!first) { Finish(false); yield break; }

            // 처음이면 선물로 받은 햇살로 옷을 골라 보게 해요. 다음에 해도 괜찮아요
            next = pass = false;
            ui.Say(new TutorialView { text = DressText, progress = Count(), top = 900f, keep = 290f, dim = true, spots = new[] { "slot_2" }, next = "옷 보러 가기", pass = "다음에" });
            while (!next && !pass) yield return null;
            bool dress = next;
            Finish(false);
            if (!dress) yield break;
            AvatarUI avatar = FindAnyObjectByType<AvatarUI>();
            if (avatar != null) avatar.Open();
        }

        // ---------- 이야기 ----------

        private IEnumerator Story()
        {
            WalkMap map = WalkMap.Current;
            mover.Warp(map != null ? map.NearestFree(PlayerSpot) : PlayerSpot, 180f);
            mongi.Warp(map != null ? map.NearestFree(MongiSpot) : MongiSpot, 180f);
            for (int i = 0; i < StoryTexts.Length; i++)
            {
                next = false;
                ui.Story(StoryTexts[i], i == StoryTexts.Length - 1 ? "좋아요" : "다음", (i + 1) + " / " + StoryTexts.Length);
                for (float t = 0f; !next; t += Time.unscaledDeltaTime)
                {
                    Film(i, Accessibility.ReduceMotion ? 0f : t);
                    yield return null;
                }
            }
            rig.EndFilm();
            ui.Hide();
        }

        // 장면마다 카메라가 비추는 곳. 숫자는 바라보는 자리, 옆으로 돈 각도, 내려다보는 각도, 거리(미터)
        private void Film(int cut, float t)
        {
            float slow = 1f - Mathf.Exp(-t * 0.08f);        // 처음에는 천천히 움직이다가 멈춰요
            switch (cut)
            {
                case 0: rig.Film(new Vector3(0f, 0.5f, 0.8f), -18f + 26f * slow, 34f, 26f - 3f * slow); break;
                case 1: rig.Film(new Vector3(-1.8f + 1.4f * slow, 0.3f, 0.3f), 28f, 14f, 4.6f); break;
                case 2:
                    rig.Film(mongi.Body.center, 20f - 8f * slow, 13f, 2.5f - 0.3f * slow);
                    mongi.LookAt(rig.CameraPosition, 0.5f);
                    break;
                default:
                    Vector3 middle = (mover.transform.position + mongi.transform.position) * 0.5f + Vector3.up * 0.42f;
                    rig.Film(middle, 6f - 6f * slow, 14f, 3.9f);
                    mongi.LookAt(rig.CameraPosition, 0.5f);
                    break;
            }
        }

        // ---------- 밭, 집, 돌길 ----------

        private IEnumerator Layout()
        {
            ui.ShowOnly(u => u is GardenEditUI);
            TutorialState.Set(TutorialStage.Plots);
            editor.Only = GardenPlotEditor.Part.Plots;
            editor.Enter();
            ui.Say(new TutorialView { text = " ", progress = Count(), top = 24f });
            for (done = false; !done; )
            {
                ui.SetText(plots.Count >= TutorialState.FirstPlots ? PlotsMore
                    : "밝은 칸을 눌러 밭을 " + TutorialState.FirstPlots + "칸 이상 놓아 보세요. (" + plots.Count + "/" + TutorialState.FirstPlots + ")\n처음에는 " + plots.MaxPlots + "칸까지 놓을 수 있어요.");
                yield return null;
            }

            editor.Only = GardenPlotEditor.Part.House;
            TutorialState.Set(TutorialStage.House);
            ui.Say(new TutorialView { text = HouseText, progress = Count(), top = 24f });
            for (done = false; !done; ) yield return null;
            editor.Exit();

            TutorialState.Set(TutorialStage.Path);
            ui.ShowOnly(u => u is DecorUI || u is ConfirmUI);
            decor.Enter();
            decor.Pick(decor.Furniture.Shop.Catalog_Find("furn_stonepath"));
            ui.Say(new TutorialView { text = PathText, progress = Count(), top = 24f });
            int before = CountPaths();
            while (decor.IsActive)
            {
                ui.SetText(CountPaths() > before ? PathMore : PathText);
                yield return null;
            }
        }

        private static int CountPaths()
        {
            int n = 0;
            foreach (PlacedFurniture p in ProgressStore.Data.shop.placed) if (p.id == "furn_stonepath") n++;
            return n;
        }

        // ---------- 민들레 ----------

        private IEnumerator Dandelion()
        {
            ui.ShowOnly(u => u is SunshineUI || u is SeedPickerUI || u is ConfirmUI);
            if (plants.Seeds.GetSeeds(TutorialState.FirstPlant) <= 0) plants.Seeds.AddSeeds(TutorialState.FirstPlant, 1);

            // 심기
            TutorialState.Target = null;
            TutorialState.Set(TutorialStage.Plant);
            planted = pass = false;
            ui.Say(new TutorialView { text = PlantText, progress = Count(), top = 160f, pass = "넘어가기", plot = () => GardenUIBase.AnyWindowOpen ? null : Nearest() });
            while (!planted && !pass)
            {
                ui.SetText(GardenUIBase.AnyWindowOpen ? SeedText : PlantText);
                yield return null;
            }
            if (!planted) { StopWalking(); step += 2; yield break; }
            yield return new WaitForSecondsRealtime(AfterAction);

            // 물주기: 한 번이면 바로 다 자라요
            TutorialState.Set(TutorialStage.Water);
            watered = pass = false;
            ui.Say(new TutorialView { text = WaterText, progress = Count(), top = 160f, pass = "넘어가기", plot = () => TutorialState.Target });
            while (!watered && !pass) yield return null;
            if (!watered) { StopWalking(); step += 1; yield break; }
            plants.Ripen(TutorialState.Target);
            yield return new WaitForSecondsRealtime(AfterAction);

            // 수확
            TutorialState.BonusSeed = first;
            TutorialState.Set(TutorialStage.Harvest);
            harvested = pass = false;
            ui.Say(new TutorialView { text = HarvestText, progress = Count(), top = 160f, pass = "넘어가기", plot = () => TutorialState.Target });
            while (!harvested && !pass) yield return null;
            TutorialState.BonusSeed = false;
            StopWalking();
            ui.Hide();
            if (harvested) yield return new WaitForSecondsRealtime(1.6f);
        }

        private GardenPlots.Plot FindEmpty()
        {
            foreach (GardenPlots.Plot p in plots.All) if (!plots.HasPlant(p)) return p;
            return null;
        }

        // 내 캐릭터에게서 가장 가까운 빈 밭
        private GardenPlots.Plot Nearest()
        {
            GardenPlots.Plot best = null;
            float far = float.MaxValue;
            foreach (GardenPlots.Plot p in plots.All)
            {
                if (plots.HasPlant(p)) continue;
                float d = (GardenPlots.CellCenter(p.cell) - mover.transform.position).sqrMagnitude;
                if (d < far) { far = d; best = p; }
            }
            return best;
        }

        private void StopWalking()
        {
            picker.Close();
            mover.Warp(mover.transform.position, mover.transform.eulerAngles.y);
        }

        // ---------- 화면 안내 ----------

        private IEnumerator Tour()
        {
            ui.ShowOnly(u => true);
            TutorialState.Set(TutorialStage.Info);
            yield return Info(GrowText, 420f, 300f);
            yield return Info(SunText, 270f, 300f, "sunshine");
            yield return Info(MenuText, 900f, 290f, "menu");
            yield return Info(CareText, 560f, 860f, "side_Journal", "side_Cards", "side_Breathe");
            yield return Info(OutText, 640f, 680f, "side_Friends", "side_Walk");
            yield return Info(MoodText, 270f, 300f, "mood");
        }

        // top: 말풍선이 위에서부터 내려온 거리, keep: 아래에 꼭 비워 둘 높이
        private IEnumerator Info(string text, float top, float keep, params string[] spots)
        {
            next = false;
            ui.Say(new TutorialView { text = text, progress = Count(), top = top, keep = keep, dim = true, spots = spots, next = step == steps ? "시작할게요" : "다음" });
            while (!next) yield return null;
        }

        private string Count() { return ++step + " / " + steps; }

        // ---------- 마치기 ----------

        private void OnSkip()
        {
            if (running == null) return;
            StopAllCoroutines();
            Finish(true);
        }

        private void Finish(bool skipped)
        {
            running = null;
            bool room = TutorialState.Stage == TutorialStage.Room;
            TutorialState.Set(TutorialStage.None);
            TutorialState.Target = null;
            TutorialState.BonusSeed = false;
            rig.EndFilm();
            editor.Exit();
            ui.Hide();
            ui.ShowOnly(u => true);
            if (room)
            {
                ProgressStore.Data.roomTutorialDone = true;
                ProgressStore.Save();
                return;
            }
            decor.Exit();
            StopWalking();
            if (first)
            {
                FillPlots();
                ProgressStore.Data.tutorialState = 2;
                ProgressStore.Save();
            }
            if (skipped) picker.Toast(SkipToast);
            talk.AfterTutorial(first);
        }

        // 건너뛰어도 바로 심어 볼 수 있게 밭 4칸은 놓아 둬요
        private void FillPlots()
        {
            Vector2Int me = GardenPlots.CellOf(mover.transform.position);
            while (plots.Count < TutorialState.FirstPlots)
            {
                Vector2Int want = new Vector2Int(2 + plots.Count % 2, -2 + plots.Count / 2), best = want;
                int far = int.MaxValue;
                for (int x = -GardenPlots.HalfCells; x < GardenPlots.HalfCells; x++)
                    for (int z = -GardenPlots.HalfCells; z < GardenPlots.HalfCells; z++)
                    {
                        Vector2Int c = new Vector2Int(x, z);
                        int d = (c - want).sqrMagnitude;
                        if (d >= far || (c - me).sqrMagnitude <= 2 || !plots.CanPlace(c)) continue;
                        far = d;
                        best = c;
                    }
                if (far == int.MaxValue || !plots.TryPlace(best)) break;
            }
        }

        // ---------- 처음 집에 들어왔을 때 ----------

        private void OnHome()
        {
            if (home.Inside && running == null && !ProgressStore.Data.roomTutorialDone) running = StartCoroutine(Room());
        }

        private IEnumerator Room()
        {
            TutorialState.Set(TutorialStage.Room);
            while (home.IsMoving) yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
            step = 0;
            steps = 3;
            next = false;
            ui.Say(new TutorialView { text = RoomText, progress = Count(), top = 420f, keep = 300f, dim = true, next = "다음" });
            while (!next) yield return null;
            next = false;
            ui.Say(new TutorialView { text = RoomDecorText, progress = Count(), top = 900f, keep = 270f, dim = true, spots = new[] { "slot_0" }, next = "다음" });
            while (!next) yield return null;
            next = pass = false;
            ui.Say(new TutorialView { text = pets.Pets.Count > 0 ? RoomPetMore : RoomPetFirst, progress = Count(), top = 900f, keep = 270f, dim = true, spots = new[] { "slot_3" }, next = "친구 만나기", pass = "다음에" });
            while (!next && !pass) yield return null;
            bool meet = next;
            Finish(false);
            if (meet) petUi.OpenAdopt();
        }
    }
}
