using UnityEngine;

namespace MindGarden
{
    // 몽이(동반자)가 내 캐릭터를 따라다녀요.
    //  - 주인의 뒤쪽 옆 자리로 걸어오고, 멀어지면 뛰어와요.
    //  - 멈춰 있을 때는 주인 쪽을 바라봐요.
    // 모델 바꾸기: Visual Root 아래 임시 도형을 지우고 Astra 몽이 모델을 넣은 뒤,
    //             Animator를 Animator 칸에 넣으세요. ('Speed' float 값 사용)
    public class CompanionFollower : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private Transform target;
        [Tooltip("주인이 뛰면 같이 뛰도록 (없어도 돼요)")]
        [SerializeField] private PlayerMover3D targetMover;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Animator animator;

        [Header("따라가는 자리 (주인 기준, 미터)")]
        [SerializeField] private float behind = 1.0f;
        [SerializeField] private float side = 0.55f;
        [Tooltip("자리에서 이만큼 벗어나야 움직이기 시작해요")]
        [SerializeField] private float startFollowDistance = 0.4f;
        [Tooltip("주인과 이보다 가까워지지 않아요")]
        [SerializeField] private float personalSpace = 0.55f;

        [Header("속도")]
        [SerializeField] private float walkSpeed = 1.5f;
        [SerializeField] private float runSpeed = 4.0f;
        [SerializeField] private float acceleration = 7f;
        [SerializeField] private float turnSpeed = 540f;
        [Tooltip("움직일 수 있는 반지름 (미터, 섬 가운데 기준)")]
        [SerializeField] private float boundsHalfSize = 3.7f;

        [Header("임시 모델 콩콩 (Animator가 없을 때만)")]
        [SerializeField] private float hopHeight = 0.08f;
        [SerializeField] private float hopFrequency = 11f;

        public float CurrentSpeed { get; private set; }

        private readonly System.Collections.Generic.List<Vector3> path = new System.Collections.Generic.List<Vector3>();
        private float repathTime;
        private bool following;
        private float hopPhase;
        private Vector3 visualBase;
        private static readonly int SpeedId = Animator.StringToHash("Speed");

        /// <summary>지금 화면에 보이는 몸의 크기와 자리 (누르기, 말풍선 자리 잡기에 써요)</summary>
        public Bounds Body
        {
            get
            {
                if (body == null) body = (visualRoot != null ? visualRoot : transform).GetComponentInChildren<SkinnedMeshRenderer>();      // 모자나 풍선이 아니라 몽이의 몸
                return body != null ? body.bounds : new Bounds(transform.position + Vector3.up * 0.25f, Vector3.one * 0.5f);
            }
        }
        private Renderer body;

        /// <summary>제자리에서 폴짝 한 번</summary>
        public void Hop()
        {
            if (!Accessibility.ReduceMotion) hopTime = 0f;
        }
        private const float PokeHopSeconds = 0.38f;
        private float hopTime = 1f;

        /// <summary>잠깐 이쪽을 바라봐요 (따라 걸어야 할 때는 걷는 게 먼저예요)</summary>
        public void LookAt(Vector3 point, float seconds)
        {
            lookPoint = point;
            lookUntil = Time.time + seconds;
        }
        private Vector3 lookPoint;
        private float lookUntil;

        // ---------- 사진 찍기 ----------

        /// <summary>사진을 찍는 동안 서 있을 자리. null이면 평소처럼 따라다녀요</summary>
        public Vector3? PhotoSpot { get; set; }
        /// <summary>사진을 찍는 동안 바라볼 곳</summary>
        public Vector3 PhotoLook { get; set; }

        // ---------- 앉기 ----------

        /// <summary>폴짝 올라가 앉아요. ground면 땅에 다리를 뻗고 앉아요</summary>
        public void SitAt(Vector3 point, float yaw, bool ground)
        {
            Leap(point, yaw);
            sitting = true;
            legAngle = ground ? -82f : -70f;
        }

        /// <summary>폴짝 내려와서 다시 따라다녀요</summary>
        public void LeaveSeat(Vector3 point)
        {
            if (!sitting) return;
            sitting = false;
            Leap(point, transform.eulerAngles.y);
        }

        private void Leap(Vector3 point, float yaw)
        {
            path.Clear();
            following = false;
            CurrentSpeed = 0f;
            leapFrom = transform.position;
            leapTo = point;
            leapYaw = yaw;
            leapSeconds = Mathf.Clamp(Flat(point - leapFrom).magnitude / 1.6f, 0.4f, 2.2f);
            leap = 0f;
        }

        private bool sitting;
        private float leap = 1f, leapSeconds = 1f, leapYaw, legAngle, legNow;
        private Vector3 leapFrom, leapTo;
        private Transform legL, legR;
        private Quaternion restL, restR;

        private void FindLegs()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>())
            {
                if (t.name == "LegL") { legL = t; restL = t.localRotation; }
                else if (t.name == "LegR") { legR = t; restR = t.localRotation; }
            }
        }

        // 앉아 있거나 뛰어오르내리는 동안. 짧은 거리는 한 번, 멀면 여러 번 폴짝거려요
        private bool Seated()
        {
            if (leap < 1f)
            {
                leap = Mathf.Min(1f, leap + Time.deltaTime / leapSeconds);
                int hops = Mathf.Max(1, Mathf.RoundToInt(leapSeconds / 0.5f));
                Vector3 p = Vector3.Lerp(leapFrom, leapTo, leap);
                WalkMap nav = WalkMap.Current;
                if (nav != null && leap < 1f) p.y = Mathf.Max(p.y, nav.HeightAt(p));
                p.y += Mathf.Abs(Mathf.Sin(leap * hops * Mathf.PI)) * 0.16f;
                transform.position = p;
                Vector3 dir = Flat(leapTo - leapFrom);
                if (sitting && leap > 0.6f) dir = Quaternion.Euler(0f, leapYaw, 0f) * Vector3.forward;
                if (dir.sqrMagnitude > 0.0001f) Turn(dir, turnSpeed);
                return true;
            }
            if (!sitting) return false;
            Turn(Quaternion.Euler(0f, leapYaw, 0f) * Vector3.forward, turnSpeed);
            return true;
        }

        private void LateUpdate()
        {
            legNow = Mathf.MoveTowards(legNow, sitting && leap > 0.7f ? legAngle : 0f, Time.deltaTime * 320f);
            if (legL == null || legR == null || Mathf.Abs(legNow) < 0.1f) return;
            legL.localRotation = restL;
            legR.localRotation = restR;
            legL.Rotate(transform.right, legNow, Space.World);
            legR.Rotate(transform.right, legNow, Space.World);
        }

        private void OnEnable() { Walkers.Add(transform); }
        private void OnDisable() { Walkers.Remove(transform); }

        private void Start()
        {
            if (visualRoot != null) visualBase = visualRoot.localPosition;
            FindLegs();     // 동작이 시작되기 전의 다리 각도
        }

        private void Update()
        {
            if (target == null) return;
            if (Seated()) { Animate(); return; }

            Vector3 slot = target.position - target.forward * behind + target.right * side;
            if (PhotoSpot.HasValue) slot = PhotoSpot.Value;
            slot = Clamp(slot);
            WalkMap nav = WalkMap.Current;
            if (nav != null) slot = nav.NearestFree(slot);

            Vector3 to = slot - transform.position;
            to.y = 0f;
            float dist = to.magnitude;

            following = dist > (following ? 0.08f : PhotoSpot.HasValue ? 0.12f : startFollowDistance);

            float want = 0f;
            Vector3 dir = Vector3.zero;
            if (following)
            {
                dir = to / dist;
                if (nav != null && !nav.Clear(transform.position, slot))
                {
                    // 바위나 가구가 가로막으면 돌아가는 길의 다음 지점으로 가요
                    if (Time.time >= repathTime || path.Count == 0)
                    {
                        repathTime = Time.time + 0.25f;
                        nav.FindPath(transform.position, slot, path);
                    }
                    while (path.Count > 1 && Flat(path[0] - transform.position).magnitude < 0.08f) path.RemoveAt(0);
                    Vector3 next = path.Count > 0 ? Flat(path[0] - transform.position) : Vector3.zero;
                    if (next.sqrMagnitude > 0.0001f) dir = next.normalized;
                }
                else path.Clear();
                bool ownerRunning = targetMover != null && targetMover.IsRunning;
                want = (dist > 1.6f || ownerRunning) ? runSpeed : walkSpeed;
                want = Mathf.Min(want, dist * 3f + 0.2f);
            }
            CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, want, acceleration * Time.deltaTime);

            if (following && dir.sqrMagnitude > 0.0001f)
            {
                Turn(dir, turnSpeed);
                float step = Mathf.Min(CurrentSpeed * Time.deltaTime, dist);
                transform.position = Clamp(transform.position + dir * step);
            }
            else
            {
                Vector3 face = (PhotoSpot.HasValue ? PhotoLook : Time.time < lookUntil ? lookPoint : target.position) - transform.position;
                face.y = 0f;
                if (face.sqrMagnitude > 0.01f) Turn(face.normalized, turnSpeed * 0.35f);
            }

            KeepSpace();
            if (nav != null) transform.position = nav.Settle(transform.position);
            Animate();
        }

        private void Turn(Vector3 dir, float degPerSec)
        {
            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, degPerSec * Time.deltaTime);
        }

        // 주인과 겹치지 않게 살짝 밀려나요
        private void KeepSpace()
        {
            Vector3 away = transform.position - target.position;
            away.y = 0f;
            float d = away.magnitude;
            if (d < personalSpace && d > 0.0001f)
            {
                Vector3 p = Clamp(target.position + away / d * personalSpace);
                WalkMap nav = WalkMap.Current;
                if (nav == null || nav.IsFree(p)) transform.position = p;
            }
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        /// <summary>다른 곳으로 바로 옮겨요 (집에 드나들 때)</summary>
        public void Warp(Vector3 point, float yaw)
        {
            path.Clear();
            following = false;
            sitting = false;
            leap = 1f;
            CurrentSpeed = 0f;
            transform.SetPositionAndRotation(point, Quaternion.Euler(0f, yaw, 0f));
        }

        private Vector3 Clamp(Vector3 p)
        {
            if (WalkMap.Current != null) return WalkMap.Current.Clamp(p);

            // 지도가 없으면 가운데에서 boundsHalfSize(반지름)보다 멀리 못 가요
            Vector2 flat = new Vector2(p.x, p.z);
            if (flat.sqrMagnitude > boundsHalfSize * boundsHalfSize)
            {
                flat = flat.normalized * boundsHalfSize;
                p.x = flat.x;
                p.z = flat.y;
            }
            p.y = 0f;
            return p;
        }

        private void Animate()
        {
            if (animator != null)
            {
                animator.SetFloat(SpeedId, CurrentSpeed);
                if (visualRoot != null && hopTime < PokeHopSeconds)
                {
                    hopTime += Time.deltaTime;
                    float k = Mathf.Clamp01(hopTime / PokeHopSeconds);
                    visualRoot.localPosition = visualBase + Vector3.up * (4f * k * (1f - k) * 0.13f);
                }
                return;
            }
            if (visualRoot == null) return;

            float amount = Mathf.Clamp01(CurrentSpeed / Mathf.Max(walkSpeed, 0.01f));
            if (CurrentSpeed > 0.05f) hopPhase += Time.deltaTime * hopFrequency * (CurrentSpeed / Mathf.Max(walkSpeed, 0.01f));
            visualRoot.localPosition = visualBase + Vector3.up * (Mathf.Abs(Mathf.Sin(hopPhase)) * hopHeight * amount);
        }
    }
}
