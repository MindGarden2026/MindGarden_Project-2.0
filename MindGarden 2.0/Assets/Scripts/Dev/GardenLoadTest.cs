#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace MindGarden
{
    // 꽉 찬 정원 시험 (에디터와 개발용 빌드에서만)
    //  - 빈 땅을 밭 44칸과 가구로 잠깐 채우고, 가볍게 그리기를 끈 것과 켠 것을 번갈아 재요.
    //  - 모습만 세우는 거라 저장되지 않아요. 끝나면 모두 치워요.
    //  - 꽉 찬 채로 그림자, 풀, 화면 크기를 하나씩 빼 봐요. 많이 빨라지는 것이 느리게 하는 범인이에요.
    //  - 결과는 화면과 Console에 나와요. 어떤 모델이 삼각형을 많이 쓰는지는 Console에만 적어요.
    public class GardenLoadTest : MonoBehaviour
    {
        private const int Plots = 44;
        private const float Settle = 1.2f, Measure = 3f;

        public static GardenLoadTest Instance { get; private set; }
        public bool Running { get; private set; }
        public string Result { get; private set; }

        private ProfilerRecorder draws, passes, triangles;
        private readonly FrameTiming[] timing = new FrameTiming[1];
        private readonly StringBuilder lines = new StringBuilder();
        private GameObject root;
        private Light sun;
        private LightShadows kept = LightShadows.Soft;
        private GrassField[] fields = new GrassField[0];
        private int plotCount, pieceCount;

        public static void Begin(GameObject host)
        {
            if (Instance == null) Instance = host.AddComponent<GardenLoadTest>();
            if (!Instance.Running) Instance.StartCoroutine(Instance.Run());
        }

        public void Clear() { if (!Running) Result = null; }

        private void OnDisable()
        {
            if (Running) Restore();
            Running = false;
        }

        private IEnumerator Run()
        {
            Running = true;
            draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            Application.targetFrameRate = 120;
            lines.Clear();
            lines.AppendLine(string.Format("{0}  {1}x{2}  {3}", SystemInfo.deviceModel, Screen.width, Screen.height, GraphicsTier.Current));
            lines.AppendLine(SystemInfo.graphicsDeviceName + "  " + SystemInfo.graphicsDeviceType);

            sun = null;
            foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (l.type == LightType.Directional) sun = l;
            fields = FindObjectsByType<GrassField>(FindObjectsInactive.Exclude);

            yield return Stage("Now old", true);
            yield return Stage("Now new", false);
            Debug.Log("[성능 시험] 지금 정원에서 많이 쓰는 모델\n" + Heavy());
            Fill();
            lines.AppendLine(string.Format("Full: plots {0}, furniture {1}", plotCount, pieceCount));
            yield return Stage("Full old", true);
            yield return Stage("Full new", false);
            Debug.Log("[성능 시험] 꽉 찬 정원에서 많이 쓰는 모델\n" + Heavy());
            if (sun != null)
            {
                kept = sun.shadows;
                sun.shadows = LightShadows.None;
                yield return Stage("No shadow", false);
                sun.shadows = kept;
            }
            foreach (GrassField f in fields) f.enabled = false;
            yield return Stage("No grass", false);
            foreach (GrassField f in fields) f.enabled = true;
            if (!Application.isEditor) yield return Stage("Scale 0.7", false, 0.7f);

            Restore();
            Result = lines.ToString();
            Debug.Log("[성능 시험]\n" + Result);
            Running = false;
        }

        private IEnumerator Stage(string title, bool old, float scale = 0f)
        {
            RenderWeight.Try(old, scale);
            MarkSolid(!old);
            Result = lines + title + "...";
            // 화면이 잠깐 멈추는 동안은 빼고, 잔잔해진 뒤부터 재요
            float calm = 0f, waited = 0f;
            while (calm < Settle && waited < 20f)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
                calm = Time.unscaledDeltaTime > 0.2f ? 0f : calm + Time.unscaledDeltaTime;
            }

            float start = Time.realtimeSinceStartup, worst = 0f;
            int frames = 0, timed = 0;
            double cpu = 0, gpu = 0;
            long d = 0, p = 0, t = 0;
            while (Time.realtimeSinceStartup - start < Measure)
            {
                yield return null;
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime * 1000f);
                d = System.Math.Max(d, draws.LastValue);
                p = System.Math.Max(p, passes.LastValue);
                t = System.Math.Max(t, triangles.LastValue);
                FrameTimingManager.CaptureFrameTimings();
                if (FrameTimingManager.GetLatestTimings(1, timing) == 0) continue;
                cpu += timing[0].cpuMainThreadFrameTime;
                gpu += timing[0].gpuFrameTime;
                timed++;
            }
            float took = Time.realtimeSinceStartup - start;
            timed = Mathf.Max(1, timed);
            lines.AppendLine(string.Format("{0}: {1:0}fps cpu {2:0.0} gpu {3:0.0} max {4:0} | d{5} p{6} {7}k s{8:0.00}", title, frames / took, cpu / timed, gpu / timed, worst, d, p, t / 1000, RenderWeight.Scale));
        }

        // 화면에 보이는 모델을 이름별로 모아서, 삼각형을 많이 쓰는 순서로 (그림자는 빼고 원래 모델 기준)
        private static string Heavy()
        {
            Dictionary<string, Vector2Int> sum = new Dictionary<string, Vector2Int>();
            int all = 0;
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!r.enabled || !r.isVisible) continue;
                MeshFilter f = r.GetComponent<MeshFilter>();
                SkinnedMeshRenderer s = r as SkinnedMeshRenderer;
                Mesh m = s != null ? s.sharedMesh : f != null ? f.sharedMesh : null;
                if (m == null) continue;
                int n = 0;
                for (int i = 0; i < m.subMeshCount; i++) n += (int)m.GetIndexCount(i) / 3;
                string key = m.name + (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off ? "" : " +그림자");
                Vector2Int had;
                sum.TryGetValue(key, out had);
                sum[key] = new Vector2Int(had.x + n, had.y + 1);
                all += n;
            }
            List<KeyValuePair<string, Vector2Int>> list = new List<KeyValuePair<string, Vector2Int>>(sum);
            list.Sort((a, b) => b.Value.x.CompareTo(a.Value.x));
            StringBuilder t = new StringBuilder("모두 " + all + ", 풀 포기 " + GrassField.Drawn + "\n");
            for (int i = 0; i < list.Count && i < 40; i++) t.AppendLine(list[i].Value.x + "  x" + list[i].Value.y + "  " + list[i].Key);
            return t.ToString();
        }

        // 가운데에서 가까운 빈 땅부터: 밭 44칸, 그다음은 가구
        private void Fill()
        {
            plotCount = pieceCount = 0;
            GardenPlots plots = FindAnyObjectByType<GardenPlots>();
            GardenFurniture furniture = FindAnyObjectByType<GardenFurniture>();
            GardenPlants plants = GardenPlants.Instance;
            if (plots == null || furniture == null || plants == null) return;

            root = new GameObject("LoadTest");
            List<Vector2Int> cells = new List<Vector2Int>();
            for (int x = -GardenPlots.HalfCells; x < GardenPlots.HalfCells; x++)
                for (int z = -GardenPlots.HalfCells; z < GardenPlots.HalfCells; z++)
                    if (plots.CanPlace(new Vector2Int(x, z))) cells.Add(new Vector2Int(x, z));
            cells.Sort((a, b) => GardenPlots.CellCenter(a).sqrMagnitude.CompareTo(GardenPlots.CellCenter(b).sqrMagnitude));

            List<ShopItem> small = new List<ShopItem>();
            foreach (ShopItem item in furniture.Items)
                if (item.model != null && PlayerShop.FootprintOf(item, 0) == Vector2Int.one) small.Add(item);

            foreach (Vector2Int c in cells)
            {
                Vector3 at = GardenPlots.CellCenter(c);
                if (plots.Count + plotCount < Plots)
                {
                    GameObject model = plants.Types[plotCount % plants.Types.Length].GetModel(PlantData.StageCount - 1);
                    Instantiate(plots.Model, Spot(at), false);
                    if (model != null) Instantiate(model, Spot(at + Vector3.up * 0.09f), false);
                    plotCount++;
                }
                else if (small.Count > 0)
                {
                    furniture.Show(small[pieceCount % small.Count], c.x, c.y, 0, root.transform);
                    pieceCount++;
                }
            }
        }

        private Transform Spot(Vector3 at)
        {
            Transform t = new GameObject("Spot").transform;
            t.SetParent(root.transform, false);
            t.position = at;
            return t;
        }

        // 에디터에서는 재질 파일이 바뀌면 안 되니 휴대폰에서만 바꿔 봐요
        private readonly List<Material> solids = new List<Material>();
        private void MarkSolid(bool on)
        {
#if !UNITY_EDITOR
            if (!on)
            {
                solids.Clear();
                foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
                    if (m.IsKeywordEnabled(RenderWeight.Solid)) { solids.Add(m); m.DisableKeyword(RenderWeight.Solid); }
            }
            else
            {
                foreach (Material m in solids) if (m != null) m.EnableKeyword(RenderWeight.Solid);
                solids.Clear();
            }
#endif
        }

        private void Restore()
        {
            MarkSolid(true);
            RenderWeight.Try(false);
            Application.targetFrameRate = FrameRateSetup.TargetFps;
            if (sun != null) sun.shadows = kept;
            foreach (GrassField f in fields) if (f != null) f.enabled = true;
            if (root != null) Destroy(root);
            draws.Dispose();
            passes.Dispose();
            triangles.Dispose();
        }
    }
}
#endif
