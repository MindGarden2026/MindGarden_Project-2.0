using UnityEngine;

namespace MindGarden
{
    // 정원 전체의 바람을 정해요. 풀·꽃 셰이더가 이 값을 읽어 흔들려요.
    //  - 나중에 감정 풍경("불안하면 센 바람이 잦아듦")과 숨 고르기가 SetWind()로 바람을 바꿔요.
    //  - 내 캐릭터·몽이 위치도 셰이더에 보내서, 지나가면 풀이 비켜요.
    // 사용법: 빈 오브젝트에 붙이고 Player / Companion 칸에 내 캐릭터와 몽이를 끌어다 놓으세요.
    [ExecuteAlways]
    public class WindController : MonoBehaviour
    {
        public static WindController Instance { get; private set; }

        [Header("바람")]
        [Range(0f, 1f)] [SerializeField] private float strength = 0.3f;
        [Range(0f, 1f)] [SerializeField] private float gust = 0.2f;
        [Tooltip("바람이 지나가는 빠르기")]
        [Range(0.1f, 3f)] [SerializeField] private float speed = 1f;
        [Tooltip("바람이 부는 방향 (도, 0 = 오른쪽)")]
        [Range(0f, 360f)] [SerializeField] private float directionDegrees = 30f;

        [Header("풀을 헤치고 지나가는 대상")]
        [SerializeField] private Transform player;
        [SerializeField] private Transform companion;
        [Tooltip("이 반경 안의 풀이 옆으로 비켜요 (미터)")]
        [SerializeField] private float pushRadius = 0.6f;

        public float Strength { get { return strength; } }
        public float Gust { get { return gust; } }

        private float targetStrength, targetGust;
        private float strengthRate, gustRate;
        private float windTime;

        private static readonly int DirId = Shader.PropertyToID("_MG_WindDir");
        private static readonly int StrengthId = Shader.PropertyToID("_MG_WindStrength");
        private static readonly int GustId = Shader.PropertyToID("_MG_WindGust");
        private static readonly int TimeId = Shader.PropertyToID("_MG_WindTime");
        private static readonly int PushAId = Shader.PropertyToID("_MG_PushA");
        private static readonly int PushBId = Shader.PropertyToID("_MG_PushB");
        private static readonly int RadiusId = Shader.PropertyToID("_MG_PushRadius");

        private void OnEnable()
        {
            Instance = this;
            targetStrength = strength;
            targetGust = gust;
            Push();
        }

        private void OnDisable()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>바람을 seconds초에 걸쳐 천천히 바꿔요. seconds가 0이면 바로 바뀌어요.</summary>
        public void SetWind(float newStrength, float newGust, float seconds)
        {
            targetStrength = Mathf.Clamp01(newStrength);
            targetGust = Mathf.Clamp01(newGust);
            if (seconds <= 0f)
            {
                strength = targetStrength;
                gust = targetGust;
                strengthRate = gustRate = 0f;
            }
            else
            {
                strengthRate = Mathf.Abs(targetStrength - strength) / seconds;
                gustRate = Mathf.Abs(targetGust - gust) / seconds;
            }
        }

        private void Update()
        {
            float dt = Application.isPlaying ? Time.deltaTime : 0.016f;

            if (Application.isPlaying)
            {
                if (strengthRate > 0f) strength = Mathf.MoveTowards(strength, targetStrength, strengthRate * dt);
                if (gustRate > 0f) gust = Mathf.MoveTowards(gust, targetGust, gustRate * dt);
            }
            else
            {
                // 에디터에서 인스펙터 값을 바꾸면 그대로 따라가요
                targetStrength = strength;
                targetGust = gust;
            }

            windTime += dt * speed;
            Push();
        }

        private void Push()
        {
            float rad = directionDegrees * Mathf.Deg2Rad;
            Shader.SetGlobalVector(DirId, new Vector4(Mathf.Cos(rad), 0f, Mathf.Sin(rad), 0f));
            Shader.SetGlobalFloat(StrengthId, strength);
            Shader.SetGlobalFloat(GustId, gust);
            Shader.SetGlobalFloat(TimeId, windTime);
            Shader.SetGlobalFloat(RadiusId, pushRadius);
            Shader.SetGlobalVector(PushAId, ToPusher(player));
            Shader.SetGlobalVector(PushBId, ToPusher(companion));
        }

        private static Vector4 ToPusher(Transform t)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return Vector4.zero;
            Vector3 p = t.position;
            return new Vector4(p.x, p.y, p.z, 1f);
        }
    }
}
