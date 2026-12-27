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

        // 꾹 누르기: 정보 창을 띄웠으면 true
        private bool OnHold(Ray ray)
        {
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
            GardenPlots.Plot hit = FindPlot(ray, out far);
            Pet pet = pets.Hit(ray, out petFar);
            if (pet != null && petFar < far && !OnMongi(ray, petFar)) { petUi.OpenProfile(pet); return true; }
            if (OnMongi(ray, far)) { mongi.Poke(); return true; }
            if (home != null && !home.Inside && mailbox.OnTap(ray, far)) return true;
            if (home != null && home.OnTap(ray, far)) return true;
            if (walk != null && walk.OnTap(ray, far)) return true;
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

        // 밭의 네 옆자리 중 걸어서 가장 가까운 곳
        private bool FindStand(Vector3 center, out Vector3 stand)
        {
            stand = center;
            WalkMap nav = WalkMap.Current;
            Vector3 me = mover.transform.position;
            float best = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = center + Quaternion.Euler(0f, i * 90f, 0f) * Vector3.back * standDistance;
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
            if (!plants.TryHarvest(plot, out r)) return;
            fx.Sparkle(center + Vector3.up * 0.45f, 30, new Color(1f, 0.86f, 0.36f, 1f));
            picker.Toast(r.itemName + " " + r.amount + "개 수확! 햇살 +" + r.sunshine + ", 씨앗 +" + r.seeds + (r.bonusSeed ? " (덤!)" : ""));
        }
    }
}
