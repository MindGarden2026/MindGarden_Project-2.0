using UnityEngine;

namespace MindGarden
{
    // 정원의 걸어 다닐 수 있는 자리: 나무·바위·벤치·밭·집을 돌아가요 (길 찾기는 WalkMap).
    //  - 고정 장애물은 장면을 만들 때 구워 두고, 밭·나무·집은 놓고 옮길 때마다 다시 반영해요.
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
            if (plots != null) plots.Changed += Rebuild;
            if (trees != null) trees.Changed += Rebuild;
            if (house != null) house.Changed += Rebuild;
            if (furniture != null) furniture.Changed += Rebuild;
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
            if (plots != null) plots.Changed -= Rebuild;
            if (trees != null) trees.Changed -= Rebuild;
            if (house != null) house.Changed -= Rebuild;
            if (furniture != null) furniture.Changed -= Rebuild;
        }

        // 둥근 섬: 가운데에서 walkRadius보다 멀리 못 가요
        public override Vector3 Clamp(Vector3 p)
        {
            Vector2 flat = Vector2.ClampMagnitude(new Vector2(p.x, p.z), walkRadius);
            return new Vector3(flat.x, 0f, flat.y);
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
            if (trees != null)
                foreach (GardenTrees.Tree t in trees.All)
                {
                    Vector3 c = GardenPlots.CellCenter(t.Cell);
                    float r = 0.14f + bodyRadius;       // 나무 밑동
                    for (int i = 0; i < block.Length; i++)
                        if ((Center(i) - c).sqrMagnitude < r * r) block[i] = true;
                }
            if (house != null)
                for (int i = 0; i < block.Length; i++)
                    if (house.Blocks(Center(i), bodyRadius)) block[i] = true;
            if (furniture != null)
                for (int i = 0; i < block.Length; i++)
                    if (!block[i] && furniture.Blocks(Center(i), bodyRadius)) block[i] = true;
            if (plots == null) return;
            foreach (GardenPlots.Plot p in plots.All)
            {
                Vector3 c = GardenPlots.CellCenter(p.cell);
                float r = 0.5f + bodyRadius;
                for (int i = 0; i < block.Length; i++)
                {
                    Vector3 q = Center(i);
                    if (Mathf.Abs(q.x - c.x) < r && Mathf.Abs(q.z - c.z) < r) block[i] = true;
                }
            }
        }
    }
}
