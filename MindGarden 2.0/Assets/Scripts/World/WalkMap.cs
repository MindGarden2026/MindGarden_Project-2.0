using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 걸어 다닐 수 있는 자리 지도와 길 찾기. 정원(GardenNav)과 집 안(RoomNav)이 같이 써요.
    //  - 작은 칸 지도 위에서 가장 짧은 길을 찾고, 곧게 갈 수 있는 구간은 이어 붙여요.
    //  - 내 캐릭터와 몽이는 지금 있는 곳의 지도(Current)를 보고 걸어요.
    public abstract class WalkMap : MonoBehaviour
    {
        /// <summary>지금 내 캐릭터가 있는 곳의 지도</summary>
        public static WalkMap Current { get; set; }

        protected bool[] block = new bool[0];       // 걸을 수 없는 칸
        private int size;
        private float cell;
        private Vector3 corner;

        private float[] cost;
        private int[] from;
        private bool[] closed;
        private readonly List<int> heap = new List<int>();
        private readonly List<float> ranks = new List<float>();

        /// <summary>지도 만들기. corner는 X와 Z가 가장 작은 모서리예요.</summary>
        protected void Init(int cellsPerSide, float cellSize, Vector3 minCorner)
        {
            size = cellsPerSide;
            cell = cellSize;
            corner = minCorner;
            block = new bool[size * size];
            cost = new float[block.Length];
            from = new int[block.Length];
            closed = new bool[block.Length];
        }

        /// <summary>다닐 수 있는 범위 안으로 옮겨 줘요</summary>
        public abstract Vector3 Clamp(Vector3 p);

        /// <summary>이 자리의 땅 높이. 방은 평평해서 0이에요. 정원은 밭 위만 조금 높아요.</summary>
        public virtual float HeightAt(Vector3 p) { return 0f; }

        /// <summary>땅 높이에 맞춘 자리</summary>
        public Vector3 Ground(Vector3 p)
        {
            p.y = HeightAt(p);
            return p;
        }

        protected Vector3 Center(int i)
        {
            return new Vector3((i % size + 0.5f) * cell + corner.x, 0f, (i / size + 0.5f) * cell + corner.z);
        }

        private int IndexOf(Vector3 p)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((p.x - corner.x) / cell), 0, size - 1);
            int z = Mathf.Clamp(Mathf.FloorToInt((p.z - corner.z) / cell), 0, size - 1);
            return z * size + x;
        }

        public bool IsFree(Vector3 p) { return !block[IndexOf(p)]; }

        /// <summary>앉거나 누워 쉬어도 되는 자리인지. 밭은 지나갈 수는 있지만 쉬지는 않아요.</summary>
        public virtual bool CanRest(Vector3 p) { return IsFree(p); }

        /// <summary>가장 가까운 쉴 수 있는 자리. 없으면 걸을 수 있는 자리</summary>
        public Vector3 NearestRest(Vector3 p)
        {
            if (CanRest(p)) return p;
            float best = float.MaxValue;
            Vector3 found = p;
            for (int i = 0; i < block.Length; i++)
            {
                if (block[i]) continue;
                Vector3 c = Center(i);
                float d = (c.x - p.x) * (c.x - p.x) + (c.z - p.z) * (c.z - p.z);
                if (d < best && CanRest(c)) { best = d; found = c; }
            }
            return best < float.MaxValue ? found : NearestFree(p);
        }

        /// <summary>발이 땅에 닿게 높이를 조금씩 맞춰요 (서 있는 자리에 밭을 놓거나 거뒀을 때)</summary>
        public Vector3 Settle(Vector3 p)
        {
            p.y = Mathf.MoveTowards(p.y, HeightAt(p), Time.deltaTime * 2f);
            return p;
        }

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
            int n = Mathf.Max(1, Mathf.CeilToInt(d / (cell * 0.4f)));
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
            if (s != start) result.Add(s);      // 막힌 자리에 서 있었다면 먼저 밖으로 나와요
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

                int cx = c % size, cz = c / size;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        int x = cx + dx, z = cz + dz;
                        if (x < 0 || z < 0 || x >= size || z >= size) continue;
                        int k = z * size + x;
                        if (block[k] || closed[k]) continue;
                        if (dx != 0 && dz != 0 && (block[cz * size + x] || block[z * size + cx])) continue;   // 모서리를 뚫지 않게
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

        private float Guess(int a, int b)
        {
            float dx = Mathf.Abs(a % size - b % size), dz = Mathf.Abs(a / size - b / size);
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
