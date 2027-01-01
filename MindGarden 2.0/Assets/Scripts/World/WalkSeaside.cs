using UnityEngine;

namespace MindGarden
{
    // 바닷가: 파도 소리와 등대 불빛
    //  - 파도 소리는 바다에 가까워질수록 커져요. 언덕 이쪽에서는 거의 들리지 않아요.
    //  - 등대는 어두워지면 켜지고, 빛줄기가 천천히 돌아요. (움직임 줄이기를 켜면 바다 쪽을 비춘 채 멈춰 있어요)
    public class WalkSeaside : MonoBehaviour
    {
        [SerializeField] private MeadowNav nav;
        [SerializeField] private Transform player;
        [SerializeField] private AudioClip waves;
        [Range(0f, 1f)] [SerializeField] private float wavesVolume = 0.42f;
        [Tooltip("빛줄기가 도는 축. 등대 불이 있는 높이에 있어요")]
        [SerializeField] private Transform beam;
        [SerializeField] private Material beamMaterial;
        [Tooltip("한 바퀴 도는 시간 (초)")]
        [SerializeField] private float turnSeconds = 16f;

        private AudioSource source;
        private Mesh mesh;
        private Renderer shaft;
        private float level;

        private void Awake()
        {
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.clip = waves;

            mesh = MakeBeam();
            GameObject go = new GameObject("Beam", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(beam, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            shaft = go.GetComponent<MeshRenderer>();
            shaft.sharedMaterial = beamMaterial;
            shaft.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shaft.receiveShadows = false;
            shaft.enabled = false;
        }

        private void OnEnable()
        {
            level = 0f;
            if (waves == null) return;
            source.Play();
            source.time = Time.timeSinceLevelLoad % waves.length;      // 화면의 파도(셰이더)와 박자를 맞춰요
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        private void Update()
        {
            // 물가 0m에서 가장 크고, 18m 떨어지면 거의 들리지 않아요
            float near = SeaTrip.Out ? 0.6f : 1f - Mathf.Clamp01(nav.ToSea(player.position) / 18f);     // 먼 바다에서는 잔잔하게
            level = Mathf.MoveTowards(level, near * near * 0.96f + 0.04f, Time.unscaledDeltaTime * 0.8f);
            source.volume = level * wavesVolume * AudioManager.AmbientLevel;

            bool lit = DayLight.LampPower > 0.02f;
            if (shaft.enabled != lit) shaft.enabled = lit;
            if (!lit) return;
            beam.localRotation = Quaternion.Euler(0f, Accessibility.ReduceMotion ? 60f : Time.time / Mathf.Max(1f, turnSeconds) * 360f % 360f, 0f);
        }

        // 두 장을 십자로 겹친, 멀어질수록 넓어지는 빛줄기 (앞뒤로 하나씩)
        private static Mesh MakeBeam()
        {
            const float Length = 46f, Narrow = 0.35f, Wide = 4.2f;
            Vector3[] v = new Vector3[16];
            Vector2[] uv = new Vector2[16];
            int[] tri = new int[24];
            for (int k = 0; k < 4; k++)
            {
                Vector3 side = k % 2 == 0 ? Vector3.up : Vector3.right, ahead = k < 2 ? Vector3.forward : Vector3.back;
                int i = k * 4;
                v[i] = ahead * 0.6f - side * Narrow;
                v[i + 1] = ahead * 0.6f + side * Narrow;
                v[i + 2] = ahead * Length + side * Wide;
                v[i + 3] = ahead * Length - side * Wide;
                uv[i] = new Vector2(0f, 0f);
                uv[i + 1] = new Vector2(0f, 1f);
                uv[i + 2] = new Vector2(1f, 1f);
                uv[i + 3] = new Vector2(1f, 0f);
                int[] order = { 0, 1, 2, 0, 2, 3 };
                for (int j = 0; j < 6; j++) tri[k * 6 + j] = i + order[j];
            }
            Mesh m = new Mesh { name = "MG_WalkBeam", vertices = v, uv = uv, triangles = tri };
            m.RecalculateBounds();
            return m;
        }
    }
}
