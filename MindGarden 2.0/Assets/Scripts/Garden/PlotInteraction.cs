using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 밭을 톡 누르면 내 캐릭터가 밭 옆으로 걸어가고, 도착하면 할 일을 해요.
    //  - 빈 밭: 씨앗 고르기 창
    //  - 자라는 밭: 물주기
    //  - 다 자란 밭: 수확
    //  - 다 자란 나무: 정원으로 옮겨 심기 안내
    // 몽이를 톡 누르면 몽이가 말을 하고, 꾹 누르면 내 이름을 정할 수 있어요.
    // 반려동물을 톡 누르면 프로필이 열려요 (정원과 방 모두).
    // 화면 아래의 [모두 거두기], [다시 심기], [모두 물 주기]는 QuickCareUI가 여기로 부탁해요.
    // 밭을 꾹 누르면 걸어가지 않고 식물 정보만 보여 줘요. 정원에 심은 나무도 볼 수 있어요.
    public class PlotInteraction : MonoBehaviour
    {
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private SeedPickerUI picker;
        [SerializeField] private PlayerActions actions;
        [SerializeField] private GardenFx fx;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private GardenTrees trees;
        [SerializeField] private PlantInfoUI info;
        [SerializeField] private MongiTalkUI mongi;
        [SerializeField] private HomeController home;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private PetUI petUi;
        [SerializeField] private MeadowController walk;
        [SerializeField] private VisitController visit;
        [SerializeField] private Mailbox mailbox;
        [SerializeField] private RareSeedUI rare;
        [SerializeField] private GuestUI guests;
        [SerializeField] private MemoryTreeUI memory;
        [Tooltip("나무 아래 벤치")]
        [SerializeField] private WalkRest bench;
        [Tooltip("밭 가운데에서 이만큼 떨어져 서요 (미터)")]
        [SerializeField] private float standDistance = 0.78f;

        private static readonly string[] StageNames = { "씨앗", "새싹", "성장", "완성" };
        private readonly List<Vector3> path = new List<Vector3>();

        private void OnEnable()
        {
            if (mover != null) { mover.TapHandler = OnTap; mover.HoldHandler = OnHold; }
            if (plants != null) plants.Completed += OnCompleted;
            if (editor != null) editor.Transplanted += OnTransplanted;
        }

        private void OnDisable()
        {
            if (mover != null) { mover.TapHandler = null; mover.HoldHandler = null; }
            if (plants != null) plants.Completed -= OnCompleted;
            if (editor != null) editor.Transplanted -= OnTransplanted;
        }

        // ---------- 한꺼번에 돌보기 ----------

        private const float RememberSeconds = 90f;      // 거둔 자리를 기억해 두는 시간

        private readonly Dictionary<int, PlantData> reaped = new Dictionary<int, PlantData>();      // 방금 거둔 밭 → 있던 식물
        private readonly List<GardenPlots.Plot> ready = new List<GardenPlots.Plot>(), thirsty = new List<GardenPlots.Plot>(), again = new List<GardenPlots.Plot>();
        private readonly List<PlantData> againWith = new List<PlantData>();
        private float reapedAt;

        public int ReadyCount { get { return ready.Count; } }
        public int ThirstyCount { get { return thirsty.Count; } }
        public int AgainCount { get { return again.Count; } }

        /// <summary>지금 한꺼번에 돌볼 수 있는 때인지 (정원에 서 있고, 다른 일을 하지 않을 때)</summary>
        public bool CanCare
        {
            get
            {
                return !TutorialState.Running && !TitleUI.Showing && !MeadowController.Active && !VisitController.Active
                    && !home.Inside && !home.IsMoving && !editor.IsBusy && !actions.IsPlaying && !mover.InputLocked && !GardenUIBase.AnyWindowOpen;
            }
        }

        /// <summary>거둘 밭, 목마른 밭, 다시 심을 밭을 새로 세요</summary>
        public void CountPlots()
        {
            ready.Clear();
            thirsty.Clear();
            again.Clear();
            againWith.Clear();
            foreach (GardenPlots.Plot p in plots.All)
            {
                if (plants.IsReady(p)) ready.Add(p);
                else if (plants.IsThirsty(p)) thirsty.Add(p);
            }
            if (reaped.Count == 0) return;
            if (Time.unscaledTime - reapedAt > RememberSeconds) { reaped.Clear(); return; }
            Dictionary<string, int> left = new Dictionary<string, int>();       // 씨앗이 모자라면 있는 만큼만
            foreach (KeyValuePair<int, PlantData> kv in reaped)
            {
                GardenPlots.Plot p = plots.ByIndex(kv.Key);
                if (p == null || plots.HasPlant(p)) continue;
                int n;
                if (!left.TryGetValue(kv.Value.id, out n)) n = plants.Seeds.GetSeeds(kv.Value.id);
                left[kv.Value.id] = n - 1;
                if (n <= 0) continue;
                again.Add(p);
                againWith.Add(kv.Value);
            }
        }

        private void Remember(GardenPlots.Plot plot, PlantData plant)
        {
            if (TutorialState.Running || plant == null) return;
            if (Time.unscaledTime - reapedAt > RememberSeconds) reaped.Clear();
            reaped[plot.index] = plant;
            reapedAt = Time.unscaledTime;
        }

        public void HarvestAll()
        {
            CountPlots();
            GoCare(ready, false, HarvestReady);
        }

        public void WaterAll()
        {
            CountPlots();
            GoCare(thirsty, true, WaterThirsty);
        }

        public void PlantAgain()
        {
            CountPlots();
            GoCare(again, false, PlantReaped);
        }

        // 가장 가까운 밭 옆으로 가서 한 번만 움직이면, 나머지 밭까지 차례로 돌봐요
        private void GoCare(List<GardenPlots.Plot> list, bool water, System.Action act)
        {
            if (!CanCare || list.Count == 0) return;
            SortByMe(list);
            int tries = Mathf.Min(list.Count, 6);
            for (int i = 0; i < tries; i++)
            {
                Vector3 center = GardenPlots.CellCenter(list[i].cell), stand;
                if (!FindStand(center, out stand)) continue;
                mover.WalkTo(stand, center, () => Care(center, water, act));
                return;
            }
            Care(GardenPlots.CellCenter(list[0].cell), water, act);      // 길이 막혔으면 선 자리에서
        }

        private void Care(Vector3 center, bool water, System.Action act)
        {
            if (water) actions.Water(center, act); else actions.Harvest(center, act);
        }

        private void SortByMe(List<GardenPlots.Plot> list)
        {
            Vector3 me = mover.transform.position;
            list.Sort((a, b) => (GardenPlots.CellCenter(a.cell) - me).sqrMagnitude.CompareTo((GardenPlots.CellCenter(b.cell) - me).sqrMagnitude));
        }

        private static float StepOf(int count) { return Mathf.Min(0.08f, 1.2f / Mathf.Max(1, count)); }

        private void HarvestReady()
        {
            CountPlots();       // 걸어오는 동안 바뀌었을 수 있어요
            SortByMe(ready);
            foreach (GardenPlots.Plot p in ready)
            {
                int stage;
                Remember(p, plants.PlantAt(p, out stage));
            }
            float step = StepOf(ready.Count);
            List<Vector3> at = Centers(ready);
            List<GardenPlants.HarvestResult> got = plants.HarvestMany(ready, step);
            if (got.Count == 0) return;
            StartCoroutine(Wave(at, step, false));

            List<string> names = new List<string>();
            List<int> amounts = new List<int>();
            int sun = 0, seeds = 0;
            List<PlantData> found = new List<PlantData>();
            foreach (GardenPlants.HarvestResult r in got)
            {
                int i = names.IndexOf(r.itemName);
                if (i < 0) { names.Add(r.itemName); amounts.Add(r.amount); }
                else amounts[i] += r.amount;
                sun += r.sunshine;
                seeds += r.seeds;
                if (r.rare == null) continue;
                found.Add(r.rare);
                if (r.rareFirst) rare.Open(r.rare, at[Mathf.Min(found.Count, at.Count) - 1], false, at.Count * step + 0.35f);
            }
            string text = names[0] + " " + amounts[0] + "개";
            if (names.Count == 2) text += ", " + names[1] + " " + amounts[1] + "개";
            else if (names.Count > 2) text = names[0] + " 등 " + names.Count + "가지를";
            picker.Toast(text + (names.Count > 2 ? " 거뒀어요!" : " 수확!") + "\n햇살 +" + sun + ", 씨앗 +" + seeds + (found.Count == 0 ? "" : found.Count == 1 ? "\n" + found[0].displayName + " 씨앗도 나왔어요!" : "\n특별한 씨앗도 " + found.Count + "개 나왔어요!"));
        }

        private void WaterThirsty()
        {
            CountPlots();
            SortByMe(thirsty);
            List<Vector3> at = Centers(thirsty);
            int got = plants.WaterMany(thirsty);
            if (got == 0) return;
            StartCoroutine(Wave(at, StepOf(at.Count), true));
            picker.Toast("밭 " + at.Count + "칸에 물을 줬어요. 햇살 +" + got);
        }

        private void PlantReaped()
        {
            CountPlots();
            int n = plants.PlantMany(again, againWith);
            reaped.Clear();
            if (n > 0) picker.Toast("거둔 자리에 같은 씨앗 " + n + "개를 다시 심었어요.");
        }

        private static List<Vector3> Centers(List<GardenPlots.Plot> list)
        {
            List<Vector3> at = new List<Vector3>();
            foreach (GardenPlots.Plot p in list) at.Add(GardenPlots.CellCenter(p.cell));
            return at;
        }

        // 가까운 밭부터 차례로 물방울이나 반짝이가 번져요
        private IEnumerator Wave(List<Vector3> at, float step, bool water)
        {
            foreach (Vector3 c in at)
            {
                if (water)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 r = Random.insideUnitCircle * 0.3f;
                        fx.Water(c + new Vector3(r.x, 1.1f, r.y), c + new Vector3(r.x, 0.1f, r.y), 3);
                    }
                }
                fx.Sparkle(c + Vector3.up * 0.4f, water ? 5 : 10, water ? new Color(1f, 0.9f, 0.45f, 1f) : new Color(1f, 0.86f, 0.36f, 1f));
                yield return new WaitForSeconds(step);
            }
        }

        // 화면에서 누른 밭 (그 위의 식물을 눌러도 돼요)
        private GardenPlots.Plot FindPlot(Ray ray, out float best)
        {
            GardenPlots.Plot hit = null;
            best = float.MaxValue;
            foreach (GardenPlots.Plot p in plots.All)
            {
                Vector3 c = GardenPlots.CellCenter(p.cell);
                float d;
                Bounds bed = new Bounds(c + Vector3.up * 0.08f, new Vector3(1f, 0.16f, 1f));
                if (bed.IntersectRay(ray, out d) && d < best) { best = d; hit = p; }

                float h = plants.HeightAt(p);
                if (h <= 0.2f) continue;
                Bounds body = new Bounds(c + Vector3.up * (h * 0.5f), new Vector3(0.6f, h, 0.6f));
                if (body.IntersectRay(ray, out d) && d < best) { best = d; hit = p; }
            }
            return hit;
        }

        // 몽이를 눌렀는지 (앞에 있는 식물에 가려졌으면 식물이 먼저예요)
        private bool OnMongi(Ray ray, float plantDistance)
        {
            float d;
            return mongi != null && mongi.Hit(ray, out d) && d < plantDistance;
        }

        private bool PokeMongi()
        {
            mongi.Poke();
            return true;
        }

        // 꾹 누르기: 정보 창을 띄웠으면 true
        private bool OnHold(Ray ray)
        {
            if (TutorialState.Strolling) return false;      // 튜토리얼: 꾹 눌러 뛰어 보는 중
            if (TutorialState.Running) return true;
            float far;
            if (MeadowController.Active || VisitController.Active)
            {
                if (!OnMongi(ray, float.MaxValue)) return false;
                mongi.AskName();
                return true;
            }
            GardenPlots.Plot plot = FindPlot(ray, out far);
            if (OnMongi(ray, far)) { mongi.AskName(); return true; }
            if (home != null && home.Inside) return false;
            if (plot != null)
            {
                Vector3 above = GardenPlots.CellCenter(plot.cell) + Vector3.up * (Mathf.Max(0.3f, plants.HeightAt(plot)) + 0.12f);
                int stage;
                PlantData plant = plants.PlantAt(plot, out stage);
                if (plant != null) info.ShowPlant(plant, stage, plants.ProgressAt(plot), above);
                else info.ShowEmpty(above);
                return true;
            }
            GardenTrees.Tree tree = trees.Hit(ray);
            PlantData kind = trees.PlantOf(tree);
            if (kind == null) return false;
            info.ShowTree(kind, GardenPlots.CellCenter(tree.Cell) + Vector3.up * 2.05f);
            return true;
        }

        // 톡 누르기: 밭을 눌렀으면 true
        private bool OnTap(Ray ray)
        {
            float far;
            float petFar;
            if (TutorialState.Strolling) return false;      // 튜토리얼: 땅을 눌러 걸어 보는 중
            if (TutorialState.Running)          // 튜토리얼: 지금 돌볼 밭만 누를 수 있어요
            {
                GardenPlots.Plot p = FindPlot(ray, out far);
                if (p == null || !TutorialState.Allows(p, plots.HasPlant(p))) return true;
                TutorialState.Target = p;
                WalkTo(p);
                return true;
            }
            if (VisitController.Active)         // 친구 정원: 구경만 해요
            {
                pets.Hit(ray, out petFar);
                if (OnMongi(ray, petFar)) { mongi.Poke(); return true; }
                if (!visit.IsMoving && mailbox.OnTap(ray, petFar)) return true;
                return visit.OnTap(ray);
            }
            if (MeadowController.Active)        // 산책 중: 친구들과 돌아가는 문만 눌러요
            {
                Pet buddy = pets.Hit(ray, out petFar);
                if (OnMongi(ray, petFar)) { mongi.Poke(); return true; }
                if (buddy != null) { petUi.OpenProfile(buddy); return true; }
                return walk.OnTap(ray, float.MaxValue);
            }
            if (WalkRest.Resting && bench != null) return OnMongi(ray, float.MaxValue) ? PokeMongi() : bench.OnTap(ray);      // 앉아 쉬는 중: 몽이를 누르거나 일어나기만 해요
            GardenPlots.Plot hit = FindPlot(ray, out far);
            Pet pet = pets.Hit(ray, out petFar);
            bool outside = home != null && !home.Inside;
            if (outside && guests != null && !OnMongi(ray, Mathf.Min(far, petFar)) && guests.OnTap(ray, Mathf.Min(far, petFar))) return true;
            if (pet != null && petFar < far && !OnMongi(ray, petFar)) { petUi.OpenProfile(pet); return true; }
            if (OnMongi(ray, far)) { mongi.Poke(); return true; }
            if (home != null && !home.Inside && mailbox.OnTap(ray, far)) return true;
            float houseFar = float.MaxValue;
            if (outside) home.House.Hit(ray, out houseFar);
            if (outside && memory != null && memory.OnTap(ray, Mathf.Min(far, houseFar))) return true;
            if (home != null && home.OnTap(ray, far)) return true;
            if (walk != null && walk.OnTap(ray, far)) return true;
            if (bench != null && home != null && !home.Inside && bench.OnTap(ray, far)) return true;
            if (hit == null) return false;
            WalkTo(hit);
            return true;
        }

        // 밭 옆으로 걸어가서 할 일을 해요
        private void WalkTo(GardenPlots.Plot hit)
        {
            Vector3 center = GardenPlots.CellCenter(hit.cell);
            Vector3 stand;
            if (!FindStand(center, out stand))
            {
                picker.Toast("그 밭 가까이로 갈 길이 없어요.");
                return;
            }
            mover.WalkTo(stand, center, () => Arrive(hit));
        }

        // 밭의 네 옆자리 중 걸어서 가장 가까운 곳. 옆이 모두 막혔으면 그 밭 위에 올라서요
        private bool FindStand(Vector3 center, out Vector3 stand)
        {
            return FindStand(center, standDistance, out stand) || FindStand(center, 0.3f, out stand);
        }

        private bool FindStand(Vector3 center, float away, out Vector3 stand)
        {
            stand = center;
            WalkMap nav = WalkMap.Current;
            Vector3 me = mover.transform.position;
            float best = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = center + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.back * away;
                float length;
                if (nav == null) length = Vector3.Distance(me, p);
                else
                {
                    if (!nav.IsFree(p)) continue;
                    nav.FindPath(me, p, path);
                    if (path.Count == 0 || Vector3.Distance(path[path.Count - 1], p) > 0.25f) continue;
                    length = 0f;
                    Vector3 a = me;
                    foreach (Vector3 b in path) { length += Vector3.Distance(a, b); a = b; }
                }
                GardenPlots.Plot under = plots.At(GardenPlots.CellOf(p));
                if (under != null && away >= 0.5f && plots.HasPlant(under)) length += 0.8f;       // 되도록 다른 식물을 밟지 않는 쪽에 서요
                if (length < best) { best = length; stand = p; }
            }
            return best < float.MaxValue;
        }

        private void Arrive(GardenPlots.Plot plot)
        {
            int stage;
            PlantData plant = plants.PlantAt(plot, out stage);
            if (plant == null)
            {
                if (!plots.HasPlant(plot)) picker.Open(plot);
                return;
            }
            Vector3 center = GardenPlots.CellCenter(plot.cell);
            if (plants.IsGrownTree(plot))
            {
                confirm.Open(plant.displayName + ", 다 자랐어요!",
                    "나무는 수확하지 않고 정원으로 옮겨 심어요.\n옮겨 심으면 이 밭을 다시 쓸 수 있어요.",
                    "옮겨 심기", "나중에", () => editor.BeginTransplant(plot));
                return;
            }
            if (plants.IsReady(plot)) actions.Harvest(center, () => Harvest(plot, center));
            else actions.Water(center, () => Water(plot, plant, stage, center));
        }

        // 나무가 다 자라는 순간 알려 줘요
        private void OnCompleted(PlantData plant)
        {
            if (!plant.IsHarvestable) picker.Toast(plant.displayName + ", 다 자랐어요! 눌러서 정원으로 옮겨 심어 보세요.");
        }

        private void OnTransplanted(GardenPlants.HarvestResult got, Vector3 at)
        {
            fx.Sparkle(at + Vector3.up * 0.8f, 34, new Color(1f, 0.86f, 0.36f, 1f));
            picker.Toast("나무를 옮겨 심었어요. 햇살 +" + got.sunshine + ", 씨앗 +" + got.seeds + "\n[정원 가꾸기]에서 다시 옮길 수 있어요.");
        }

        private void Water(GardenPlots.Plot plot, PlantData plant, int stage, Vector3 center)
        {
            int got = plants.Water(plot);
            string name = plant.displayName + "(" + StageNames[Mathf.Clamp(stage, 0, 3)] + ")";
            if (got > 0)
            {
                fx.Sparkle(center + Vector3.up * 0.35f, 14, new Color(1f, 0.9f, 0.45f, 1f));
                picker.Toast(name + "에 물을 줬어요. 햇살 +" + got);
            }
            else picker.Toast(name + "에 물을 줬어요. 흙이 촉촉해요.");
        }

        private void Harvest(GardenPlots.Plot plot, Vector3 center)
        {
            GardenPlants.HarvestResult r;
            int stage;
            PlantData plant = plants.PlantAt(plot, out stage);
            if (!plants.TryHarvest(plot, out r)) return;
            Remember(plot, plant);
            fx.Sparkle(center + Vector3.up * 0.45f, 30, new Color(1f, 0.86f, 0.36f, 1f));
            picker.Toast(r.itemName + " " + r.amount + "개 수확! 햇살 +" + r.sunshine + ", 씨앗 +" + r.seeds + (r.bonusSeed ? " (덤!)" : "") + (r.rare != null ? "\n" + r.rare.displayName + " 씨앗도 나왔어요!" : ""));
            if (r.rare == null) return;
            fx.Sparkle(center + Vector3.up * 0.5f, 40, r.rare.rareGlow);
            if (r.rareFirst) rare.Open(r.rare, center, plant.id == r.rare.rareOf, 0.35f);
        }
    }
}
