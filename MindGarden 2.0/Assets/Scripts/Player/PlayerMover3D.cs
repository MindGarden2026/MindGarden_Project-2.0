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
        public float WalkSpeed { get { return walkSpeed; } }
        public float RunSpeed { get { return runSpeed; } }
        public float BoundsHalfSize { get { return boundsHalfSize; } }

        private Vector3 target;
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
            target = transform.position;
            if (visualRoot != null) visualBase = visualRoot.localPosition;
            if (tapMarker != null) tapMarker.gameObject.SetActive(false);
        }

        private void Update()
        {
            ReadInput();
            Move();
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
                    if (!t.press.isPressed) continue;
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

        private void ReadInput()
        {
            if (InputLocked)
            {
                pressing = false;
                runMode = false;
                hasTarget = false;
                IsRunning = false;
                HideMarker();
                return;
            }

            Vector2 pos;
            bool down;
            if (!ReadPointer(out pos, out down))
            {
                // 확대·축소 시작: 누르던 것은 취소
                pressing = false;
                if (runMode) { runMode = false; hasTarget = false; IsRunning = false; }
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
                }
                lastPointer = pos;

                if (!runMode && Time.time - pressTime >= holdToRunSeconds) runMode = true;

                Vector3 p;
                if (runMode && RaycastGround(pos, out p))
                {
                    target = p;
                    hasTarget = true;
                    IsRunning = true;
                    HideMarker();
                }
            }
            else if (pressing)
            {
                pressing = false;
                Vector3 p;
                if (runMode)
                {
                    runMode = false;      // 손을 떼면 멈춰요
                    hasTarget = false;
                    IsRunning = false;
                }
                else if (RaycastGround(lastPointer, out p))
                {
                    target = p;           // 톡: 그곳으로 걸어가요
                    hasTarget = true;
                    IsRunning = false;
                    ShowMarker(p);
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
            // 둥근 섬: 가운데에서 boundsHalfSize(반지름)보다 멀리 못 가요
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

        private void Move()
        {
            float wantSpeed = 0f;
            Vector3 dir = Vector3.zero;
            float dist = 0f;

            if (hasTarget)
            {
                Vector3 to = target - transform.position;
                to.y = 0f;
                dist = to.magnitude;
                float stopDist = IsRunning ? 0.15f : 0.05f;
                if (dist > stopDist)
                {
                    dir = to / dist;
                    wantSpeed = IsRunning ? runSpeed : walkSpeed;
                    wantSpeed = Mathf.Min(wantSpeed, dist * 4f + 0.3f);   // 도착 직전엔 천천히
                }
                else if (!runMode)
                {
                    hasTarget = false;
                    IsRunning = false;
                    HideMarker();
                }
            }

            CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, wantSpeed, acceleration * Time.deltaTime);
            if (dir.sqrMagnitude < 0.0001f) return;

            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);

            float step = Mathf.Min(CurrentSpeed * Time.deltaTime, dist);
            Vector3 next = ClampToBounds(transform.position + dir * step);
            transform.position = next;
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
