using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 정원의 밭을 놓고, 옮기고, 거두고, 저장해요.
    //  - 1칸 = 1m. 칸 (0,0)은 섬 가운데의 오른쪽 위 칸이에요.
    //  - 돌길·바위·나무·벤치가 있는 칸과 섬 가장자리에는 놓을 수 없어요.
    //  - 식물이 심어진 밭은 옮기거나 거둘 수 없어요 (수확한 뒤에만). 묘목은 오래 자라서 밭째로 옮길 수 있어요.
    // 모델 바꾸기: Plot Prefab 칸에 다른 밭 프리팹을 끌어다 놓으세요.
    public class GardenPlots : MonoBehaviour
    {
        public const int HalfCells = 8;     // 칸 번호는 -8 ~ 7

        [SerializeField] private GameObject plotPrefab;
        [Tooltip("처음부터 놓을 수 있는 밭 수")]
        [SerializeField] private int maxPlots = 8;
        [Tooltip("밭 늘리기를 한 번 할 때 늘어나는 밭 수")]
        [SerializeField] private int plotsPerBuy = 4;
        [Tooltip("밭 늘리기 비용(햇살). 칸 수만큼 할 수 있어요.")]
        [SerializeField] private int[] plotCosts = { 80, 120, 180, 260, 360, 480, 620, 780, 960 };
        [Tooltip("섬 가운데에서 이 거리(미터) 안에 칸 전체가 들어와야 놓을 수 있어요.")]
        [SerializeField] private float placeRadius = 7.2f;
        [SerializeField, HideInInspector] private int[] blockedCells = new int[0];

        public class Plot
        {
            public int index;
            public Vector2Int cell;
            public Transform view;
        }

        private readonly List<Plot> plots = new List<Plot>();
        private readonly HashSet<int> blocked = new HashSet<int>();

        public event Action Changed;

        /// <summary>나무처럼 밭이 아닌 것이 칸을 차지하고 있는지 (GardenTrees가 알려 줘요)</summary>
        public Func<Vector2Int, bool> Occupied { get; set; }

        /// <summary>추억 나무와 표지판이 칸을 차지하고 있는지 (MemoryTree가 알려 줘요)</summary>
        public Func<Vector2Int, bool> MemoryAt { get; set; }
        /// <summary>집이 칸을 차지하고 있는지 (GardenHouse가 알려 줘요)</summary>
        public Func<Vector2Int, bool> HouseAt { get; set; }

        /// <summary>칸에 놓인 정원 가구 (GardenFurniture가 알려 줘요). 없으면 null.</summary>
        public Func<Vector2Int, ShopItem> FurnitureAt { get; set; }

        /// <summary>심은 채로 옮겨도 되는 밭인지 (GardenPlants가 알려 줘요)</summary>
        public Func<Plot, bool> MovablePlant { get; set; }

        public int Count { get { return plots.Count; } }
        /// <summary>지금 놓을 수 있는 밭 수 (처음 밭 + 햇살로 늘린 밭)</summary>
        public int MaxPlots { get { return maxPlots + plotsPerBuy * Buys; } }
        public int PlotsPerBuy { get { return plotsPerBuy; } }
        private int Buys { get { return Mathf.Clamp(ProgressStore.Data.plotBuys, 0, plotCosts.Length); } }
        /// <summary>밭을 더 늘릴 수 있는지 (햇살과 빈 땅은 따지지 않아요)</summary>
        public bool CanBuy { get { return Buys < plotCosts.Length; } }
        /// <summary>다음 밭 늘리기 비용. 다 늘렸으면 -1.</summary>
        public int NextCost { get { return CanBuy ? plotCosts[Buys] : -1; } }
        public IList<Plot> All { get { return plots; } }
        /// <summary>밭 모양 (시험용 화면에서 빈 땅을 채워 볼 때 써요)</summary>
        public GameObject Model { get { return plotPrefab; } }

        public static Vector2Int CellOf(Vector3 world)
        {
            return new Vector2Int(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.z));
        }

        public static Vector3 CellCenter(Vector2Int c)
        {
            return new Vector3(c.x + 0.5f, 0f, c.y + 0.5f);
        }

        /// <summary>칸을 숫자 하나로 바꿔요 (막힌 칸 목록 저장용)</summary>
        public static int Encode(int gx, int gz)
        {
            return (gz + HalfCells) * HalfCells * 2 + gx + HalfCells;
        }

        private static bool InGrid(Vector2Int c)
        {
            return c.x >= -HalfCells && c.x < HalfCells && c.y >= -HalfCells && c.y < HalfCells;
        }

        private void Start()
        {
            foreach (PlotCellSave s in ProgressStore.Data.plotCells)
            {
                if (s == null || s.index < 0 || s.index >= MaxPlots || ByIndex(s.index) != null) continue;
                Vector2Int cell = new Vector2Int(s.gx, s.gy);
                if (CanPlace(cell)) Create(s.index, cell, false);
            }
            Raise();
        }

        // ---------- 확인 ----------

        public Plot At(Vector2Int cell)
        {
            foreach (Plot p in plots) if (p.cell == cell) return p;
            return null;
        }

        public Plot ByIndex(int index)
        {
            foreach (Plot p in plots) if (p.index == index) return p;
            return null;
        }

        /// <summary>이 칸에 밭을 놓을 수 있는지 (남은 밭 수는 따지지 않아요)</summary>
        public bool CanPlace(Vector2Int c)
        {
            return IsEmptyGround(c) && (HouseAt == null || !HouseAt(c)) && (FurnitureAt == null || FurnitureAt(c) == null);
        }

        /// <summary>밭도 나무도 없는 빈 땅인지 (집과 가구는 따지지 않아요. 집과 가구를 옮길 때 써요)</summary>
        public bool IsEmptyGround(Vector2Int c)
        {
            return IsOpenLand(c) && At(c) == null && (Occupied == null || !Occupied(c)) && (MemoryAt == null || !MemoryAt(c));
        }

        /// <summary>돌길·바위·고정 나무가 없고 섬 안쪽인 땅인지 (놓인 것은 따지지 않아요)</summary>
        public bool IsOpenLand(Vector2Int c)
        {
            if (blocked.Count == 0) foreach (int b in blockedCells) blocked.Add(b);
            if (!InGrid(c) || blocked.Contains(Encode(c.x, c.y))) return false;
            // 칸에서 섬 가운데와 가장 먼 모서리
            float x = Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.x + 1));
            float z = Mathf.Max(Mathf.Abs(c.y), Mathf.Abs(c.y + 1));
            return x * x + z * z <= placeRadius * placeRadius;
        }

        /// <summary>자라는 식물 때문에 옮길 수 없는 밭인지</summary>
        public bool IsLocked(Plot plot)
        {
            return HasPlant(plot) && (MovablePlant == null || !MovablePlant(plot));
        }

        public bool HasPlant(Plot plot)
        {
            foreach (PlotSave s in ProgressStore.Data.plots)
                if (s != null && s.plotIndex == plot.index && !string.IsNullOrEmpty(s.plantId)) return true;
            return false;
        }

        // ---------- 늘리기 ----------

        /// <summary>새 밭까지 모두 놓을 빈 땅이 남아 있는지</summary>
        public bool HasRoomForMore()
        {
            int free = 0;
            for (int x = -HalfCells; x < HalfCells; x++)
                for (int z = -HalfCells; z < HalfCells; z++)
                    if (CanPlace(new Vector2Int(x, z))) free++;
            return free >= MaxPlots - plots.Count + plotsPerBuy;
        }

        /// <summary>햇살로 놓을 수 있는 밭을 늘려요. 햇살이나 빈 땅이 모자라면 아무것도 줄지 않고 false.</summary>
        public bool TryBuyPlots()
        {
            if (!CanBuy || !HasRoomForMore() || !Sunshine.TrySpend(NextCost)) return false;
            ProgressStore.Data.plotBuys = Buys + 1;
            ProgressStore.Save();
            AudioManager.Play(SfxId.Expand);
            Raise();
            return true;
        }

        // ---------- 놓기 · 옮기기 · 거두기 ----------

        public bool TryPlace(Vector2Int cell)
        {
            if (plots.Count >= MaxPlots || !CanPlace(cell)) return false;
            int index = 0;
            while (ByIndex(index) != null) index++;
            Create(index, cell, true);
            AudioManager.Play(SfxId.PlotPlace);
            SaveAndRaise();
            return true;
        }

        public bool TryMove(Plot plot, Vector2Int cell)
        {
            if (plot == null || IsLocked(plot) || !CanPlace(cell)) return false;
            GrassMask.RemoveArea(AreaOf(plot.cell));
            plot.cell = cell;
            plot.view.position = CellCenter(cell);
            GrassMask.AddArea(AreaOf(cell));
            StartCoroutine(Pop(plot.view));
            AudioManager.Play(SfxId.PlotPlace);
            SaveAndRaise();
            return true;
        }

        public bool TryRemove(Plot plot)
        {
            if (plot == null || HasPlant(plot) || !plots.Remove(plot)) return false;
            GrassMask.RemoveArea(AreaOf(plot.cell));
            Destroy(plot.view.gameObject);
            AudioManager.Play(SfxId.FurniturePick);
            SaveAndRaise();
            return true;
        }

        private void Create(int index, Vector2Int cell, bool pop)
        {
            Transform view = new GameObject("Plot_" + index).transform;
            view.SetParent(transform, false);
            view.position = CellCenter(cell);
            if (plotPrefab != null) Instantiate(plotPrefab, view, false);
            plots.Add(new Plot { index = index, cell = cell, view = view });
            GrassMask.AddArea(AreaOf(cell));
            if (pop) StartCoroutine(Pop(view));
        }

        private static Rect AreaOf(Vector2Int c)
        {
            return new Rect(c.x, c.y, 1f, 1f);
        }

        // 놓을 때 살짝 부풀었다 자리 잡아요
        private static IEnumerator Pop(Transform t)
        {
            const float time = 0.28f;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                if (t == null) yield break;
                float k = e / time;
                float s = Mathf.Lerp(0.7f, 1f, k) + Mathf.Sin(k * Mathf.PI) * 0.12f;
                t.localScale = new Vector3(s, s, s);
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }

        private void SaveAndRaise()
        {
            ProgressData d = ProgressStore.Data;
            d.hasPlotLayout = true;
            d.plotCells.Clear();
            foreach (Plot p in plots)
                d.plotCells.Add(new PlotCellSave { index = p.index, gx = p.cell.x, gy = p.cell.y });
            ProgressStore.Save();
            Raise();
        }

        private void Raise()
        {
            if (Changed != null) Changed();
        }
    }
}
