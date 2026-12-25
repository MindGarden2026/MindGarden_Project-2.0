using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 정원 길 찾기: 나무·바위·벤치·밭을 돌아가는 길을 알려 줘요.
    //  - 20cm 칸 지도 위에서 가장 짧은 길을 찾고, 곧게 갈 수 있는 구간은 이어 붙여요.
    //  - 고정 장애물은 장면을 만들 때 구워 두고, 밭은 놓고 옮길 때마다 다시 반영해요.
    public class GardenNav : MonoBehaviour
    {
        private const int N = 80;               // 16m를 20cm 칸으로
        private const float Cell = 0.2f;
        private const float Half = 8f;

        [SerializeField, HideInInspector] private byte[] baked = new byte[0];   // GrassMask와 같은 10cm 칸 지도
        [Tooltip("몸 크기만큼 장애물에서 떨어져 걸어요 (미터)")]
        [SerializeField] private float bodyRadius = 0.18f;
        [Tooltip("걸을 수 있는 반지름 (미터)")]
        [SerializeField] private float walkRadius = 7.2f;
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenTrees trees;

        public static GardenNav Instance { get; private set; }

        private readonly bool[] solid = new bool[N * N];    // 고정 장애물
        private readonly bool[] block = new bool[N * N];    // 고정 장애물 + 밭
        private readonly float[] cost = new float[N * N];
        private readonly int[] from = new int[N * N];
        private readonly bool[] closed = new bool[N * N];
        private readonly List<int> heap = new List<int>();
        private readonly List<float> ranks = new List<float>();

        private void OnEnable()
        {
            Instance = this;
            BuildSolid();
            Rebuild();
            if (plots != null) plots.Changed += Rebuild;
            if (trees != null) trees.Changed += Rebuild;
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (plots != null) plots.Changed -= Rebuild;
            if (trees != null) trees.Changed -= Rebuild;
        }

        // ---------- 지도 ----------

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

        private static Vector3 Center(int i)
        {
            return new Vector3((i % N + 0.5f) * Cell - Half, 0f, (i / N + 0.5f) * Cell - Half);
        }

        private static int IndexOf(Vector3 p)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((p.x + Half) / Cell), 0, N - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt((p.z + Half) / Cell), 0, N - 1);
            return z * N + x;
        }

        public bool IsFree(Vector3 p) { return !block[IndexOf(p)]; }

        /// <summary>가장 가까운 걸을 수 있는 자리</summary>
        public Vector3 NearestFree(Vector3 p)
        {
            if (IsFree(p)) return p;
            float best = float.MaxValue;
            Vector3 found = p;
            for (int i = 0; i < block.Length; i++)
            {
                if (block[i]) continue;
                Vector3 c = Center(i);
                float d = (c.x - p.x) * (c.x - p.x) + (c.z - p.z) * (c.z - p.z);
                if (d < best) { best = d; found = c; }
            }
            return found;
        }

        /// <summary>두 자리 사이를 곧게 걸어갈 수 있는지</summary>
        public bool Clear(Vector3 a, Vector3 b)
        {
            float d = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            int n = Mathf.Max(1, Mathf.CeilToInt(d / (Cell * 0.4f)));
            for (int i = 0; i <= n; i++)
                if (!IsFree(Vector3.Lerp(a, b, (float)i / n))) return false;
            return true;
        }

        // ---------- 길 찾기 ----------

        /// <summary>
        /// 걸어갈 지점들을 result에 담아요 (출발점은 빼고, 마지막이 도착점).
        /// 도착할 수 없는 곳이면 갈 수 있는 가장 가까운 곳까지의 길이에요.
        /// </summary>
        public void FindPath(Vector3 start, Vector3 goal, List<Vector3> result)
        {
            result.Clear();
            start.y = goal.y = 0f;
            Vector3 s = NearestFree(start), g = NearestFree(goal);
            if (s != start) result.Add(s);      // 밭 위에 서 있었다면 먼저 밖으로 나와요
            if (Clear(s, g)) { result.Add(g); return; }

            int si = IndexOf(s), gi = IndexOf(g);
            for (int i = 0; i < cost.Length; i++) { cost[i] = float.MaxValue; closed[i] = false; }
            heap.Clear();
            ranks.Clear();
            cost[si] = 0f;
            from[si] = -1;
            Push(si, Guess(si, gi));

            int near = si;
            while (heap.Count > 0)
            {
                int c = Pop();
                if (closed[c]) continue;
                closed[c] = true;
                if (Guess(c, gi) < Guess(near, gi)) near = c;
                if (c == gi) break;

                int cx = c % N, cz = c / N;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int x = cx + dx, z = cz + dz;
                        if (x < 0 || z < 0 || x >= N || z >= N) continue;
                        int k = z * N + x;
                        if (block[k] || closed[k]) continue;
                        if (dx != 0 && dz != 0 && (block[cz * N + x] || block[z * N + cx])) continue;   // 모서리를 뚫지 않게
                        float w = cost[c] + (dx != 0 && dz != 0 ? 1.4142f : 1f);
                        if (w >= cost[k]) continue;
                        cost[k] = w;
                        from[k] = c;
                        Push(k, w + Guess(k, gi));
                    }
            }

            // 뒤에서부터 따라가며 길을 만들고, 곧게 갈 수 있는 구간은 합쳐요
            List<Vector3> raw = new List<Vector3>();
            for (int i = near; i != -1; i = from[i]) raw.Add(Center(i));
            raw.Reverse();
            raw[0] = s;
            if (near == gi) raw.Add(g);

            int at = 0;
            while (at < raw.Count - 1)
            {
                int far = at + 1;
                for (int i = raw.Count - 1; i > at + 1; i--)
                    if (Clear(raw[at], raw[i])) { far = i; break; }
                result.Add(raw[far]);
                at = far;
            }
            if (result.Count == 0) result.Add(s);
        }

        private static float Guess(int a, int b)
        {
            float dx = Mathf.Abs(a % N - b % N), dz = Mathf.Abs(a / N - b / N);
            return Mathf.Max(dx, dz) + 0.4142f * Mathf.Min(dx, dz);
        }

        // 작은 값부터 꺼내는 목록 (이진 힙)
        private void Push(int node, float r)
        {
            heap.Add(node);
            ranks.Add(r);
            int i = heap.Count - 1;
            while (i > 0 && ranks[(i - 1) / 2] > ranks[i])
            {
                Swap(i, (i - 1) / 2);
                i = (i - 1) / 2;
            }
        }

        private int Pop()
        {
            int top = heap[0];
            int end = heap.Count - 1;
            heap[0] = heap[end];
            ranks[0] = ranks[end];
            heap.RemoveAt(end);
            ranks.RemoveAt(end);
            int i = 0;
            while (true)
            {
                int l = i * 2 + 1, r = l + 1, m = i;
                if (l < heap.Count && ranks[l] < ranks[m]) m = l;
                if (r < heap.Count && ranks[r] < ranks[m]) m = r;
                if (m == i) return top;
                Swap(i, m);
                i = m;
            }
        }

        private void Swap(int a, int b)
        {
            int t = heap[a];
            heap[a] = heap[b];
            heap[b] = t;
            float f = ranks[a];
            ranks[a] = ranks[b];
            ranks[b] = f;
        }
    }
}
