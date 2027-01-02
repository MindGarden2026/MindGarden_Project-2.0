using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 정원의 걸어 다닐 수 있는 자리: 나무·바위·벤치·집을 돌아가요 (길 찾기는 WalkMap).
    //  - 고정 장애물은 장면을 만들 때 구워 두고, 나무·집·가구는 놓고 옮길 때마다 다시 반영해요.
    //  - 밭과 꽃 화단은 막지 않고 밟고 지나가요. 밭으로 둘러싸인 밭도 돌볼 수 있어요. 나무틀과 흙 높이만큼 올라서요.
    public class GardenNav : WalkMap
    {
        public const int N = 80;               // 16m를 20cm 칸으로
        public const float Cell = 0.2f;
        public const float Half = 8f;

        [SerializeField, HideInInspector] private byte[] baked = new byte[0];   // GrassMask와 같은 10cm 칸 지도
        [Tooltip("몸 크기만큼 장애물에서 떨어져 걸어요 (미터)")]
        [SerializeField] private float bodyRadius = 0.18f;
        [Tooltip("걸을 수 있는 반지름 (미터)")]
        [SerializeField] private float walkRadius = 7.2f;
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenTrees trees;
        [SerializeField] private GardenHouse house;
        [SerializeField] private GardenFurniture furniture;
        [SerializeField] private MemoryTree memory;

        /// <summary>나무 밑동의 반지름. 밑동에 바짝 붙어 지나가게 작게 잡아요 (친구 정원도 같아요)</summary>
        public const float Trunk = 0.03f;

        private readonly List<Rect> beds = new List<Rect>();    // 꽃 화단 자리
        private readonly bool[] solid = new bool[N * N];    // 고정 장애물

        /// <summary>섬의 고정 장애물 (친구 정원도 같은 섬이라 VisitNav가 가져다 써요)</summary>
        public bool[] Solid { get { return solid; } }
        public float BodyRadius { get { return bodyRadius; } }

        private void OnEnable()
        {
            Init(N, Cell, new Vector3(-Half, 0f, -Half));
            BuildSolid();
            Rebuild();
            Current = this;
            if (trees != null) trees.Changed += Rebuild;
            if (house != null) house.Changed += Rebuild;
            if (furniture != null) furniture.Changed += Rebuild;
            if (memory != null) memory.Changed += Rebuild;
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
            if (trees != null) trees.Changed -= Rebuild;
            if (house != null) house.Changed -= Rebuild;
            if (furniture != null) furniture.Changed -= Rebuild;
            if (memory != null) memory.Changed -= Rebuild;
        }

        // 둥근 섬: 가운데에서 walkRadius보다 멀리 못 가요
        public override Vector3 Clamp(Vector3 p)
        {
            Vector2 flat = Vector2.ClampMagnitude(new Vector2(p.x, p.z), walkRadius);
            Vector3 q = new Vector3(flat.x, 0f, flat.y);
            q.y = HeightAt(q);
            return q;
        }

        // 밭의 옆모습: 가운데에서 떨어진 거리(미터)마다의 높이. 틀 앞에서 비스듬히 올라서요
        private const float Soil = 0.09f, Frame = 0.13f, Outside = 0.62f, FrameOut = 0.51f, FrameIn = 0.43f, Bed = 0.34f;

        public override float HeightAt(Vector3 p)
        {
            float top = 0f;
            for (int i = 0; i < beds.Count; i++) top = Mathf.Max(top, Rise(FromBed(beds[i], p)));
            if (plots == null) return top;
            foreach (GardenPlots.Plot plot in plots.All) top = Mathf.Max(top, Rise(FromPlot(plot, p)));
            return top;
        }

        /// <summary>밭이나 화단의 가장자리(0.5)에서 이만큼 떨어진 곳의 높이. 화단도 테두리와 흙 높이가 밭과 같아요</summary>
        public static float Rise(float far)
        {
            if (far >= Outside) return 0f;
            return far > FrameOut ? Frame * Mathf.InverseLerp(Outside, FrameOut, far)
                : far > FrameIn ? Frame : Mathf.Lerp(Soil, Frame, Mathf.InverseLerp(Bed, FrameIn, far));
        }

        /// <summary>화단에서 떨어진 거리. 밭과 같이 0.5가 가장자리이고, 안쪽일수록 작아요</summary>
        public static float FromBed(Rect bed, Vector3 p)
        {
            return 0.5f + Mathf.Max(Mathf.Abs(p.x - bed.center.x) - bed.width * 0.5f, Mathf.Abs(p.z - bed.center.y) - bed.height * 0.5f);
        }

        // 네모난 밭의 가운데에서 떨어진 거리 (0.5가 밭의 가장자리)
        private static float FromPlot(GardenPlots.Plot plot, Vector3 p)
        {
            return Mathf.Max(Mathf.Abs(p.x - plot.cell.x - 0.5f), Mathf.Abs(p.z - plot.cell.y - 0.5f));
        }

        public override bool CanRest(Vector3 p)
        {
            if (!IsFree(p)) return false;
            for (int i = 0; i < beds.Count; i++) if (FromBed(beds[i], p) < 0.5f + bodyRadius) return false;
            if (plots != null) foreach (GardenPlots.Plot plot in plots.All) if (FromPlot(plot, p) < 0.5f + bodyRadius) return false;
            return true;
        }

        private void BuildSolid()
        {
            const int res = GrassMask.Resolution;
            bool has = baked != null && baked.Length * 8 >= res * res;
            int reach = Mathf.CeilToInt((bodyRadius + 0.1f) * GrassMask.CellsPerMeter);
            for (int z = 0; z < N; z++)
                for (int x = 0; x < N; x++)
                {
                    Vector3 c = Center(z * N + x);
                    bool b = c.x * c.x + c.z * c.z > walkRadius * walkRadius;
                    int bx = Mathf.FloorToInt((c.x + Half) * GrassMask.CellsPerMeter);
                    int bz = Mathf.FloorToInt((c.z + Half) * GrassMask.CellsPerMeter);
                    for (int dz = -reach; has && !b && dz <= reach; dz++)
                        for (int dx = -reach; !b && dx <= reach; dx++)
                        {
                            int ix = bx + dx, iz = bz + dz;
                            if (ix < 0 || iz < 0 || ix >= res || iz >= res) continue;
                            int k = iz * res + ix;
                            if ((baked[k >> 3] & (1 << (k & 7))) == 0) continue;
                            float ox = (ix + 0.5f) / GrassMask.CellsPerMeter - Half - c.x;
                            float oz = (iz + 0.5f) / GrassMask.CellsPerMeter - Half - c.z;
                            b = ox * ox + oz * oz < bodyRadius * bodyRadius;
                        }
                    solid[z * N + x] = b;
                }
        }

        private void Rebuild()
        {
            solid.CopyTo(block, 0);
            beds.Clear();
            if (furniture != null)
                foreach (FurnitureField.Piece p in furniture.All) if (FurnitureField.IsBed(p.item)) beds.Add(furniture.BedOf(p));
            if (trees != null)
                foreach (GardenTrees.Tree t in trees.All)
                {
                    Vector3 c = GardenPlots.CellCenter(t.Cell);
                    float r = Trunk + bodyRadius;       // 나무 밑동
                    for (int i = 0; i < block.Length; i++)
                        if ((Center(i) - c).sqrMagnitude < r * r) block[i] = true;
                }
            if (house != null)
                for (int i = 0; i < block.Length; i++)
                    if (house.Blocks(Center(i), bodyRadius)) block[i] = true;
            if (furniture != null)
                for (int i = 0; i < block.Length; i++)
                    if (!block[i] && furniture.Blocks(Center(i), bodyRadius)) block[i] = true;
            if (memory != null && memory.Placed)
                for (int i = 0; i < block.Length; i++)
                    if (!block[i] && memory.Blocks(Center(i), bodyRadius)) block[i] = true;
        }
    }
}
