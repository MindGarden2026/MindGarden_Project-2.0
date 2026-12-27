using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MindGarden
{
    // 풀(또는 꽃)을 넓은 범위에 수천 개 심고, GPU 인스턴싱으로 한 번에 그려요.
    //  - 풀 하나하나를 게임 오브젝트로 만들면 폰이 못 버텨서 이렇게 그려요.
    //  - 그래픽 품질(낮음/보통/높음)에 따라 개수가 자동으로 줄어요.
    //  - Custom Mesh 칸에 Astra가 만든 풀잎 메시를 넣으면 임시 풀 대신 그걸 써요.
    //    (메시의 버텍스 컬러 빨강 값: 뿌리 0 → 끝 1. 피벗은 뿌리.)
    // 사용법: 빈 오브젝트에 붙이고 Material 칸에 MindGarden/Grass 머티리얼을 넣으세요.
    [ExecuteAlways]
    public class GrassField : MonoBehaviour
    {
        public enum Shape { Blade, Flower }

        [Header("모양")]
        [SerializeField] private Shape shape = Shape.Blade;
        [Tooltip("비워 두면 임시 풀잎(또는 꽃)을 만들어 써요.")]
        [SerializeField] private Mesh customMesh;
        [SerializeField] private Material material;

        [Header("심을 범위 (이 오브젝트 위치 기준, 미터)")]
        [SerializeField] private Vector2 areaSize = new Vector2(7.8f, 7.8f);
        [Tooltip("켜면 네모 범위 안의 타원(원) 안에만 심어요. 둥근 섬용.")]
        [SerializeField] private bool circular = false;
        [Tooltip("0보다 크면 Clip Center(월드 좌표)에서 이 반지름 밖에는 심지 않아요. 여러 칸으로 나눈 풀밭을 둥근 섬에 맞출 때 써요.")]
        [SerializeField] private float clipRadius = 0f;
        [SerializeField] private Vector3 clipCenter = Vector3.zero;
        [Tooltip("1㎡당 개수 (그래픽 '높음' 기준). 보통·낮음에서는 자동으로 줄어요.")]
        [SerializeField] private float densityPerSquareMeter = 140f;
        [Tooltip("한 포기 높이 범위 (미터)")]
        [SerializeField] private Vector2 heightRange = new Vector2(0.25f, 0.5f);
        [Tooltip("굵기 배율 범위")]
        [SerializeField] private Vector2 widthRange = new Vector2(0.8f, 1.3f);

        [Header("무리 짓기 (꽃용)")]
        [Tooltip("0이면 고르게, 클수록 몇 군데에 무리 지어 자라요.")]
        [Range(0f, 1f)] [SerializeField] private float clumping = 0f;
        [Tooltip("무리 하나의 크기 (미터)")]
        [SerializeField] private float clumpScale = 0.8f;
        [Tooltip("숫자를 바꾸면 다른 배치가 나와요.")]
        [SerializeField] private int seed = 1;

        [Header("기타")]
        [SerializeField] private bool receiveShadows = true;

        public int InstanceCount { get; private set; }

        /// <summary>지난 프레임에 화면에 보낸 풀과 꽃의 수 (시험용 표시)</summary>
        public static int Drawn { get { return Time.frameCount - countFrame > 1 ? 0 : Time.frameCount == countFrame ? lastCount : count; } }
        private static int countFrame = -1, count, lastCount;

        // 화면에 보이는 범위. 풀밭이 여러 칸이라 카메라마다 한 프레임에 한 번만 계산해요
        private static readonly Plane[] planes = new Plane[6];
        private static Camera planesCam;
        private static int planesFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            countFrame = planesFrame = -1;
            count = lastCount = 0;
            planesCam = null;
        }

        private static bool Seen(Camera cam, Bounds bounds)
        {
            if (planesCam != cam || planesFrame != Time.frameCount || !Application.isPlaying)
            {
                planesCam = cam;
                planesFrame = Time.frameCount;
                GeometryUtility.CalculateFrustumPlanes(cam, planes);
            }
            return GeometryUtility.TestPlanesAABB(planes, bounds);
        }

        private const int BatchSize = 1023;
        private readonly List<Matrix4x4[]> batches = new List<Matrix4x4[]>();
        private readonly List<int> batchCounts = new List<int>();
        private Mesh generatedMesh;
        private MaterialPropertyBlock props;
        private bool dirty = true;
        private bool meshDirty;
        private static readonly int MeshHeightId = Shader.PropertyToID("_MeshHeight");

        private void OnEnable()
        {
            dirty = true;
            GraphicsTier.Changed += OnTierChanged;
            GrassMask.Changed += OnMaskChanged;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDisable()
        {
            GraphicsTier.Changed -= OnTierChanged;
            GrassMask.Changed -= OnMaskChanged;
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
        }

        private void OnDestroy()
        {
            if (generatedMesh == null) return;
            if (Application.isPlaying) Destroy(generatedMesh); else DestroyImmediate(generatedMesh);
        }

        private void OnValidate()
        {
            dirty = true;
            meshDirty = true;   // 모양을 바꿨을 수 있으니 임시 메시를 다음 그릴 때 다시 만들어요
        }

        private void OnTierChanged(GraphicsTierLevel level) { dirty = true; }

        // 밭이 놓이거나 옮겨졌을 때, 내 범위와 겹치면 다시 심어요
        private void OnMaskChanged(Rect area)
        {
            Vector3 c = transform.position;
            Rect mine = new Rect(c.x - areaSize.x * 0.5f, c.z - areaSize.y * 0.5f, areaSize.x, areaSize.y);
            if (mine.Overlaps(area)) dirty = true;
        }

        /// <summary>배치를 다시 만들어요 (범위·개수를 코드에서 바꿨을 때).</summary>
        public void MarkDirty() { dirty = true; }

        private void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            if (material == null || cam == null) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;

            if (transform.hasChanged) { dirty = true; transform.hasChanged = false; }
            // 화면 밖이면 자료를 보내지 않아요 (방이나 산책길에 있을 때는 정원 풀 전체가 쉬어요)
            Bounds bounds = WorldBounds();
            if (!Seen(cam, bounds)) return;
            if (dirty) Rebuild();

            Mesh mesh = CurrentMesh();
            if (mesh == null || batches.Count == 0) return;
            if (!material.enableInstancing) material.enableInstancing = true;

            if (props == null) props = new MaterialPropertyBlock();
            props.SetFloat(MeshHeightId, MeshHeight(mesh));

            RenderParams rp = new RenderParams(material);
            rp.camera = cam;
            rp.layer = gameObject.layer;
            rp.receiveShadows = receiveShadows;
            rp.shadowCastingMode = ShadowCastingMode.Off;
            rp.worldBounds = bounds;
            rp.matProps = props;

            for (int i = 0; i < batches.Count; i++)
                Graphics.RenderMeshInstanced(rp, mesh, 0, batches[i], batchCounts[i]);

            if (cam.cameraType != CameraType.Game) return;
            if (countFrame != Time.frameCount) { lastCount = count; count = 0; countFrame = Time.frameCount; }
            count += InstanceCount;
        }

        private Mesh CurrentMesh()
        {
            if (customMesh != null) return customMesh;
            if (meshDirty && generatedMesh != null)
            {
                if (Application.isPlaying) Destroy(generatedMesh); else DestroyImmediate(generatedMesh);
                generatedMesh = null;
            }
            meshDirty = false;
            if (generatedMesh == null) generatedMesh = shape == Shape.Blade ? BuildBlade() : BuildFlower();
            return generatedMesh;
        }

        private static float MeshHeight(Mesh m)
        {
            return Mathf.Max(0.01f, m.bounds.max.y);
        }

        private Bounds WorldBounds()
        {
            Vector3 size = new Vector3(areaSize.x + 2f, heightRange.y * 2f + 2f, areaSize.y + 2f);
            return new Bounds(transform.position + Vector3.up * (size.y * 0.25f), size);
        }

        private void Rebuild()
        {
            dirty = false;
            batches.Clear();
            batchCounts.Clear();
            InstanceCount = 0;

            Mesh mesh = CurrentMesh();
            if (mesh == null) return;
            float meshH = MeshHeight(mesh);

            float area = Mathf.Max(0f, areaSize.x * areaSize.y);
            int target = Mathf.RoundToInt(area * densityPerSquareMeter * GraphicsTier.GrassDensityScale);
            if (target <= 0) return;

            System.Random rnd = new System.Random(seed);
            Vector3 origin = transform.position;
            Quaternion baseRot = transform.rotation;
            float offX = seed * 13.37f, offY = seed * 7.77f;
            float threshold = clumping * 0.75f;

            Matrix4x4[] current = null;
            int n = 0, placed = 0, attempts = 0, masked = 0;
            int maxAttempts = target * 6 + 10;

            while (placed < target && attempts < maxAttempts)
            {
                attempts++;
                float lx = ((float)rnd.NextDouble() - 0.5f) * areaSize.x;
                float lz = ((float)rnd.NextDouble() - 0.5f) * areaSize.y;
                if (circular)
                {
                    float ex = lx / (areaSize.x * 0.5f), ez = lz / (areaSize.y * 0.5f);
                    if (ex * ex + ez * ez > 1f) continue;
                }

                if (clumping > 0f)
                {
                    float noise = Mathf.PerlinNoise(lx / clumpScale + offX, lz / clumpScale + offY);
                    if (noise < threshold) continue;
                }

                float h = Mathf.Lerp(heightRange.x, heightRange.y, (float)rnd.NextDouble());
                float w = Mathf.Lerp(widthRange.x, widthRange.y, (float)rnd.NextDouble());
                float yaw = (float)rnd.NextDouble() * 360f;
                Vector3 pos = origin + baseRot * new Vector3(lx, 0f, lz);
                if (clipRadius > 0f)
                {
                    float dx = pos.x - clipCenter.x, dz = pos.z - clipCenter.z;
                    if (dx * dx + dz * dz > clipRadius * clipRadius) continue;
                }

                // 밭·돌길 자리는 비워요. 심은 셈 치고 넘어가서, 옆의 풀 배치는 그대로예요.
                if (GrassMask.Blocked(pos.x, pos.z)) { placed++; masked++; continue; }

                if (current == null || n == BatchSize)
                {
                    if (current != null) { batches.Add(current); batchCounts.Add(n); }
                    current = new Matrix4x4[BatchSize];
                    n = 0;
                }
                current[n++] = Matrix4x4.TRS(pos, baseRot * Quaternion.Euler(0f, yaw, 0f), new Vector3(w, h / meshH, w));
                placed++;
            }

            if (current != null && n > 0) { batches.Add(current); batchCounts.Add(n); }
            InstanceCount = placed - masked;
        }

        // ---------- 임시 메시 ----------

        // 높이 1m짜리 풀잎 한 장 (삼각형 5개). 실제 높이는 Height Range로 줄여요.
        private static Mesh BuildBlade()
        {
            float[] hs = { 0f, 0.4f, 0.75f };
            float[] ws = { 0.05f, 0.044f, 0.028f };   // 넓적한 풀잎: 겹쳐 보여서 부드러워요
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            for (int i = 0; i < hs.Length; i++)
            {
                float z = hs[i] * hs[i] * 0.15f;   // 살짝 앞으로 휜 모양
                v.Add(new Vector3(-ws[i], hs[i], z));
                v.Add(new Vector3(ws[i], hs[i], z));
                c.Add(new Color(hs[i], 0f, 0f, 1f));
                c.Add(new Color(hs[i], 0f, 0f, 1f));
            }
            v.Add(new Vector3(0f, 1f, 0.15f));
            c.Add(new Color(1f, 0f, 0f, 1f));

            int[] tris = { 0, 2, 1, 1, 2, 3, 2, 4, 3, 3, 4, 5, 4, 6, 5 };
            List<Vector3> nrm = new List<Vector3>();
            for (int i = 0; i < v.Count; i++) nrm.Add(Vector3.back);

            Mesh m = new Mesh();
            m.name = "MG_GrassBlade (임시)";
            m.SetVertices(v);
            m.SetColors(c);
            m.SetNormals(nrm);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        // 가는 줄기 + 위에서 보이는 꽃송이 (높이 약 0.86m, Height Range로 줄여요)
        private static Mesh BuildFlower()
        {
            const float stemW = 0.01f, headY = 0.85f, r = 0.08f, r2 = 0.11f;
            Vector3[] v =
            {
                new Vector3(-stemW, 0f, 0f), new Vector3(stemW, 0f, 0f),
                new Vector3(-stemW, headY, 0f), new Vector3(stemW, headY, 0f),
                new Vector3(-r, headY, -r), new Vector3(r, headY, -r), new Vector3(r, headY, r), new Vector3(-r, headY, r),
                new Vector3(0f, headY + 0.005f, -r2), new Vector3(r2, headY + 0.005f, 0f),
                new Vector3(0f, headY + 0.005f, r2), new Vector3(-r2, headY + 0.005f, 0f),
            };
            Color stemLow = new Color(0f, 0f, 0f, 1f), stemHigh = new Color(0.15f, 0f, 0f, 1f), head = new Color(1f, 0f, 0f, 1f);
            Color[] c = { stemLow, stemLow, stemHigh, stemHigh, head, head, head, head, head, head, head, head };
            Vector3[] nrm = new Vector3[v.Length];
            for (int i = 0; i < nrm.Length; i++) nrm[i] = i < 4 ? Vector3.back : Vector3.up;
            int[] tris = { 0, 2, 1, 1, 2, 3, 4, 6, 5, 4, 7, 6, 8, 10, 9, 8, 11, 10 };

            Mesh m = new Mesh();
            m.name = "MG_Flower (임시)";
            m.vertices = v;
            m.colors = c;
            m.normals = nrm;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }
    }
}
