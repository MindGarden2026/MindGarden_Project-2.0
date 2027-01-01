using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MindGarden
{
    // 산책 초원의 풀과 들꽃
    //  - 4미터 칸마다 풀 포기를 심어 두고, 화면에 보이는 칸만 그려요.
    //  - 멀리 있는 칸은 포기 수를 줄여요. 어느 포기가 얼마나 멀리까지 보이는지는 순번으로 정해요 (MG_WalkGrass 셰이더와 같은 식).
    //  - 그래픽 품질이 낮으면 적게, 가까이까지만 그려요.
    public class MeadowGrass : MonoBehaviour
    {
        [SerializeField] private MeadowNav nav;
        [SerializeField] private Material grass;
        [Tooltip("들꽃 메시. 흰색, 분홍, 노랑, 파랑, 흰색 순서로 무리를 지어요")]
        [SerializeField] private Mesh[] flowers = new Mesh[0];
        [SerializeField] private Material flowerMaterial;
        [Tooltip("1㎡에 심는 포기 수 ('높음' 기준)")]
        [SerializeField] private float density = 46f;
        [SerializeField] private float flowerDensity = 10f;
        [Tooltip("풀이 나는 반지름 (미터)")]
        [SerializeField] private float radius = 30.5f;

        private const float Size = 4f;
        private const int Side = 16;                // 64m / 4m
        private const float FlowerReach = 24f;
        private const int Limit = 1000;             // 한 번에 그릴 수 있는 수

        private class Chunk
        {
            public Matrix4x4[] tufts;
            public Matrix4x4[][] flowers;
            public Bounds bounds;
        }

        private readonly Chunk[] chunks = new Chunk[Side * Side];
        private readonly Plane[] planes = new Plane[6];
        private Mesh tuft;
        private MaterialPropertyBlock props;
        private float reach = 1f;
        private int building;           // 이번 프레임에 더 심을 수 있는 칸 수

        /// <summary>지금 화면에 그리는 포기 수 (시험용 표시)</summary>
        public static int Drawn { get; private set; }

        private void OnEnable()
        {
            GraphicsTier.Changed += OnTier;
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        private void OnDisable()
        {
            GraphicsTier.Changed -= OnTier;
            RenderPipelineManager.beginCameraRendering -= Draw;
            Drawn = 0;
        }

        private void OnDestroy()
        {
            if (tuft != null) Destroy(tuft);
        }

        private void OnTier(GraphicsTierLevel tier) { System.Array.Clear(chunks, 0, chunks.Length); }

        private void Update() { building = 5; }

        /// <summary>둘레의 풀을 미리 심어요 (화면이 가려져 있는 동안)</summary>
        public void Prepare(Vector3 around)
        {
            Vector3 p = around - transform.position;
            for (int i = 0; i < chunks.Length; i++)
                if (Gap(i, p.x, p.z) < 26f && chunks[i] == null) chunks[i] = Build(i);
        }

        /// <summary>풀이 나는 자리가 바뀌었을 때 (찻집이나 온실을 지었을 때) 다시 심어요</summary>
        public void Replant(Vector3 around)
        {
            System.Array.Clear(chunks, 0, chunks.Length);
            Prepare(around);
        }

        // ---------- 그리기 ----------

        // 순번(0~1)이 r인 포기가 보이는 거리의 반대: 이 거리에서 보이는 포기의 비율
        private static float ShareAt(float d)
        {
            if (d >= 44f) return 0f;
            if (d > 25f) return 0.13f * (44f - d) / 19f;
            if (d > 13f) return 0.13f + 0.24f * (25f - d) / 12f;
            if (d > 8f) return 0.37f + 0.63f * (13f - d) / 5f;
            return 1f;
        }

        // 초원 안의 자리(x, z)에서 칸까지의 가장 가까운 거리
        private static float Gap(int i, float x, float z)
        {
            float cx = (i % Side - Side * 0.5f + 0.5f) * Size, cz = (i / Side - Side * 0.5f + 0.5f) * Size;
            float dx = Mathf.Max(0f, Mathf.Abs(x - cx) - Size * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(z - cz) - Size * 0.5f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void Draw(ScriptableRenderContext context, Camera cam)
        {
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection || grass == null || nav == null) return;
            if (tuft == null) tuft = MakeTuft();
            if (props == null) props = new MaterialPropertyBlock();
            reach = GraphicsTier.Current == GraphicsTierLevel.Low ? 0.7f : GraphicsTier.Current == GraphicsTierLevel.High ? 1.1f : 0.9f;
            props.SetFloat("_Reach", reach);
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            Vector3 eye = cam.transform.position - transform.position;

            RenderParams rp = new RenderParams(grass) { camera = cam, layer = gameObject.layer, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off, matProps = props };
            RenderParams fp = new RenderParams(flowerMaterial) { camera = cam, layer = gameObject.layer, receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off };
            int drawn = 0;
            for (int i = 0; i < chunks.Length; i++)
            {
                float d = Gap(i, eye.x, eye.z);
                if (d > 44f * reach) continue;
                Chunk c = chunks[i];
                if (c == null)
                {
                    if (building <= 0) continue;
                    building--;
                    chunks[i] = c = Build(i);
                }
                if ((c.tufts.Length == 0 && c.flowers == null) || !GeometryUtility.TestPlanesAABB(planes, c.bounds)) continue;

                rp.worldBounds = c.bounds;
                int n = Mathf.Min(c.tufts.Length, Mathf.CeilToInt(c.tufts.Length * ShareAt(d / reach)));
                if (n > 0) Graphics.RenderMeshInstanced(rp, tuft, 0, c.tufts, n);
                drawn += n;

                if (c.flowers == null || flowerMaterial == null || d > FlowerReach * reach) continue;
                float share = Mathf.Clamp01(1.15f - d / (FlowerReach * reach));
                fp.worldBounds = c.bounds;
                for (int k = 0; k < c.flowers.Length; k++)
                {
                    int m = c.flowers[k] == null ? 0 : Mathf.CeilToInt(c.flowers[k].Length * share);
                    if (m > 0) Graphics.RenderMeshInstanced(fp, flowers[k], 0, c.flowers[k], Mathf.Min(m, c.flowers[k].Length));
                }
            }
            Drawn = drawn;
        }

        // ---------- 심기 ----------

        private Chunk Build(int i)
        {
            Vector3 origin = transform.position;
            float x0 = (i % Side - Side * 0.5f) * Size, z0 = (i / Side - Side * 0.5f) * Size;
            System.Random rnd = new System.Random(i * 7919 + 13);
            float scale = GraphicsTier.GrassDensityScale;
            int count = Mathf.Min(Limit, Mathf.RoundToInt(density * Size * Size * scale));
            List<Vector4> found = new List<Vector4>(count);       // x, z, 풀 정도, 방향
            float low = float.MaxValue, high = float.MinValue;
            for (int k = 0; k < count; k++)
            {
                float x = x0 + (float)rnd.NextDouble() * Size, z = z0 + (float)rnd.NextDouble() * Size, yaw = (float)rnd.NextDouble() * 360f;
                if (x * x + z * z > radius * radius) continue;
                float g = nav.GrassAt(x, z);
                if (g < 0.05f) continue;
                found.Add(new Vector4(x, z, g * Mathf.Lerp(0.75f, 1.2f, (float)rnd.NextDouble()), yaw));
            }

            Chunk c = new Chunk { tufts = new Matrix4x4[found.Count] };
            for (int k = 0; k < found.Count; k++)
            {
                Vector4 f = found[k];
                Vector3 p = origin + new Vector3(f.x, 0f, f.y);
                p.y = nav.HeightAt(p) - 0.015f;
                low = Mathf.Min(low, p.y);
                high = Mathf.Max(high, p.y);
                float wide = Mathf.Lerp(1f, f.z, 0.5f), rank = (k + 0.5f) / found.Count;
                // 앞뒤 굵기에 순번을 담아 셰이더에 보내요
                c.tufts[k] = Matrix4x4.TRS(p, Quaternion.Euler(0f, f.w, 0f), new Vector3(wide, f.z, wide * (0.8f + 0.4f * rank)));
            }
            Flowers(c, origin, x0, z0, rnd, scale, ref low, ref high);
            if (low > high) low = high = origin.y;
            Vector3 middle = new Vector3(origin.x + x0 + Size * 0.5f, (low + high) * 0.5f + 0.2f, origin.z + z0 + Size * 0.5f);
            c.bounds = new Bounds(middle, new Vector3(Size + 0.8f, high - low + 1f, Size + 0.8f));
            return c;
        }

        // 들꽃은 종류마다 무리를 지어 피어요
        private void Flowers(Chunk c, Vector3 origin, float x0, float z0, System.Random rnd, float scale, ref float low, ref float high)
        {
            if (flowers.Length == 0) return;
            List<Matrix4x4>[] list = new List<Matrix4x4>[flowers.Length];
            int count = Mathf.RoundToInt(flowerDensity * Size * Size * scale);
            for (int k = 0; k < count; k++)
            {
                float x = x0 + (float)rnd.NextDouble() * Size, z = z0 + (float)rnd.NextDouble() * Size;
                float r = (float)rnd.NextDouble(), size = Mathf.Lerp(1.05f, 1.45f, (float)rnd.NextDouble()), yaw = (float)rnd.NextDouble() * 360f;
                if (x * x + z * z > radius * radius || nav.GrassAt(x, z) < 0.62f) continue;
                int kind = 0;
                float best = -1f;
                for (int i = 0; i < flowers.Length; i++)
                {
                    float v = Mathf.Sin(x * 0.9f + i * 2.1f + Mathf.Sin(z * 0.7f + i)) * Mathf.Sin(z * 0.8f + i * 1.3f);
                    if (v > best) { best = v; kind = i; }
                }
                if (best < 0.66f + r * 0.28f) continue;
                Vector3 p = origin + new Vector3(x, 0f, z);
                p.y = nav.HeightAt(p) - 0.01f;
                low = Mathf.Min(low, p.y);
                high = Mathf.Max(high, p.y);
                if (list[kind] == null) list[kind] = new List<Matrix4x4>();
                list[kind].Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * size));
            }
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == null) continue;
                if (c.flowers == null) c.flowers = new Matrix4x4[flowers.Length][];
                c.flowers[i] = list[i].ToArray();
            }
        }

        // 풀잎 13장이 모인 포기 하나 (높이 약 30cm)
        private static Mesh MakeTuft()
        {
            System.Random rnd = new System.Random(5);
            System.Func<float, float, float> range = (a, b) => a + (b - a) * (float)rnd.NextDouble();
            List<Vector3> v = new List<Vector3>(), nrm = new List<Vector3>();
            List<Color> col = new List<Color>();
            List<int> tris = new List<int>();
            for (int i = 0; i < 13; i++)
            {
                float turn = range(0f, 6.283f), away = Mathf.Sqrt((float)rnd.NextDouble()) * 0.12f, face = range(0f, 6.283f), lean = range(0f, 6.283f);
                float h = range(0.15f, 0.31f), w = 0.0095f * range(0.75f, 1.3f), l = h * range(0.15f, 0.6f);
                Vector3 at = new Vector3(Mathf.Cos(turn) * away, 0f, Mathf.Sin(turn) * away);
                Vector3 side = new Vector3(Mathf.Cos(face), 0f, Mathf.Sin(face)) * w, bend = new Vector3(Mathf.Cos(lean), 0f, Mathf.Sin(lean)) * l;
                int n = v.Count;
                v.Add(at - side); v.Add(at + side);
                v.Add(at + side * 0.75f + bend * 0.34f + Vector3.up * h * 0.58f); v.Add(at - side * 0.75f + bend * 0.34f + Vector3.up * h * 0.58f);
                v.Add(at + bend + Vector3.up * h * 0.97f);
                for (int k = 0; k < 5; k++)
                {
                    nrm.Add(new Vector3(-Mathf.Sin(face), 0f, Mathf.Cos(face)));
                    col.Add(new Color(k < 2 ? 0f : k < 4 ? 0.5f : 1f, 0f, 0f, 1f));
                }
                tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3, n + 3, n + 2, n + 4 });
            }
            Mesh m = new Mesh { name = "MG_WalkTuft" };
            m.SetVertices(v);
            m.SetNormals(nrm);
            m.SetColors(col);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
