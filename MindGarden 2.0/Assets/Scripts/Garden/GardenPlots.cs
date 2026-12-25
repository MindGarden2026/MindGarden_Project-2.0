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
        [Tooltip("지금 놓을 수 있는 밭 수. 나중에 햇살로 늘려요.")]
        [SerializeField] private int maxPlots = 8;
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

        /// <summary>심은 채로 옮겨도 되는 밭인지 (GardenPlants가 알려 줘요)</summary>
        public Func<Plot, bool> MovablePlant { get; set; }

        public int Count { get { return plots.Count; } }
        public int MaxPlots { get { return maxPlots; } }
        public IList<Plot> All { get { return plots; } }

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
            foreach (int b in blockedCells) blocked.Add(b);

            foreach (PlotCellSave s in ProgressStore.Data.plotCells)
            {
                if (s == null || s.index < 0 || s.index >= maxPlots || ByIndex(s.index) != null) continue;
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
            if (!InGrid(c) || blocked.Contains(Encode(c.x, c.y)) || At(c) != null) return false;
            if (Occupied != null && Occupied(c)) return false;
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

        // ---------- 놓기 · 옮기기 · 거두기 ----------

        public bool TryPlace(Vector2Int cell)
        {
            if (plots.Count >= maxPlots || !CanPlace(cell)) return false;
            int index = 0;
            while (ByIndex(index) != null) index++;
            Create(index, cell, true);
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
            SaveAndRaise();
            return true;
        }

        public bool TryRemove(Plot plot)
        {
            if (plot == null || HasPlant(plot) || !plots.Remove(plot)) return false;
            GrassMask.RemoveArea(AreaOf(plot.cell));
            Destroy(plot.view.gameObject);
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
