using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 밭에 심은 식물: 심기, 자라기, 모습 바꾸기, 저장.
    //  - 자란 시간은 저장 데이터(ProgressStore.Data.plots)에 바로 쌓여요.
    //  - 앱을 꺼 두거나 내려 둔 시간만큼도 자라요.
    //  - 처음 시작하면 종류마다 씨앗을 받아요 (PlantData의 Starter Seeds).
    // 식물 바꾸기: Assets/Data/Plants 의 식물 파일에서 Stage Models 4칸에 프리팹을 끌어다 놓으세요.
    public class GardenPlants : MonoBehaviour
    {
        [SerializeField] private GardenPlots plots;
        [SerializeField] private PlantData[] plantTypes = new PlantData[0];
        [Tooltip("밭 흙 높이 (미터)")]
        [SerializeField] private float soilHeight = 0.09f;
        [Header("물주기·수확 (거둘 때 받는 햇살은 식물 파일에 있어요)")]
        [Tooltip("물 한 번에 앞당겨지는 성장 시간 (초)")]
        [SerializeField] private float waterBonusSeconds = 1800f;
        [Tooltip("같은 밭에서 햇살을 다시 받을 때까지 걸리는 시간 (분). 그 전에도 물은 줄 수 있어요.")]
        [SerializeField] private float waterCooldownMinutes = 180f;
        [SerializeField] private int sunshinePerWater = 1;
        [Tooltip("수확할 때 덤 씨앗이 하나 더 나올 확률")]
        [Range(0f, 1f)] [SerializeField] private float bonusSeedChance = 0.15f;
        [Tooltip("처음 시작할 때 받는 햇살. 옷 한 벌(80)과 반려동물(90)을 만나고 씨앗을 조금 살 수 있는 만큼이에요.")]
        [SerializeField] private int welcomeSunshine = 200;
        [Header("저장")]
        [Tooltip("이 시간(초)마다 자동 저장해요")]
        [SerializeField] private float autoSaveSeconds = 60f;

        private class View
        {
            public PlotSave save;
            public PlantData plant;
            public int stage;
            public Transform root;
            public Quaternion rest;     // 똑바로 섰을 때
            public Vector2 lean;        // 지금 비켜 있는 쪽과 정도
        }

        private readonly Dictionary<int, View> views = new Dictionary<int, View>();
        private float saveTimer;
        private bool paused;

        /// <summary>눈앞에서 식물이 다 자랐을 때</summary>
        public event Action<PlantData> Completed;
        /// <summary>심었을 때 / 물을 줬을 때(받은 햇살) / 거뒀을 때. 몽이가 한마디 해요</summary>
        public event Action<PlantData> Planted;
        public event Action<int> Watered;
        public event Action<PlantData> Harvested;
        /// <summary>밭 한 칸을 돌볼 때마다 (여러 칸이면 칸마다). 마지막 값은 처음 심어 보는 식물인지예요</summary>
        public event Action<Care, PlantData, bool> Cared;
        public enum Care { Plant, Water, Harvest }

        public static GardenPlants Instance { get; private set; }
        public Inventory Seeds { get; private set; }
        public PlantData[] Types { get { return plantTypes; } }

        private void OnEnable()
        {
            Instance = this;
            if (plots == null) return;
            plots.Changed += Sync;
            plots.MovablePlant = IsTreePlot;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (plots == null) return;
            plots.Changed -= Sync;
            plots.MovablePlant = null;
        }

        private void Awake()
        {
            ProgressData d = ProgressStore.Data;
            Seeds = new Inventory(d.inventory);
            AddTimeAway();
            if (!d.inventory.starterGranted)
            {
                foreach (PlantData p in plantTypes) if (p != null) Seeds.AddSeeds(p.id, p.starterSeeds);
                d.inventory.starterGranted = true;
                Sunshine.Add(welcomeSunshine);
                ProgressStore.Save();
            }
        }

        private void Start() { Sync(); }

        private void Update()
        {
            PlantData done = null;
            foreach (KeyValuePair<int, View> kv in views)
            {
                View v = kv.Value;
                v.save.growSeconds += Time.deltaTime;
                int stage = v.plant.GetStage(v.save.growSeconds);
                if (stage == v.stage) continue;
                Show(v, stage, true);
                if (stage >= PlantData.StageCount - 1) done = v.plant;
            }
            if (done != null && Completed != null) Completed(done);

            if (views.Count == 0) return;
            saveTimer += Time.unscaledDeltaTime;
            if (saveTimer < autoSaveSeconds) return;
            saveTimer = 0f;
            ProgressStore.Save();
        }

        // ---------- 자리를 비운 시간 ----------

        private void OnApplicationPause(bool pause)
        {
            if (pause)
            {
                paused = true;
                ProgressStore.Save();
            }
            else if (paused)
            {
                paused = false;
                AddTimeAway();
            }
        }

        private void OnApplicationQuit() { ProgressStore.Save(); }

        private static void AddTimeAway()
        {
            ProgressData d = ProgressStore.Data;
            if (d.lastSeenUnixSeconds <= 0) return;     // 처음 실행
            long gap = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - d.lastSeenUnixSeconds;
            if (gap > 0) Grow(gap);
        }

        private static void Grow(float seconds)
        {
            foreach (PlotSave s in ProgressStore.Data.plots) if (s != null) s.growSeconds += seconds;
        }

        /// <summary>아직 자라는 식물과 다 자랄 때까지 남은 시간(초)을 담아요 (휴대폰 알림)</summary>
        public void Growing(List<KeyValuePair<PlantData, float>> into)
        {
            into.Clear();
            foreach (View v in views.Values)
            {
                float left = v.plant.hoursToComplete * 3600f - v.save.growSeconds;
                if (left > 0f) into.Add(new KeyValuePair<PlantData, float>(v.plant, left));
            }
        }

        /// <summary>시험용: 모든 식물을 이만큼 더 자라게 해요 (DEV 패널)</summary>
        public void FastForward(float hours)
        {
            Grow(hours * 3600f);
            foreach (PlotSave s in ProgressStore.Data.plots) if (s != null) s.nextWaterUnix -= (long)(hours * 3600f);
            ProgressStore.Save();
        }

        /// <summary>시험용: 씨앗을 종류마다 더 받아요 (DEV 패널)</summary>
        public void GiveSeeds(int amount)
        {
            foreach (PlantData p in plantTypes) if (p != null) Seeds.AddSeeds(p.id, amount);
            ProgressStore.Save();
        }

        // ---------- 심기 ----------

        public PlantData PlantAt(GardenPlots.Plot plot, out int stage)
        {
            View v;
            stage = 0;
            if (plot == null || !views.TryGetValue(plot.index, out v)) return null;
            stage = v.stage;
            return v.plant;
        }

        /// <summary>이 밭의 식물 키 (미터). 비어 있으면 0. 식물을 눌렀는지 볼 때 써요.</summary>
        public float HeightAt(GardenPlots.Plot plot)
        {
            View v;
            if (!views.TryGetValue(plot.index, out v) || v.root == null) return 0f;
            float top = 0f;
            foreach (Renderer r in v.root.GetComponentsInChildren<Renderer>()) top = Mathf.Max(top, r.bounds.max.y);
            return top;
        }

        public bool TryPlant(GardenPlots.Plot plot, PlantData plant)
        {
            if (!Put(plot, plant)) return false;
            FinishPlanting(plant);
            return true;
        }

        /// <summary>여러 밭에 한꺼번에 심어요. 같은 순서의 밭과 식물이 짝이에요. 씨앗이 떨어지면 거기까지만 심고, 심은 수를 돌려줘요.</summary>
        public int PlantMany(IList<GardenPlots.Plot> where, IList<PlantData> what)
        {
            int n = 0;
            PlantData last = null;
            for (int i = 0; i < where.Count; i++) if (Put(where[i], what[i])) { last = what[i]; n++; }
            if (n > 0) FinishPlanting(last);
            return n;
        }

        /// <summary>비어 있는 밭들</summary>
        public List<GardenPlots.Plot> EmptyPlots()
        {
            List<GardenPlots.Plot> list = new List<GardenPlots.Plot>();
            foreach (GardenPlots.Plot p in plots.All) if (!plots.HasPlant(p)) list.Add(p);
            return list;
        }

        // 저장 데이터에만 적어요. 화면에 심고 저장하는 일은 FinishPlanting이 해요
        private bool Put(GardenPlots.Plot plot, PlantData plant)
        {
            if (plot == null || plant == null || plots.HasPlant(plot) || !Seeds.TrySpendSeed(plant.id)) return false;

            ProgressData d = ProgressStore.Data;
            d.plots.RemoveAll(s => s == null || s.plotIndex == plot.index);
            d.plots.Add(new PlotSave { plotIndex = plot.index, plantId = plant.id });
            bool first = !d.metPlants.Contains(plant.id);
            if (first)        // 도감에 처음 올라가요
            {
                d.metPlants.Add(plant.id);
                AudioManager.Play(SfxId.Discover, 0.5f);
            }
            if (Cared != null) Cared(Care.Plant, plant, first);
            return true;
        }

        private void FinishPlanting(PlantData plant)
        {
            ProgressStore.Save();
            Sync();
            if (Planted != null) Planted(plant);
        }

        /// <summary>햇살로 씨앗을 1개 사요. 햇살이 모자라면 아무것도 줄지 않고 false.</summary>
        public bool TryBuySeed(PlantData plant)
        {
            if (plant == null || plant.seedPrice <= 0 || !Sunshine.TrySpend(plant.seedPrice)) return false;
            Seeds.AddSeeds(plant.id, 1);
            ProgressStore.Save();
            AudioManager.Play(SfxId.Buy);
            return true;
        }

        // ---------- 물주기 · 수확 ----------

        /// <summary>물을 줘요. 대기 시간이 지났으면 햇살을 받고 조금 더 자라요. 받은 햇살을 돌려줘요.</summary>
        public int Water(GardenPlots.Plot plot)
        {
            View v;
            if (plot == null || !views.TryGetValue(plot.index, out v)) return 0;
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (now < v.save.nextWaterUnix)
            {
                if (Watered != null) Watered(0);
                return 0;
            }

            Wet(v, now);
            Sunshine.Add(sunshinePerWater);
            ProgressStore.Save();
            if (Watered != null) Watered(sunshinePerWater);
            return sunshinePerWater;
        }

        private void Wet(View v, long now)
        {
            v.save.nextWaterUnix = now + (long)(waterCooldownMinutes * 60f);
            v.save.growSeconds += waterBonusSeconds;
            if (Cared != null) Cared(Care.Water, v.plant, false);
        }

        /// <summary>여러 밭에 한꺼번에 물을 줘요. 목마른 밭만 받아요. 받은 햇살을 돌려줘요.</summary>
        public int WaterMany(IList<GardenPlots.Plot> where)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            int got = 0;
            foreach (GardenPlots.Plot p in where)
            {
                if (!IsThirsty(p)) continue;
                Wet(views[p.index], now);
                got += sunshinePerWater;
            }
            if (got == 0) return 0;
            Sunshine.Add(got);
            ProgressStore.Save();
            if (Watered != null) Watered(got);
            return got;
        }

        /// <summary>물을 주면 햇살을 받고 더 자랄 밭인지 (아직 자라는 중이고, 지난번 물이 마른 밭)</summary>
        public bool IsThirsty(GardenPlots.Plot plot)
        {
            View v;
            return plot != null && views.TryGetValue(plot.index, out v)
                && v.plant.GetStage(v.save.growSeconds) < PlantData.StageCount - 1
                && DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= v.save.nextWaterUnix;
        }

        /// <summary>바로 다 자라게 해요 (튜토리얼의 민들레)</summary>
        public void Ripen(GardenPlots.Plot plot)
        {
            View v;
            if (plot == null || !views.TryGetValue(plot.index, out v)) return;
            v.save.growSeconds = Mathf.Max(v.save.growSeconds, v.plant.hoursToComplete * 3600f + 1f);
            ProgressStore.Save();
        }

        /// <summary>지금 거둘 수 있는지 (다 자랐고, 거두는 식물일 때)</summary>
        public bool IsReady(GardenPlots.Plot plot)
        {
            View v;
            return plot != null && views.TryGetValue(plot.index, out v) && v.plant.IsHarvestable
                && v.plant.GetStage(v.save.growSeconds) >= PlantData.StageCount - 1;
        }

        public struct HarvestResult
        {
            public string itemName;
            public int amount;
            public int sunshine;
            public int seeds;       // 돌려받은 씨앗 (덤 포함)
            public bool bonusSeed;
            public PlantData rare;  // 함께 나온 특별한 씨앗 (없으면 null)
            public bool rareFirst;  // 처음 만난 씨앗인지
        }

        /// <summary>거둬요. 수확물·씨앗·햇살을 받고 밭이 비어요.</summary>
        public bool TryHarvest(GardenPlots.Plot plot, out HarvestResult result)
        {
            if (!Reap(plot, 0f, out result)) return false;
            PlantData p = lastReaped;
            Sunshine.Add(result.sunshine);
            ProgressStore.Save();
            if (Harvested != null) Harvested(p);
            return true;
        }

        private PlantData lastReaped;

        /// <summary>여러 밭을 한꺼번에 거둬요. step초씩 차례로 사라져요. 밭마다 받은 것을 돌려줘요.</summary>
        public List<HarvestResult> HarvestMany(IList<GardenPlots.Plot> where, float step)
        {
            List<HarvestResult> all = new List<HarvestResult>();
            int sun = 0;
            for (int i = 0; i < where.Count; i++)
            {
                HarvestResult r;
                if (!Reap(where[i], i * step, out r)) continue;
                all.Add(r);
                sun += r.sunshine;
            }
            if (all.Count == 0) return all;
            Sunshine.Add(sun);
            ProgressStore.Save();
            if (Harvested != null) Harvested(lastReaped);
            return all;
        }

        // 수확물과 씨앗을 받고 밭을 비워요. 햇살과 저장은 부른 쪽에서 한 번에 해요
        private bool Reap(GardenPlots.Plot plot, float delay, out HarvestResult result)
        {
            result = new HarvestResult();
            if (!IsReady(plot)) return false;
            View v = views[plot.index];
            PlantData p = v.plant;

            result.itemName = string.IsNullOrEmpty(p.harvestItemName) ? p.displayName : p.harvestItemName;
            result.amount = p.harvestAmount;
            result.sunshine = p.HarvestSunshine;
            result.bonusSeed = TutorialState.BonusSeed || UnityEngine.Random.value < bonusSeedChance;
            result.seeds = p.seedsReturned + (result.bonusSeed ? 1 : 0);

            Seeds.AddItem(p.harvestItemId, p.harvestAmount);
            Seeds.AddSeeds(p.id, result.seeds);
            result.rare = RareSeeds.Roll(plantTypes, p);
            if (result.rare != null) result.rareFirst = RareSeeds.Keep(Seeds, result.rare);
            if (Cared != null) Cared(Care.Harvest, p, false);

            views.Remove(plot.index);
            ProgressStore.Data.plots.Remove(v.save);
            StartCoroutine(Vanish(v.root, delay));
            lastReaped = p;
            return true;
        }

        private static IEnumerator Vanish(Transform t, float delay = 0f)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            const float time = 0.22f;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                if (t == null) yield break;
                t.localScale = Vector3.one * (1f - e / time);
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }

        /// <summary>거두지 않는 식물(나무)이 심어진 밭인지</summary>
        public bool IsTreePlot(GardenPlots.Plot plot)
        {
            View v;
            return plot != null && views.TryGetValue(plot.index, out v) && !v.plant.IsHarvestable;
        }

        /// <summary>완성까지 얼마나 자랐는지 (0~1)</summary>
        public float ProgressAt(GardenPlots.Plot plot)
        {
            View v;
            return plot != null && views.TryGetValue(plot.index, out v) ? v.plant.GetProgress(v.save.growSeconds) : 0f;
        }

        /// <summary>밭에서 자라던 묘목을 뽑아요. 씨앗 1개를 돌려받고 밭은 비어요.</summary>
        public bool TryUproot(GardenPlots.Plot plot)
        {
            if (!IsTreePlot(plot)) return false;
            View v = views[plot.index];
            Seeds.AddSeeds(v.plant.id, 1);
            AudioManager.Play(SfxId.Uproot);
            views.Remove(plot.index);
            ProgressStore.Data.plots.Remove(v.save);
            ProgressStore.Save();
            StartCoroutine(Vanish(v.root));
            return true;
        }

        /// <summary>다 자라서 정원으로 옮겨 심을 수 있는 나무인지 (거두지 않는 식물)</summary>
        public bool IsGrownTree(GardenPlots.Plot plot)
        {
            View v;
            return plot != null && views.TryGetValue(plot.index, out v) && !v.plant.IsHarvestable
                && v.plant.GetStage(v.save.growSeconds) >= PlantData.StageCount - 1;
        }

        /// <summary>다 자란 나무를 정원 칸으로 옮겨 심고 밭을 비워요. 햇살과 씨앗도 받아요.</summary>
        public bool TryTransplant(GardenPlots.Plot plot, GardenTrees trees, Vector2Int cell, out HarvestResult result)
        {
            result = new HarvestResult();
            if (!IsGrownTree(plot)) return false;
            View v = views[plot.index];
            if (!trees.TryPlace(v.plant, cell)) return false;

            result.itemName = v.plant.displayName;
            result.sunshine = v.plant.HarvestSunshine;
            result.seeds = v.plant.seedsReturned;
            Seeds.AddSeeds(v.plant.id, result.seeds);
            Sunshine.Add(result.sunshine);

            views.Remove(plot.index);
            ProgressStore.Data.plots.Remove(v.save);
            ProgressStore.Save();
            StartCoroutine(Vanish(v.root));
            return true;
        }

        /// <summary>이 수확물이 나오는 식물</summary>
        public PlantData TypeOfItem(string itemId)
        {
            foreach (PlantData p in plantTypes) if (p != null && p.IsHarvestable && p.harvestItemId == itemId) return p;
            return null;
        }

        public PlantData TypeOf(string id)
        {
            foreach (PlantData p in plantTypes) if (p != null && p.id == id) return p;
            return null;
        }

        // ---------- 모습 ----------

        // 저장된 식물과 화면을 맞춰요
        private void Sync()
        {
            foreach (PlotSave s in ProgressStore.Data.plots)
            {
                if (s == null || views.ContainsKey(s.plotIndex)) continue;
                GardenPlots.Plot plot = plots.ByIndex(s.plotIndex);
                PlantData plant = TypeOf(s.plantId);
                if (plot == null || plant == null) continue;

                View v = new View { save = s, plant = plant };
                views.Add(s.plotIndex, v);
                v.root = new GameObject("Plant").transform;
                v.root.SetParent(plot.view, false);
                v.root.localPosition = Vector3.up * soilHeight;
                v.root.localRotation = Quaternion.Euler(0f, s.plotIndex * 137.5f, 0f);     // 밭마다 다른 방향
                v.rest = v.root.localRotation;
                Show(v, plant.GetStage(s.growSeconds), s.growSeconds < 1f);
            }
        }

        // 누가 밭을 밟고 지나가면 식물이 옆으로 비켜 기울었다가 다시 서요. 상하지는 않아요
        private void LateUpdate()
        {
            Shine();
            float ease = 1f - Mathf.Exp(-9f * Time.deltaTime);
            foreach (KeyValuePair<int, View> kv in views)
            {
                View v = kv.Value;
                if (v.root == null) continue;
                Vector2 push = Walkers.PushAt(v.root.position, LeanReach);
                if (push == Vector2.zero && v.lean == Vector2.zero) continue;
                v.lean = Vector2.Lerp(v.lean, push, ease);
                if (push == Vector2.zero && v.lean.sqrMagnitude < 0.0001f) v.lean = Vector2.zero;
                float most = v.plant.IsHarvestable || v.stage < 2 ? 38f : 9f;       // 자란 나무는 조금만
                Vector3 axis = Vector3.Cross(Vector3.up, new Vector3(v.lean.x, 0f, v.lean.y));
                v.root.localRotation = v.lean == Vector2.zero ? v.rest : Quaternion.AngleAxis(v.lean.magnitude * most, axis.normalized) * v.rest;
            }
        }

        private const float LeanReach = 0.46f;

        // ---------- 특별한 식물의 반짝임 ----------

        [Tooltip("반짝이")]
        [SerializeField] private GardenFx fx;
        private float shineTimer;

        // 다 자란 특별한 식물에서 가끔 작은 빛이 올라와요
        private void Shine()
        {
            shineTimer -= Time.deltaTime;
            if (shineTimer > 0f || fx == null || Accessibility.ReduceMotion || MeadowController.Active) return;
            shineTimer = UnityEngine.Random.Range(0.5f, 0.9f);
            int most = 0;
            View pick = null;
            foreach (KeyValuePair<int, View> kv in views)
            {
                View v = kv.Value;
                if (!v.plant.IsRare || v.stage < PlantData.StageCount - 1 || v.root == null) continue;
                if (UnityEngine.Random.Range(0, ++most) == 0) pick = v;
            }
            if (pick != null) fx.Sparkle(pick.root.position + Vector3.up * UnityEngine.Random.Range(0.2f, 0.5f), 3, Color.Lerp(pick.plant.rareGlow, Color.white, 0.4f));
        }

        private void Show(View v, int stage, bool pop)
        {
            v.stage = stage;
            for (int i = v.root.childCount - 1; i >= 0; i--) Destroy(v.root.GetChild(i).gameObject);
            GameObject model = v.plant.GetModel(stage);
            if (model != null) Instantiate(model, v.root, false);
            if (pop) StartCoroutine(Pop(v.root));
        }

        // 자랄 때 땅에서 쑥 올라와요
        private static IEnumerator Pop(Transform t)
        {
            const float time = 0.55f;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                if (t == null) yield break;
                float k = e / time;
                float up = 1f - Mathf.Pow(1f - k, 3f);
                float over = Mathf.Sin(k * 3.14159f) * 0.14f;
                t.localScale = new Vector3(0.75f + 0.25f * up, 0.35f + 0.65f * up + over, 0.75f + 0.25f * up);
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }
    }
}
