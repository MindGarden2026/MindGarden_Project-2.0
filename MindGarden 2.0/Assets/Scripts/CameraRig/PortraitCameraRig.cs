using UnityEngine;
using UnityEngine.InputSystem;

namespace MindGarden
{
    // 세로 화면용 정원 카메라.
    //  - 위에서 비스듬히(기본 52도) 내려다보며 내 캐릭터를 부드럽게 따라가요.
    //  - 두 손가락 벌리기·오므리기(핀치) 또는 마우스 휠로 확대·축소해요.
    // 사용법: 빈 오브젝트에 붙이고 Cam 칸에 Main Camera, Target 칸에 내 캐릭터를 넣으세요.
    public class PortraitCameraRig : MonoBehaviour
    {
        /// <summary>지금 두 손가락으로 확대·축소 중인지 (이때는 캐릭터가 움직이지 않아요)</summary>
        public static bool IsPinching { get; private set; }

        [Header("연결")]
        [SerializeField] private Camera cam;
        [SerializeField] private Transform target;

        [Header("각도")]
        [Tooltip("내려다보는 각도 (도). 클수록 위에서 내려다봐요.")]
        [Range(20f, 80f)] [SerializeField] private float pitch = 52f;
        [Tooltip("돌려 보는 각도 (도). 0이면 정원 정면.")]
        [SerializeField] private float yaw = 0f;
        [SerializeField] private float fieldOfView = 38f;

        [Header("거리 (확대·축소)")]
        [SerializeField] private float distance = 12f;
        [SerializeField] private float minDistance = 6f;
        [SerializeField] private float maxDistance = 18f;
        [SerializeField] private float pinchSensitivity = 1f;
        [SerializeField] private float wheelSensitivity = 0.001f;

        [Header("따라가기")]
        [SerializeField] private float followSmooth = 4f;
        [Tooltip("화면 중심이 정원 밖으로 나가지 않게 막는 범위 (미터)")]
        [SerializeField] private float lookClamp = 3f;
        [SerializeField] private Vector3 lookOffset = new Vector3(0f, 0.6f, 0f);

        [Header("정원 가꾸기 (위에서 보기)")]
        [Range(40f, 85f)] [SerializeField] private float overviewPitch = 66f;
        [SerializeField] private float overviewDistance = 26f;
        [Tooltip("가꾸기 패널이 아래를 가려서, 화면 중심을 이만큼(미터) 앞으로 당겨요.")]
        [SerializeField] private float overviewShift = -1.6f;

        [Header("집 안")]
        [Range(20f, 70f)] [SerializeField] private float roomPitch = 38f;
        [SerializeField] private float roomYaw = -45f;
        [SerializeField] private float roomDistance = 12f;
        [SerializeField] private float roomMinDistance = 5f;
        [SerializeField] private float roomMaxDistance = 19f;
        [Tooltip("화면 중심이 방 가운데에서 이만큼까지만 따라가요 (미터)")]
        [SerializeField] private float roomClamp = 1.1f;

        [Tooltip("방 꾸미기: 방 전체가 보이는 거리")]
        [SerializeField] private float decorDistance = 17f;
        [Tooltip("방 꾸미기: 아래 창에 가리지 않게 방을 화면 위로 올리는 정도 (미터)")]
        [SerializeField] private float decorLift = 2.1f;

        [Header("산책 (캐릭터 뒤에서 낮게)")]
        [SerializeField] private float walkFieldOfView = 62f;
        [SerializeField] private float walkDistance = 3.7f;
        [SerializeField] private float walkMinDistance = 2.4f, walkMaxDistance = 6.5f;
        [Tooltip("발밑에서 카메라까지의 높이 (미터)")]
        [SerializeField] private float walkHeight = 1.55f;
        [Tooltip("위아래 각도 (도). 0보다 작으면 하늘 쪽을 봐요.")]
        [SerializeField] private float walkPitch = -1.5f;

        private bool walking;
        private float walkYaw, walkTilt, walkZoom, lookedAt = -10f;
        private Vector3 walkFocus, walkBefore;
        private PlayerMover3D walker;

        private bool portrait;              // 캐릭터 꾸미기: 가까이서 마주 보기
        private Vector3 portraitAt;
        private float faceY, faceView, faceScreen, faceYNow, faceViewNow, faceScreenNow;
        private const float FaceLow = 8f, FaceHigh = 45f;      // 정면에서 볼 때와 가장 위에서 볼 때 (도)
        private float faceTilt = FaceLow, faceTiltNow = FaceLow;

        private bool decorating;
        private float decorBlend, decorZoom;
        private Vector3 decorFocus;

        private bool inRoom;
        private Vector3 roomCenter;
        private float roomZoom;

        private bool overview;
        private float overviewExtra, extraNow;        // 아래 창이 클 때 화면 중심을 더 당기는 정도
        private float overviewBlend;        // 0 = 평소, 1 = 위에서 보기
        private float overviewZoom;
        private Vector3 overviewFocus;

        private Vector3 focus;
        private float pinchPrev = -1f;

        public void SetTarget(Transform t) { target = t; }

        /// <summary>정원 가꾸기: 위에서 내려다보기 시작</summary>
        public void BeginOverview(float extraShift = 0f)
        {
            overview = true;
            overviewExtra = extraShift;
            overviewZoom = Mathf.Clamp(overviewDistance, minDistance, maxDistance);
            overviewFocus = focus;
        }

        /// <summary>평소 카메라로 돌아가기</summary>
        public void EndOverview() { overview = false; }

        /// <summary>집 안을 비추기 시작 (내 캐릭터를 방으로 옮긴 뒤에 불러 주세요)</summary>
        public void EnterRoom(Vector3 center)
        {
            inRoom = true;
            roomCenter = center;
            roomZoom = roomDistance;
            Snap();
        }

        /// <summary>방 꾸미기: 방 전체를 비추기 시작</summary>
        public void BeginDecorate()
        {
            decorating = true;
            decorZoom = decorDistance;
            decorFocus = roomCenter;
        }

        public void EndDecorate() { decorating = false; }

        /// <summary>정원으로 돌아가기 (내 캐릭터를 정원으로 옮긴 뒤에 불러 주세요)</summary>
        public void LeaveRoom()
        {
            inRoom = false;
            decorating = false;
            decorBlend = 0f;
            Snap();
        }

        /// <summary>
        /// 캐릭터 꾸미기: at에 선 캐릭터를 마주 봐요. height(미터) 높이가 화면 아래에서 screenY(0~1) 자리에 오고,
        /// 화면 위아래로 view미터가 보여요. 처음에는 바로, 그다음부터는 부드럽게 옮겨 가요.
        /// tilt(도)는 내려다보는 각도예요. 8이면 거의 정면이에요.
        /// </summary>
        public void Portrait(Vector3 at, float height, float view, float screenY, float tilt = FaceLow)
        {
            portraitAt = at;
            faceY = height;
            faceView = view;
            faceScreen = screenY;
            faceTilt = Mathf.Clamp(tilt, FaceLow, FaceHigh);
            if (portrait) return;
            portrait = true;
            faceYNow = height;
            faceViewNow = view;
            faceScreenNow = screenY;
            faceTiltNow = faceTilt;
            Apply();
        }

        /// <summary>캐릭터 꾸미기: 보는 높이를 바꿔요. 더하면 더 위에서 내려다봐요 (도)</summary>
        public void TiltPortrait(float add) { faceTilt = Mathf.Clamp(faceTilt + add, FaceLow, FaceHigh); }

        public void EndPortrait()
        {
            if (!portrait) return;
            portrait = false;
            Apply();
        }

        // ---------- 사진 찍기 ----------

        private bool photo;
        private Vector3 photoAt;
        private Quaternion photoTurn;

        public const float PhotoFieldOfView = 38f;

        /// <summary>사진 찍기: 카메라를 이 자리에 바로 놓아요. 매 프레임 불러 주세요.</summary>
        public void Photo(Vector3 at, Quaternion turn)
        {
            photo = true;
            photoAt = at;
            photoTurn = turn;
        }

        public void EndPhoto()
        {
            if (!photo) return;
            photo = false;
            Apply();
        }

        // ---------- 이야기 장면 (튜토리얼) ----------

        private struct Shot { public Vector3 look; public float yaw, pitch, distance, lift, view, floor; }
        private Shot shot, shotNow;
        private bool filming;
        private float filmBlend;        // 1 = 이야기 장면, 0 = 평소 카메라

        public Vector3 CameraPosition { get { return cam.transform.position; } }

        /// <summary>look을 yaw·pitch 방향에서 distance만큼 떨어져 비춰요. 매 프레임 불러 주세요. 장면이 바뀌면 부드럽게 옮겨 가요.
        /// lift: 비추는 것을 화면 위로 올리는 정도 (0보다 작으면 아래로). gently면 지금 보던 곳에서 부드럽게 옮겨 가요.
        /// view: 산책 중에 쓰는 화각 (0이면 정원과 같아요). floor: 그 자리의 땅이나 물 높이. 카메라가 이보다 조금 위에 있어요</summary>
        public void Film(Vector3 look, float yaw, float pitch, float distance, float lift = 0.1f, bool gently = false, float view = 0f, float floor = 0.1f)
        {
            shot = new Shot { look = look, yaw = yaw, pitch = pitch, distance = distance, lift = lift, view = view > 0f ? view : fieldOfView, floor = floor };
            if (filming) return;
            filming = true;
            if (!gently) filmBlend = 1f;
            shotNow = shot;
        }

        /// <summary>평소 카메라로 부드럽게 돌아가기</summary>
        public void EndFilm() { filming = false; }

        private void MoveShot()
        {
            float s = Accessibility.ReduceMotion ? 1f : 1f - Mathf.Exp(-2f * Time.unscaledDeltaTime);
            shotNow.look = Vector3.Lerp(shotNow.look, shot.look, s);
            shotNow.yaw = Mathf.Lerp(shotNow.yaw, shot.yaw, s);
            shotNow.pitch = Mathf.Lerp(shotNow.pitch, shot.pitch, s);
            shotNow.distance = Mathf.Lerp(shotNow.distance, shot.distance, s);
            shotNow.lift = Mathf.Lerp(shotNow.lift, shot.lift, s);
            shotNow.view = Mathf.Lerp(shotNow.view, shot.view, s);
            shotNow.floor = Mathf.Lerp(shotNow.floor, shot.floor, s);
        }

        // 글이 화면 아래를 가려서, 비추는 것이 조금 위에 오게 해요
        private void FilmPose(out Vector3 at, out Quaternion rot)
        {
            rot = Quaternion.Euler(shotNow.pitch, shotNow.yaw, 0f);
            at = shotNow.look - rot * Vector3.up * (shotNow.distance * shotNow.lift) - rot * Vector3.forward * shotNow.distance;
            at.y = Mathf.Max(at.y, shotNow.floor + 0.35f);
        }

        // ---------- 산책 ----------

        /// <summary>산책 카메라 시작 (내 캐릭터를 초원으로 옮긴 뒤에 불러 주세요). yaw: 처음 바라보는 방향</summary>
        public void BeginWalk(float yaw)
        {
            walking = true;
            filming = false;
            filmBlend = 0f;
            walkYaw = yaw;
            walkTilt = 0f;
            walkZoom = walkDistance;
            lookedAt = headedAt = -10f;
            turnRate = 0f;
            resting = false;
            restBlend = 0f;
            walkFocus = walkBefore = target.position;
            walker = target.GetComponent<PlayerMover3D>();
            if (walker != null) walker.DragHandler = LookAround;
            Apply();
        }

        /// <summary>정원 카메라로 돌아가기 (내 캐릭터를 정원으로 옮긴 뒤에 불러 주세요)</summary>
        public void EndWalk()
        {
            walking = false;
            filming = false;
            filmBlend = 0f;
            if (walker != null) walker.DragHandler = null;
            Snap();
        }

        // ---------- 앉아서 쉬기 ----------

        private bool resting, restTurn;
        private float restYaw, restZoom, restBlend, restTilt;
        private Vector3 restShift;

        /// <summary>앉아서 쉬는 동안: 천천히 물러나며 yaw 쪽 풍경을 보여 줘요. 직접 둘러보면 그대로 둬요</summary>
        /// <param name="tilt">아래로 내려다보는 정도 (도)</param>
        public void BeginRest(float yaw, float distance, float tilt = 0f)
        {
            restTilt = tilt;
            resting = restTurn = true;
            turnRate = 0f;
            restYaw = yaw;
            restZoom = distance;
        }

        public void EndRest() { resting = false; }

        /// <summary>화면이 가려진 동안 먼 곳으로 옮겨 앉았을 때: 옮겨 가는 모습 없이 바로 그 자리를 비춰요</summary>
        /// <param name="tilt">아래로 내려다보는 정도 (도)</param>
        /// <param name="shift">내 캐릭터에서 이만큼 옮긴 곳을 가운데에 둬요</param>
        public void RestNow(float yaw, float distance, float tilt, Vector3 shift)
        {
            BeginRest(yaw, distance);
            restTurn = false;
            restBlend = 1f;
            restShift = shift;
            Jump(yaw);
            walkTilt = tilt;
        }

        /// <summary>화면이 가려진 동안 다시 걸을 자리로 옮겼을 때</summary>
        public void WalkNow(float yaw)
        {
            resting = filming = false;
            restBlend = filmBlend = 0f;
            walkZoom = walkDistance;
            restShift = Vector3.zero;
            Jump(yaw);
        }

        private void Jump(float yaw)
        {
            walkYaw = yaw;
            walkTilt = turnRate = 0f;
            lookedAt = headedAt = -10f;
            walkFocus = walkBefore = target.position;
        }

        // 손가락으로 민 만큼 둘러봐요. 위아래는 앉아서 쉴 때만 볼 수 있어요
        private const float LookSpeed = 85f;        // 화면 너비만큼 밀 때 도는 각도

        private void LookAround(Vector2 delta)
        {
            restTurn = false;
            walkYaw -= delta.x / Mathf.Max(1, Screen.width) * LookSpeed;
            if (resting) walkTilt = Mathf.Clamp(walkTilt + delta.y / Mathf.Max(1, Screen.height) * 50f, -14f, 20f);
            lookedAt = Time.time;
        }

        private void FollowWalk()
        {
            float dt = Time.deltaTime;
            Vector3 moved = target.position - walkBefore;
            moved.y = 0f;
            walkBefore = target.position;
            restBlend = Mathf.MoveTowards(restBlend, resting ? 1f : 0f, dt / (resting ? 4.5f : 1.6f));
            if (resting)
            {
                if (restTurn)
                {
                    float s = 1f - Mathf.Exp(-1.1f * dt);
                    walkYaw += Mathf.DeltaAngle(walkYaw, restYaw) * s;
                    walkTilt = Mathf.Lerp(walkTilt, restTilt, s);
                }
            }
            else
            {
                FollowHeading(moved, dt);
                walkTilt = Mathf.Lerp(walkTilt, 0f, 1f - Mathf.Exp(-3f * dt));      // 걸을 때는 위아래로 기울지 않아요
            }
            walkFocus = Vector3.Lerp(walkFocus, target.position, 1f - Mathf.Exp(-7f * dt));
        }

        // 걷는 쪽을 따라 도는 정도. [천천히]와 [빠르게]의 가장 빠른 값 (1초에 도는 각도)
        private const float SlowTurn = 45f, FastTurn = 90f, TurnGain = 1.2f;
        private const float StickTurn = 0.6f;       // 조이스틱을 미는 동안에는 이만큼 더 천천히 돌아요 (옆으로 밀면 계속 돌기 때문에)
        private const float LookHold = 1.5f;        // 직접 둘러본 뒤 그대로 두는 시간 (초)
        private float turnRate, heading, headedAt = -10f;

        // 캐릭터가 걷는 쪽이 화면 앞에 오게 따라 돌아요. 서서히 돌기 시작해서 서서히 멈추고, [고정]이면 돌지 않아요.
        //  - 조이스틱을 옆으로 밀면 그쪽으로 둥글게 돌아 걸어요.
        //  - 조이스틱을 뒤로 밀면 이쪽으로 걸어오고, 손을 떼면 그쪽을 바라봐요 (미는 동안 돌면 제자리에서 맴돌아서)
        private void FollowHeading(Vector3 moved, float dt)
        {
            if (dt <= 0f) return;
            bool walks = moved.magnitude / dt > 0.3f;
            if (walks)
            {
                heading = Quaternion.LookRotation(moved).eulerAngles.y;
                headedAt = Time.time;
            }
            float want = 0f, most = Accessibility.WalkTurn == 2 ? FastTurn : SlowTurn;
            bool settling = Time.time - headedAt < 6f && lookedAt < headedAt;       // 멈춘 뒤에도 마저 돌아요. 서서 둘러봤으면 그대로 둬요
            if (Accessibility.WalkTurn == 0) turnRate = 0f;
            else if (Time.time - lookedAt > LookHold && (walks || settling))
            {
                float turn = Mathf.DeltaAngle(walkYaw, heading), size = Mathf.Abs(turn);
                float way = size > 150f && Mathf.Abs(turnRate) > 1f ? Mathf.Sign(turnRate) : Mathf.Sign(turn);     // 거의 뒤쪽일 때 이쪽저쪽으로 흔들리지 않게
                bool stick = WalkStick.Held;
                float ease = stick ? Mathf.InverseLerp(165f, 125f, size) : 1f;
                want = Mathf.Clamp((size - (stick ? 8f : 2f)) * TurnGain, 0f, most) * way * ease * (stick ? StickTurn : 1f);
            }
            turnRate = Mathf.MoveTowards(turnRate, want, dt * (Time.time - lookedAt < 0.2f ? 400f : most * 1.7f));
            walkYaw += turnRate * dt;
        }

        private void ApplyWalk()
        {
            cam.fieldOfView = walkFieldOfView;
            float rest = Mathf.SmoothStep(0f, 1f, restBlend), zoom = Mathf.Lerp(walkZoom, restZoom, rest);
            float far = Mathf.Lerp(walkZoom / Mathf.Max(0.1f, walkDistance), 1.12f, rest), high = walkHeight * Mathf.Lerp(0.75f, 1f, far);
            Vector3 middle = walkFocus + restShift * rest, at = middle - Quaternion.Euler(0f, walkYaw, 0f) * Vector3.forward * zoom;
            float ground = WalkMap.Current != null ? WalkMap.Current.HeightAt(at) : 0f;
            at.y = Mathf.Max(middle.y + high, ground + 1.0f);      // 언덕 속으로 들어가지 않게
            float lift = Mathf.Atan2(at.y - middle.y - high, zoom) * Mathf.Rad2Deg;
            cam.transform.SetPositionAndRotation(at, Quaternion.Euler(walkPitch + walkTilt + lift * 0.9f, walkYaw, 0f));
        }

        private void Snap()
        {
            if (target != null) focus = ClampFocus(target.position);
            Apply();
        }

        /// <summary>위에서 보는 동안 화면을 끌어서 옮기기 (월드 미터)</summary>
        public void Pan(Vector3 delta)
        {
            if (overview) overviewFocus = ClampFocus(overviewFocus + delta);
            else if (decorating)
            {
                decorFocus += delta;
                decorFocus.x = Mathf.Clamp(decorFocus.x, roomCenter.x - 2f, roomCenter.x + 2f);
                decorFocus.z = Mathf.Clamp(decorFocus.z, roomCenter.z - 2f, roomCenter.z + 2f);
            }
        }

        private float Zoom
        {
            get { return walking ? (resting ? restZoom : walkZoom) : decorating ? decorZoom : inRoom ? roomZoom : overview ? overviewZoom : distance; }
            set
            {
                if (walking && resting) { restZoom = Mathf.Clamp(value, walkMinDistance, 8f); return; }
                if (walking) { walkZoom = Mathf.Clamp(value, walkMinDistance, walkMaxDistance); return; }
                float v = Mathf.Clamp(value, inRoom ? roomMinDistance : minDistance, inRoom ? roomMaxDistance : maxDistance);
                if (decorating) decorZoom = v; else if (inRoom) roomZoom = v; else if (overview) overviewZoom = v; else distance = v;
            }
        }

        private void Start()
        {
            if (cam == null) cam = Camera.main;
            if (target != null) focus = ClampFocus(target.position);
            Apply();
        }

        private void LateUpdate()
        {
            if (photo)
            {
                IsPinching = false;
                pinchPrev = -1f;
                Apply();
                return;
            }
            if (portrait)
            {
                IsPinching = false;
                pinchPrev = -1f;
                float s = 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime);
                faceYNow = Mathf.Lerp(faceYNow, faceY, s);
                faceViewNow = Mathf.Lerp(faceViewNow, faceView, s);
                faceScreenNow = Mathf.Lerp(faceScreenNow, faceScreen, s);
                faceTiltNow = Mathf.Lerp(faceTiltNow, faceTilt, s);
                Apply();
                return;
            }
            if (filming)
            {
                IsPinching = false;
                pinchPrev = -1f;
                filmBlend = Mathf.MoveTowards(filmBlend, 1f, Time.unscaledDeltaTime * 0.9f);
                MoveShot();
                Apply();
                return;
            }
            filmBlend = Mathf.MoveTowards(filmBlend, 0f, Time.unscaledDeltaTime * 0.9f);
            if (GardenUIBase.AnyWindowOpen)      // 창의 목록을 넘기다가 화면이 확대되지 않게
            {
                IsPinching = false;
                pinchPrev = -1f;
            }
            else HandleZoom();
            if (walking)
            {
                FollowWalk();
                Apply();
                return;
            }
            if (target != null)
            {
                Vector3 want = ClampFocus(target.position);
                focus = Vector3.Lerp(focus, want, 1f - Mathf.Exp(-followSmooth * Time.deltaTime));
            }
            extraNow = Mathf.MoveTowards(extraNow, overview ? overviewExtra : 0f, Time.deltaTime * 6f);
            decorBlend = Mathf.MoveTowards(decorBlend, decorating ? 1f : 0f, Time.deltaTime * 2.5f);
            overviewBlend = Mathf.MoveTowards(overviewBlend, overview ? 1f : 0f, Time.deltaTime * 2.5f);
            Apply();
        }

        private Vector3 ClampFocus(Vector3 p)
        {
            Vector3 c = inRoom ? roomCenter : Vector3.zero;
            float reach = inRoom ? roomClamp : lookClamp;
            p.x = Mathf.Clamp(p.x, c.x - reach, c.x + reach);
            p.z = Mathf.Clamp(p.z, c.z - reach, c.z + reach);
            p.y = 0f;
            return p;
        }

        private void Apply()
        {
            if (cam == null) return;
            if (photo)
            {
                cam.fieldOfView = PhotoFieldOfView;
                cam.transform.SetPositionAndRotation(photoAt, photoTurn);
                return;
            }
            if (walking)
            {
                ApplyWalk();
                if (filmBlend <= 0f) return;
                Vector3 shotAt;
                Quaternion shotTurn;
                FilmPose(out shotAt, out shotTurn);
                float s = Mathf.SmoothStep(0f, 1f, filmBlend);
                cam.fieldOfView = Mathf.Lerp(walkFieldOfView, shotNow.view, s);
                cam.transform.SetPositionAndRotation(Vector3.Lerp(cam.transform.position, shotAt, s), Quaternion.Slerp(cam.transform.rotation, shotTurn, s));
                return;
            }
            cam.fieldOfView = fieldOfView;
            if (portrait)
            {
                Quaternion face = Quaternion.Euler(faceTiltNow, roomYaw, 0f);
                Vector3 middle = portraitAt + Vector3.up * faceYNow - face * Vector3.up * (faceViewNow * (faceScreenNow - 0.5f));
                float back = faceViewNow * 0.5f / Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
                cam.transform.SetPositionAndRotation(middle - face * Vector3.forward * back, face);
                return;
            }
            float k = Mathf.SmoothStep(0f, 1f, overviewBlend);
            Quaternion rot = Quaternion.Euler(Mathf.Lerp(inRoom ? roomPitch : pitch, overviewPitch, k), inRoom ? roomYaw : yaw, 0f);
            Vector3 above = overviewFocus + new Vector3(0f, 0f, overviewShift + extraNow);
            Vector3 look = Vector3.Lerp(focus + lookOffset, above, k);
            float dist = Mathf.Lerp(inRoom ? roomZoom : distance, overviewZoom, k);
            if (decorBlend > 0f)
            {
                float d = Mathf.SmoothStep(0f, 1f, decorBlend);
                look = Vector3.Lerp(look, decorFocus + lookOffset - rot * Vector3.up * (decorLift * decorZoom / decorDistance), d);
                dist = Mathf.Lerp(dist, decorZoom, d);
            }
            Vector3 at = look - rot * Vector3.forward * dist;
            if (filmBlend > 0f)
            {
                Vector3 filmAt;
                Quaternion filmRot;
                FilmPose(out filmAt, out filmRot);
                float f = Mathf.SmoothStep(0f, 1f, filmBlend);
                at = Vector3.Lerp(at, filmAt, f);
                rot = Quaternion.Slerp(rot, filmRot, f);
            }
            cam.transform.SetPositionAndRotation(at, rot);
        }

        private void HandleZoom()
        {
            IsPinching = false;

            Touchscreen ts = Touchscreen.current;
            if (ts != null)
            {
                int count = 0;
                Vector2 a = Vector2.zero, b = Vector2.zero;
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed || PlayerMover3D.IsStick(t)) continue;
                    if (count == 0) a = t.position.ReadValue();
                    else if (count == 1) b = t.position.ReadValue();
                    count++;
                }
                if (count >= 2)
                {
                    IsPinching = true;
                    float d = Vector2.Distance(a, b);
                    if (pinchPrev > 0f)
                    {
                        float ratio = pinchPrev / Mathf.Max(d, 1f);
                        Zoom = Zoom * Mathf.Pow(ratio, pinchSensitivity);
                    }
                    pinchPrev = d;
                    return;
                }
            }
            pinchPrev = -1f;

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f)
                    Zoom = Zoom - s * wheelSensitivity * Zoom;
            }
        }
    }
}
