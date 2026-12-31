using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace MindGarden
{
    // 내 캐릭터 이동 (3D)
    //  - 땅을 톡 누르면 그곳으로 걸어가요.
    //  - 꾹 누르고 있으면 손가락을 따라 뛰어요. 손을 떼면 멈춰요.
    //  - 두 손가락(확대·축소) 중에는 움직이지 않아요.
    //  - 산책 중에는 옆으로 밀어서 둘러볼 수 있고 (DragHandler), 조이스틱으로도 걸어요 (WalkStick).
    // 모델 바꾸기: Visual Root 아래 임시 도형을 지우고 Astra 모델을 넣은 뒤,
    //             모델의 Animator를 Animator 칸에 끌어다 놓으세요. ('Speed' float 값으로 걷기·뛰기 전환)
    public class PlayerMover3D : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private Camera cam;
        [Tooltip("겉모습(모델)이 들어 있는 자식 오브젝트")]
        [SerializeField] private Transform visualRoot;
        [Tooltip("모델에 Animator가 있으면 넣으세요. 비워 두면 임시 모델을 통통 튀게 해요.")]
        [SerializeField] private Animator animator;
        [Tooltip("누른 자리에 잠깐 보이는 표시 (없어도 돼요)")]
        [SerializeField] private Transform tapMarker;

        [Header("속도")]
        [SerializeField] private float walkSpeed = 1.6f;
        [SerializeField] private float runSpeed = 3.8f;
        [SerializeField] private float acceleration = 8f;
        [SerializeField] private float turnSpeed = 720f;
        [Tooltip("이 시간(초)보다 오래 누르고 있으면 뛰어요")]
        [SerializeField] private float holdToRunSeconds = 0.3f;

        [Header("다닐 수 있는 범위 (정원 중심에서 미터)")]
        [Tooltip("움직일 수 있는 반지름 (미터, 섬 가운데 기준)")]
        [SerializeField] private float boundsHalfSize = 3.7f;
        [SerializeField] private LayerMask groundMask = ~0;

        [Header("임시 모델 흔들림 (Animator가 없을 때만)")]
        [SerializeField] private float bobHeight = 0.06f;
        [SerializeField] private float bobFrequency = 9f;

        public float CurrentSpeed { get; private set; }
        public bool IsRunning { get; private set; }
        /// <summary>켜면 화면을 눌러도 움직이지 않아요 (정원 가꾸기 중)</summary>
        public bool InputLocked { get; set; }
        /// <summary>물주기·수확 동작 중이라 잠깐 움직이지 않아요</summary>
        public bool Busy { get; set; }
        /// <summary>앉아 있어요. 걷지는 않지만 둘러보고 누를 수는 있어요 (WalkRest)</summary>
        public bool Seated
        {
            get { return seated; }
            set
            {
                seated = value;
                runMode = false;
                CurrentSpeed = 0f;
                Stop();
            }
        }
        private bool seated;
        public float WalkSpeed { get { return walkSpeed; } }
        public float RunSpeed { get { return runSpeed; } }
        public float BoundsHalfSize { get { return boundsHalfSize; } }

        /// <summary>땅을 톡 눌렀을 때 먼저 물어봐요. true를 돌려주면 그곳으로 걷지 않아요 (밭 누르기용).</summary>
        public System.Func<Ray, bool> TapHandler { get; set; }

        /// <summary>꾹 누르기 시작할 때 먼저 물어봐요. true를 돌려주면 뛰지 않아요 (식물 정보 보기용).</summary>
        public System.Func<Ray, bool> HoldHandler { get; set; }
        private bool held;

        /// <summary>누른 채로 밀 때 불러요 (화면에서 움직인 만큼). 비어 있으면 미는 동작은 쓰지 않아요. 산책 카메라가 써요.</summary>
        public System.Action<Vector2> DragHandler { get; set; }
        private bool looking;
        private Vector2 pressAt;

        private readonly List<Vector3> path = new List<Vector3>();   // 지나갈 지점들 (마지막이 도착점)
        private int pathAt;
        private float repathTime;
        private System.Action onArrive;
        private Vector3 faceAt;
        private bool faceOnArrive;
        private bool hasTarget;
        private bool pressing, runMode;
        private float pressTime;
        private Vector2 lastPointer;
        private float bobPhase;
        private Vector3 visualBase;
        private float markerTime;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();

        private void Start()
        {
            if (cam == null) cam = Camera.main;
            if (visualRoot != null) visualBase = visualRoot.localPosition;
            if (tapMarker != null) tapMarker.gameObject.SetActive(false);
        }

        private void OnEnable() { Walkers.Add(transform); }
        private void OnDisable() { Walkers.Remove(transform); }

        private void Update()
        {
            ReadInput();
            Move();
            if (!seated && WalkMap.Current != null) transform.position = WalkMap.Current.Settle(transform.position);
            Animate();
            UpdateMarker();
        }

        // ---------- 입력 ----------

        /// <summary>손가락(또는 마우스) 하나의 상태. 두 손가락이면 false.</summary>
        private bool ReadPointer(out Vector2 pos, out bool down)
        {
            pos = lastPointer;
            down = false;

            Touchscreen ts = Touchscreen.current;
            if (ts != null)
            {
                int count = 0;
                Vector2 first = Vector2.zero;
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed || IsStick(t)) continue;
                    if (count == 0) first = t.position.ReadValue();
                    count++;
                }
                if (count >= 2 || PortraitCameraRig.IsPinching) return false;
                if (count == 1) { pos = first; down = true; return true; }
            }

            Mouse m = Mouse.current;
            if (m != null && (m.leftButton.isPressed || pressing))
            {
                if (m.leftButton.isPressed) { pos = m.position.ReadValue(); down = true; }
            }
            return true;
        }

        /// <summary>조이스틱을 누르고 있는 손가락인지</summary>
        public static bool IsStick(UnityEngine.InputSystem.Controls.TouchControl t)
        {
            return WalkStick.TouchId != 0 && t.touchId.ReadValue() == WalkStick.TouchId;
        }

        private void ReadInput()
        {
            // 창이 열려 있는 동안에는 걷던 것도 멈추고 가만히 서 있어요
            if (InputLocked || Busy || GardenUIBase.AnyWindowOpen)
            {
                pressing = false;
                runMode = false;
                Stop();
                return;
            }

            if (WalkStick.Held)
            {
                // 조이스틱으로 걷는 동안 다른 손가락은 둘러보기만 해요
                if (hasTarget) Stop();
                runMode = false;
                looking = true;
            }

            Vector2 pos;
            bool down;
            if (!ReadPointer(out pos, out down))
            {
                // 확대·축소 시작: 누르던 것은 취소
                pressing = false;
                if (runMode) { runMode = false; Stop(); }
                return;
            }

            if (down)
            {
                if (!pressing)
                {
                    if (IsOverUI(pos) || DevOverlay.BlocksPointer(pos)) return;
                    pressing = true;
                    pressTime = Time.time;
                    runMode = false;
                    held = false;
                    looking = WalkStick.Held;
                    pressAt = lastPointer = pos;
                }
                if (DragHandler != null && !runMode && !held)
                {
                    if (!looking && (pos - pressAt).magnitude > Screen.width * 0.03f) looking = true;
                    if (looking)
                    {
                        DragHandler(pos - lastPointer);
                        lastPointer = pos;
                        return;
                    }
                }
                lastPointer = pos;

                if (held || seated) return;       // 정보 창을 보는 중이거나 앉아 있어요
                if (!runMode && Time.time - pressTime >= holdToRunSeconds)
                {
                    if (cam != null && HoldHandler != null && HoldHandler(cam.ScreenPointToRay(pos)))
                    {
                        held = true;
                        return;
                    }
                    runMode = true;
                }

                Vector3 p;
                if (runMode && RaycastGround(pos, out p))
                {
                    // 손가락을 따라가는 동안 길은 잠깐씩만 다시 찾아요
                    if (!IsRunning || Time.time >= repathTime)
                    {
                        repathTime = Time.time + 0.12f;
                        SetPath(p);
                    }
                    IsRunning = true;
                    HideMarker();
                }
            }
            else if (pressing)
            {
                pressing = false;
                if (held) { held = false; return; }
                if (looking) { looking = false; return; }     // 둘러본 것이라 걷지 않아요
                Vector3 p;
                if (runMode)
                {
                    runMode = false;      // 손을 떼면 멈춰요
                    Stop();
                }
                else if (cam != null && TapHandler != null && TapHandler(cam.ScreenPointToRay(lastPointer)))
                {
                    // 밭을 눌렀어요: 어디로 갈지는 PlotInteraction이 정해요
                }
                else if (!seated && RaycastGround(lastPointer, out p))
                {
                    SetPath(p);           // 톡: 그곳으로 걸어가요
                    IsRunning = false;
                    if (path.Count > 0) ShowMarker(path[path.Count - 1]);
                }
            }
        }

        /// <summary>이 화면 위치에 버튼 같은 UI가 있는지</summary>
        public static bool IsOverUI(Vector2 pos)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;
            PointerEventData ped = new PointerEventData(es);
            ped.position = pos;
            uiHits.Clear();
            es.RaycastAll(ped, uiHits);
            return uiHits.Count > 0;
        }

        private bool RaycastGround(Vector2 screenPos, out Vector3 point)
        {
            point = Vector3.zero;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);
            RaycastHit hit;
            if (Physics.Raycast(ray, out hit, 200f, groundMask, QueryTriggerInteraction.Ignore))
            {
                point = ClampToBounds(hit.point);
                return true;
            }
            Plane ground = new Plane(Vector3.up, Vector3.zero);
            float enter;
            if (ground.Raycast(ray, out enter))
            {
                point = ClampToBounds(ray.GetPoint(enter));
                return true;
            }
            return false;
        }

        private Vector3 ClampToBounds(Vector3 p)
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

        // ---------- 이동 ----------

        /// <summary>이 자리까지 걸어간 뒤 lookAt을 바라보고 arrived를 불러요. 도중에 다른 곳을 누르면 취소돼요.</summary>
        public void WalkTo(Vector3 point, Vector3 lookAt, System.Action arrived)
        {
            SetPath(point);
            IsRunning = false;
            onArrive = arrived;
            faceAt = lookAt;
            faceOnArrive = true;
            HideMarker();
        }

        /// <summary>다른 곳으로 바로 옮겨요 (집에 드나들 때)</summary>
        public void Warp(Vector3 point, float yaw)
        {
            Stop();
            CurrentSpeed = 0f;
            transform.SetPositionAndRotation(point, Quaternion.Euler(0f, yaw, 0f));
        }

        private void SetPath(Vector3 goal)
        {
            onArrive = null;
            faceOnArrive = false;
            pathAt = 0;
            WalkMap nav = WalkMap.Current;
            if (nav != null) nav.FindPath(transform.position, goal, path);
            else { path.Clear(); path.Add(goal); }
            hasTarget = path.Count > 0;
        }

        private void Stop()
        {
            hasTarget = false;
            IsRunning = false;
            onArrive = null;
            faceOnArrive = false;
            HideMarker();
        }

        private void Arrived()
        {
            System.Action done = onArrive;
            hasTarget = false;
            IsRunning = false;
            onArrive = null;
            HideMarker();
            if (done != null) done();
        }

        private void Move()
        {
            float wantSpeed = 0f;
            Vector3 dir = Vector3.zero;
            float dist = 0f;

            if (hasTarget)
            {
                Vector3 to = path[pathAt] - transform.position;
                to.y = 0f;
                dist = to.magnitude;
                while (pathAt < path.Count - 1 && dist < 0.08f)     // 꺾이는 지점을 지나면 다음 지점으로
                {
                    pathAt++;
                    to = path[pathAt] - transform.position;
                    to.y = 0f;
                    dist = to.magnitude;
                }
                bool last = pathAt == path.Count - 1;
                float stopDist = !last ? 0f : IsRunning ? 0.15f : 0.05f;
                if (dist > stopDist)
                {
                    dir = to / dist;
                    wantSpeed = IsRunning ? runSpeed : walkSpeed;
                    if (last) wantSpeed = Mathf.Min(wantSpeed, dist * 4f + 0.3f);   // 도착 직전엔 천천히
                }
                else if (!runMode)
                {
                    Arrived();
                }
            }

            Vector2 stick = InputLocked || Busy || seated || GardenUIBase.AnyWindowOpen ? Vector2.zero : WalkStick.Value;
            if (stick != Vector2.zero && cam != null)
            {
                // 살짝 밀면 걷고, 끝까지 밀면 뛰어요. 막힌 곳에서는 옆으로 미끄러져요
                float push = stick.magnitude;
                IsRunning = push > (IsRunning ? 0.72f : 0.82f);
                wantSpeed = IsRunning ? runSpeed : walkSpeed * Mathf.Lerp(0.45f, 1f, push / 0.72f);
                Vector3 want = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f) * new Vector3(stick.x, 0f, stick.y).normalized;
                dir = Slide(want);
                if (dir == Vector3.zero) wantSpeed = 0f;
                else wantSpeed *= Mathf.Max(0.4f, Vector3.Dot(dir, want));
                dist = float.MaxValue;
            }
            else if (!hasTarget) IsRunning = false;

            CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, wantSpeed, acceleration * Time.deltaTime);
            if (dir.sqrMagnitude < 0.0001f)
            {
                // 도착해서 밭 쪽을 바라봐요
                Vector3 f = faceAt - transform.position;
                f.y = 0f;
                if (faceOnArrive && !hasTarget && f.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(f, Vector3.up), turnSpeed * Time.deltaTime);
                return;
            }

            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);

            float step = Mathf.Min(CurrentSpeed * Time.deltaTime, dist);
            Vector3 next = ClampToBounds(transform.position + dir * step);
            transform.position = next;
        }

        private static readonly float[] slideAngles = { 0f, 25f, -25f, 50f, -50f, 75f, -75f };

        // 이쪽으로 갈 수 있는지 보고, 막혔으면 비스듬히 갈 수 있는 쪽을 찾아요. 다 막혔으면 0
        private Vector3 Slide(Vector3 want)
        {
            WalkMap nav = WalkMap.Current;
            Vector3 me = transform.position;
            if (nav == null || !nav.IsFree(me)) return want;
            foreach (float a in slideAngles)
            {
                Vector3 d = Quaternion.Euler(0f, a, 0f) * want;
                Vector3 near = nav.Clamp(me + d * 0.12f), far = nav.Clamp(me + d * 0.3f);
                Vector3 went = far - me;
                went.y = 0f;
                if (nav.IsFree(near) && nav.IsFree(far) && went.magnitude > 0.2f) return d;      // 0.2보다 짧으면 초원 끝이에요
            }
            return Vector3.zero;
        }

        // ---------- 겉모습 ----------

        private void Animate()
        {
            if (animator != null)
            {
                animator.SetFloat(SpeedId, CurrentSpeed);
                return;
            }
            if (visualRoot == null) return;

            float amount = Mathf.Clamp01(CurrentSpeed / Mathf.Max(walkSpeed, 0.01f));
            if (CurrentSpeed > 0.05f) bobPhase += Time.deltaTime * bobFrequency * (CurrentSpeed / Mathf.Max(walkSpeed, 0.01f));
            visualRoot.localPosition = visualBase + Vector3.up * (Mathf.Abs(Mathf.Sin(bobPhase)) * bobHeight * amount);
        }

        private void ShowMarker(Vector3 p)
        {
            if (tapMarker == null) return;
            if (WalkMap.Current != null) p.y = WalkMap.Current.HeightAt(p);
            tapMarker.position = p + Vector3.up * 0.02f;
            tapMarker.gameObject.SetActive(true);
            markerTime = 0f;
        }

        private void HideMarker()
        {
            if (tapMarker != null) tapMarker.gameObject.SetActive(false);
        }

        private void UpdateMarker()
        {
            if (tapMarker == null || !tapMarker.gameObject.activeSelf) return;
            markerTime += Time.deltaTime;
            float s = 1f + Mathf.Sin(markerTime * 6f) * 0.12f;
            tapMarker.localScale = new Vector3(0.35f * s, tapMarker.localScale.y, 0.35f * s);
        }
    }
}
