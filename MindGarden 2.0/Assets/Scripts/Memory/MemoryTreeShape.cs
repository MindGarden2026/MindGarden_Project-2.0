using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 추억 나무의 모양: 늘 같은 나무 한 그루가 새싹에서 아름드리나무까지 이어서 자라요.
    //  - 뼈대(MG_MemoryTree.bytes)에는 다 자란 나무의 가지가 모두 들어 있고, 자란 정도(0~1)에 따라 줄기 → 큰 가지 → 잔가지 차례로 뻗어요.
    //  - 잎 하나가 일기를 쓴 하루예요. 잎 자리는 골고루 퍼지게 차례가 정해져 있어서, 하루가 늘어도 있던 잎은 그대로 있어요.
    //  - 여기서는 계산만 해요. 화면에 세우는 것은 MemoryTree예요.
    public class MemoryTreeShape
    {
        /// <summary>이름이 바뀌는 날수와 이름</summary>
        public static readonly int[] StageDays = { 0, 3, 7, 15, 40, 90, 180, 365 };
        public static readonly string[] StageNames = { "새싹", "어린 줄기", "묘목", "어린나무", "자라는 나무", "푸른 나무", "큰 나무", "아름드리나무" };
        private static readonly float[] StageGrowth = { 0f, 0.15f, 0.30f, 0.42f, 0.57f, 0.71f, 0.85f, 1f };

        /// <summary>한 번에 보이는 가장 많은 잎 (두 해쯤). 더 많으면 요즘 것부터 달아요</summary>
        public const int MostLeaves = 730;

        private class Branch
        {
            public int parent, at, level;
            public float thick, order;
            public Vector3[] points;        // 밑동에서 잰 자리
        }

        /// <summary>잎이 달리는 자리</summary>
        public struct Spot { public Vector3 at, toward; }

        private struct Seat { public int branch, point; public float along; public Vector3 toward, full; }

        private class Limb { public Vector3[] points; public float from, to; public int level; }

        private readonly List<Branch> branches = new List<Branch>();
        private readonly List<Seat> seats = new List<Seat>();

        public MemoryTreeShape(byte[] data)
        {
            int p = 0;
            int count = Int(data, ref p);
            for (int i = 0; i < count; i++)
            {
                Branch b = new Branch { parent = Int(data, ref p), at = Int(data, ref p), level = Int(data, ref p) };
                int n = Int(data, ref p);
                b.thick = Num(data, ref p);
                b.order = Num(data, ref p);
                b.points = new Vector3[n];
                for (int k = 0; k < n; k++) b.points[k] = new Vector3(Num(data, ref p), Num(data, ref p), Num(data, ref p));
                branches.Add(b);
            }
            FindSeats();
        }

        private static int Int(byte[] d, ref int p) { p += 4; return BitConverter.ToInt32(d, p - 4); }
        private static float Num(byte[] d, ref int p) { p += 4; return BitConverter.ToSingle(d, p - 4); }

        /// <summary>일기를 쓴 날수 → 자란 정도 (0~1)</summary>
        public static float Growth(int days)
        {
            for (int i = 1; i < StageDays.Length; i++)
                if (days < StageDays[i]) return Mathf.Lerp(StageGrowth[i - 1], StageGrowth[i], (days - StageDays[i - 1]) / (float)(StageDays[i] - StageDays[i - 1]));
            return 1f;
        }

        public static int StageOf(int days)
        {
            int s = 0;
            while (s + 1 < StageDays.Length && days >= StageDays[s + 1]) s++;
            return s;
        }

        // 잎 색: 일기를 쓴 계절 (봄 연두, 여름 초록, 가을 노랑, 겨울 옅은 초록)
        private static int SeasonOf(int month) { return month >= 3 && month <= 5 ? 0 : month >= 6 && month <= 8 ? 1 : month >= 9 && month <= 11 ? 2 : 3; }

        private static float Ease(float x, float a, float b)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        // ---------- 가지 ----------

        private static readonly float[] Starts = { 0f, 0.16f, 0.40f, 0.64f }, Waits = { 0f, 0.11f, 0.20f, 0.22f };

        // 지금 나와 있는 가지들. 아직 안 나온 것은 null이에요
        private Limb[] Limbs(float g)
        {
            Limb[] list = new Limb[branches.Count];
            for (int i = 0; i < branches.Count; i++)
            {
                Branch b = branches[i];
                float start = Starts[b.level] + b.order * Waits[b.level];
                float f = b.level == 0 ? 0.20f + 0.80f * Ease(g, 0f, 0.80f) : Ease(g, start, start + 0.34f) * (0.62f + 0.38f * g);
                if ((b.parent >= 0 && list[b.parent] == null) || f < 0.10f) continue;
                Vector3 root = b.parent >= 0 ? list[b.parent].points[b.at] : new Vector3(0f, -0.02f, 0f);
                float thick = b.thick * (1f + 0.22f * Ease(g, 0.78f, 1f)) * (b.level == 0 ? 0.10f + 0.90f * Mathf.Pow(g, 1.15f) : f * (0.35f + 0.65f * g));
                Limb l = new Limb { points = new Vector3[b.points.Length], from = thick, to = thick * (b.level == 0 ? 0.52f : 0.45f), level = b.level };
                float length = f * (1f + 0.16f * Ease(g, 0.75f, 1f));
                for (int k = 0; k < l.points.Length; k++) l.points[k] = root + b.points[k] * length;
                list[i] = l;
            }
            return list;
        }

        // ---------- 잎 자리 ----------

        private void FindSeats()
        {
            Limb[] full = Limbs(1f);
            System.Random r = new System.Random(5);
            for (int i = 0; i < full.Length; i++)
                for (int k = 1; k < full[i].points.Length; k++)
                    for (int n = 0; n < 6; n++)
                    {
                        Vector3 a = full[i].points[k - 1], b = full[i].points[k], d = (b - a).normalized;
                        float t = (float)r.NextDouble(), turn = (float)r.NextDouble() * 360f;
                        Vector3 side = Quaternion.AngleAxis(turn, d) * Across(d);
                        Vector3 to = (side + d * 0.5f + new Vector3(0f, 0.10f, 0f)).normalized;
                        seats.Add(new Seat { branch = i, point = k, along = t, toward = to, full = Vector3.Lerp(a, b, t) + to * 0.05f });
                    }
        }

        private static Vector3 Across(Vector3 d) { return Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized; }

        // 잎 count개의 자리. 앞의 것부터 서로 가장 먼 자리를 골라요
        private List<Spot> Spots(Limb[] limbs, int count)
        {
            int top = 0;
            foreach (Limb l in limbs) if (l != null) top = Mathf.Max(top, l.level);
            List<Seat> open = new List<Seat>();
            foreach (Seat s in seats)
            {
                Limb l = limbs[s.branch];
                if (l == null) continue;
                bool tipOnly = top > 0 && l.level < 2 && l.level < top - 1;       // 굵은 가지에는 끝에만
                int from = tipOnly ? l.points.Length - 1 : l.level == 0 ? 4 : 1;
                if (s.point >= from) open.Add(s);
            }
            List<Spot> picked = new List<Spot>();
            if (open.Count == 0) return picked;
            float[] far = new float[open.Count];
            int next = 0;
            float best = float.MinValue;
            for (int i = 0; i < open.Count; i++)
            {
                far[i] = float.MaxValue;
                float v = open[i].full.y - open[i].full.z * 0.4f;
                if (v > best) { best = v; next = i; }
            }
            while (picked.Count < count && picked.Count < open.Count)
            {
                Seat s = open[next];
                Limb l = limbs[s.branch];
                picked.Add(new Spot { at = Vector3.Lerp(l.points[s.point - 1], l.points[s.point], s.along), toward = s.toward });
                far[next] = -1f;
                best = -1f;
                int pick = next;
                for (int i = 0; i < open.Count; i++)
                {
                    if (far[i] < 0f) continue;
                    far[i] = Mathf.Min(far[i], (open[i].full - s.full).sqrMagnitude);
                    float v = far[i] * (1f - 0.18f * open[i].full.z);       // 앞쪽(-Z)이 조금 먼저
                    if (v > best) { best = v; pick = i; }
                }
                next = pick;
            }
            return picked;
        }

        // ---------- 그리기 ----------

        private readonly List<Vector3> v = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> tris = new List<int>();
        private int leafStart;

        // 그림 한 장(MG_MemoryTree.png)에서 쓰는 자리: 왼쪽은 나무껍질, 오른쪽 위는 잎 색 칸
        private const int Bud = 12, Glow = 13, Stem = 14;
        private static Vector2 Cell(int cell, float side, float up) { return new Vector2((256f + cell * 16f + 8f + side * 4f) / 512f, 0.52f + 0.45f * up); }

        /// <summary>나무를 그려요. days는 잎이 되는 날들(이른 것이 앞), grown은 자란 정도. 잎의 자리(잎 가운데)를 돌려줘요</summary>
        public List<Vector3> Draw(Mesh mesh, IList<DateTime> days, float grown)
        {
            v.Clear();
            uv.Clear();
            tris.Clear();
            Limb[] limbs = Limbs(grown);
            int top = 0;
            float young = 0.16f + 0.84f * grown;
            bool green = grown < 0.28f;
            for (int i = 0; i < limbs.Length; i++)
            {
                Limb l = limbs[i];
                if (l == null) continue;
                top = Mathf.Max(top, l.level);
                Tube(Smooth(l.points), Mathf.Max(l.from, 0.0045f), Mathf.Max(l.to, 0.0030f), l.level == 0 ? 10 : l.from > 0.02f ? 7 : 5, l.level == 0, green, i * 0.137f);
            }
            if (grown > 0.2f)
                for (int k = 0; k < 5; k++)       // 땅 위로 드러난 뿌리
                {
                    float a = k * 1.257f + 0.4f;
                    Vector3[] root =
                    {
                        new Vector3(0.03f * Mathf.Cos(a), 0.14f, 0.03f * Mathf.Sin(a)) * young,
                        new Vector3(0.13f * Mathf.Cos(a), 0.05f, 0.13f * Mathf.Sin(a)) * young,
                        new Vector3(0.25f * Mathf.Cos(a + 0.2f) * young, -0.02f, 0.25f * Mathf.Sin(a + 0.2f) * young),
                    };
                    Tube(Smooth(root), 0.060f * young, 0.014f * young, 6, false, green, k * 0.21f);
                }
            leafStart = v.Count;

            System.Random r = new System.Random(9);
            foreach (Limb l in limbs)        // 가지 끝의 새순. 잎이 적어도 쓸쓸하지 않게
            {
                if (l == null || l.level < top - 1) continue;
                Vector3 tip = l.points[l.points.Length - 1], d = (tip - l.points[l.points.Length - 2]).normalized;
                bool sprout = grown < 0.2f;
                for (int k = -1; k <= 1; k += 2)
                    Leaf(tip, (d + new Vector3(k * (sprout ? 1.1f : 0.5f), sprout ? -0.3f : 0.3f, -0.1f)).normalized, sprout ? 0.075f : 0.045f, Bud, r);
            }

            List<Vector3> centers = new List<Vector3>();
            int count = Mathf.Min(days.Count, MostLeaves), skip = days.Count - count;
            float size = (0.085f + 0.085f * Ease(grown, 0f, 0.8f)) * Mathf.Lerp(1f, 0.84f, Mathf.InverseLerp(365f, MostLeaves, count));
            List<Spot> spots = Spots(limbs, count);
            for (int i = 0; i < spots.Count; i++)
            {
                DateTime day = days[skip + i];
                r = new System.Random(day.Year * 400 + day.DayOfYear);        // 같은 날의 잎은 늘 같은 모양
                int cell = SeasonOf(day.Month) * 3 + r.Next(3);
                float length = size * (0.88f + 0.24f * (float)r.NextDouble());
                Leaf(spots[i].at, spots[i].toward, length, cell, r);
                centers.Add(spots[i].at + spots[i].toward * (length * 0.68f));
            }
            Send(mesh);
            return centers;
        }

        /// <summary>고른 잎을 밝게 비출 때 덧그리는 조금 큰 잎</summary>
        public void DrawGlow(Mesh mesh, DateTime day, Vector3 center, float grown)
        {
            v.Clear();
            uv.Clear();
            tris.Clear();
            leafStart = 0;
            float length = (0.085f + 0.085f * Ease(grown, 0f, 0.8f)) * 1.35f;
            Vector3 up = new Vector3(0.25f, 0.9f, -0.2f).normalized;
            Leaf(center - up * (length * 0.68f), up, length, Glow, new System.Random(day.DayOfYear), new Vector3(0f, 0.15f, -1f));
            Send(mesh);
        }

        private void Send(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            Vector3[] n = mesh.normals;
            for (int i = leafStart; i < n.Length; i++) n[i] = (new Vector3(n[i].x, Mathf.Abs(n[i].y), n[i].z) + Vector3.up * 0.25f).normalized;     // 잎은 뒤집혀 있어도 위에서 빛을 받아요
            mesh.normals = n;
            mesh.RecalculateBounds();
        }

        // 꺾인 점들을 부드러운 곡선으로
        private static Vector3[] Smooth(Vector3[] p)
        {
            const int step = 3;
            Vector3[] o = new Vector3[(p.Length - 1) * step + 1];
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 a = p[Mathf.Max(i - 1, 0)], b = p[i], c = p[i + 1], d = p[Mathf.Min(i + 2, p.Length - 1)];
                for (int j = 0; j < step; j++)
                {
                    float t = j / (float)step;
                    o[i * step + j] = (b * 2f + (c - a) * t + (a * 2f - b * 5f + c * 4f - d) * (t * t) + (b * 3f - a - c * 3f + d) * (t * t * t)) * 0.5f;
                }
            }
            o[o.Length - 1] = p[p.Length - 1];
            return o;
        }

        private void Tube(Vector3[] p, float from, float to, int sides, bool flare, bool green, float shift)
        {
            int start = v.Count, last = p.Length - 1;
            Vector3 e = Vector3.zero;
            float run = shift % 0.3f;
            for (int i = 0; i <= last; i++)
            {
                Vector3 d = (p[Mathf.Min(i + 1, last)] - p[Mathf.Max(i - 1, 0)]).normalized;
                e = i == 0 ? Across(d) : (e - d * Vector3.Dot(e, d)).normalized;
                Vector3 f = Vector3.Cross(d, e);
                float t = i / (float)last, radius = Mathf.Lerp(from, to, t);
                if (i > 0) run += (p[i] - p[i - 1]).magnitude * 0.55f;
                for (int k = 0; k <= sides; k++)
                {
                    float a = Mathf.PI * 2f * k / sides;
                    float q = radius * (1f + 0.10f * Mathf.Sin(a * 3f + i * 0.7f));
                    if (flare) q *= 1f + Mathf.Max(0f, 1f - t * 5f) * (1f + 0.35f * Mathf.Sin(a * 5f));
                    v.Add(p[i] + (e * Mathf.Cos(a) + f * Mathf.Sin(a)) * q);
                    uv.Add(green ? Cell(Stem, 0f, 0.35f + 0.5f * t) : new Vector2(0.01f + 0.44f * k / sides, Mathf.Clamp(run, 0.01f, 0.99f)));
                }
            }
            int ring = sides + 1;
            for (int i = 0; i < last; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = start + i * ring + k;
                    tris.Add(a); tris.Add(a + 1); tris.Add(a + ring + 1);
                    tris.Add(a); tris.Add(a + ring + 1); tris.Add(a + ring);
                }
        }

        private static readonly float[] LeafAt = { 0f, 0.16f, 0.42f, 0.70f, 1f }, LeafWide = { 0f, 0.62f, 1f, 0.74f, 0f };

        // 가운데가 살짝 접힌 잎 하나
        private void Leaf(Vector3 at, Vector3 d, float length, int cell, System.Random r, Vector3? face = null)
        {
            Vector3 n = face ?? new Vector3((float)r.NextDouble() - 0.5f, 0.75f, -0.75f + ((float)r.NextDouble() - 0.5f) * 0.8f).normalized;
            Vector3 s = Vector3.Cross(d, n).normalized;
            n = Vector3.Cross(s, d).normalized;
            float wide = length * 0.40f, stalk = length * 0.18f;
            int b = v.Count;
            for (int i = 0; i < LeafAt.Length; i++)
            {
                float t = LeafAt[i], w = LeafWide[i] * wide;
                Vector3 c = at + d * (stalk + t * length) - n * (0.16f * length * t * t);
                v.Add(c);
                uv.Add(Cell(cell, 0f, t));
                v.Add(c + s * w + n * (w * 0.30f));
                uv.Add(Cell(cell, 1f, t));
                v.Add(c - s * w + n * (w * 0.30f));
                uv.Add(Cell(cell, -1f, t));
            }
            for (int i = 0; i < LeafAt.Length - 1; i++)
            {
                int k = b + i * 3;
                Face(k, k + 1, k + 4, k + 3);
                Face(k, k + 3, k + 5, k + 2);
            }
            // 잎자루
            int q = v.Count;
            Vector3 thin = s * Mathf.Min(0.006f, length * 0.05f), end = at + d * stalk;
            v.Add(at - thin); v.Add(at + thin); v.Add(end + thin); v.Add(end - thin);
            for (int i = 0; i < 4; i++) uv.Add(Cell(Stem, 0f, 0.1f));
            Face(q, q + 1, q + 2, q + 3);
        }

        private void Face(int a, int b, int c, int d)
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }
    }
}
