using System;
using System.Collections;
using UnityEngine;

namespace MindGarden
{
    // 초원 산책
    //  - 정원 가장자리의 울타리 문이나 [산책 가기]를 누르면 초원으로 나가요. 몽이는 늘 같이 가고, 반려동물은 한 마리를 골라요.
    //  - 목적지도, 할 일도, 시간 제한도 없어요. [정원으로]나 초원의 문을 누르면 언제든 돌아와요.
    //  - 초원은 같은 장면의 먼 곳에 있고, 산책하는 동안에만 켜요.
    //  - 언덕을 넘으면 바다가 보이고, 길을 따라 모래사장까지 내려갈 수 있어요.
    //  - 시간대, 날씨, 바람은 정원과 똑같이 이어져요.
    public class MeadowController : MonoBehaviour
    {
        [Header("초원")]
        [SerializeField] private GameObject meadow;
        [SerializeField] private MeadowNav nav;
        [SerializeField] private MeadowGrass grass;
        [Tooltip("초원에서 쓰는 하늘 (MindGarden/WalkSky)")]
        [SerializeField] private Material sky;
        [Tooltip("밤에 켜지는 가로등")]
        [SerializeField] private Transform[] lamps = new Transform[0];

        [Tooltip("등대 불이 있는 자리")]
        [SerializeField] private Transform beacon;

        [Header("정원")]
        [Tooltip("정원 가장자리의 울타리 문")]
        [SerializeField] private Transform gate;
        [SerializeField] private WalkMap gardenMap;
        [SerializeField] private HomeController home;
        [SerializeField] private HomeUI curtain;
        [SerializeField] private GardenPlotEditor editor;

        [Header("연결")]
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private Light sun;
        [SerializeField] private WalkUI ui;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private WalkRest rest;
        [SerializeField] private WalkFinds finds;
        [SerializeField] private PondDream pond;
        [SerializeField] private TeaHouse tea;
        [SerializeField] private GreenHouse green;
        [SerializeField] private PierDream pier;
        [SerializeField] private SeaDiner diner;
        [SerializeField] private MeadowParty party;

        // 초원 가운데에서 본 자리
        private static readonly Vector3 GateAt = new Vector3(0f, 0f, -19f), Entrance = new Vector3(0.9f, 0f, -14.4f), MongiEntrance = new Vector3(1.35f, 0f, -15.0f);
        // 초원의 햇빛: 구름 그림과 같은 왼쪽 위에서 비춰요
        private static readonly Vector3 ToSun = new Vector3(-0.68f, 0.60f, -0.42f);

        private bool moving;
        private Material gardenSky;
        private Quaternion gardenSun;
        private float gardenShadow, gardenFar, gardenNear;

        /// <summary>지금 초원에서 산책하는 중인지</summary>
        public static bool Active { get; private set; }
        /// <summary>초원으로 나가거나 정원으로 돌아왔을 때</summary>
        public static event Action Changed;
        public static MeadowController Instance { get; private set; }

        public bool IsMoving { get { return moving; } }
        public MeadowNav Nav { get { return nav; } }
        public Transform[] Lamps { get { return lamps; } }
        /// <summary>내 캐릭터에서 물가까지의 거리 (미터)</summary>
        public float SeaDistance { get { return nav.ToSea(mover.transform.position); } }
        public WalkFinds Finds { get { return finds; } }
        public Transform Beacon { get { return beacon; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = false;
            Changed = null;
            Instance = null;
        }

        /// <summary>나비나 반딧불이 떠다니는 곳의 가운데: 정원에서는 섬 가운데, 초원에서는 내 캐릭터</summary>
        public static Vector3 Middle(Transform player) { return Active && player != null ? player.position : Vector3.zero; }

        private void Awake()
        {
            Instance = this;
            meadow.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            Active = false;
        }

        // ---------- 누르기 ----------

        /// <summary>울타리 문을 눌렀으면 true. nearest보다 멀면 앞의 것이 먼저예요.</summary>
        public bool OnTap(Ray ray, float nearest)
        {
            if (moving) return true;
            float d;
            if (Active)
            {
                if (!WalkRest.Resting && finds.OnTap(ray)) return true;
                if (rest.OnTap(ray)) return true;
                if (pond.OnTap(ray)) return true;
                if (tea.OnTap(ray)) return true;
                if (green.OnTap(ray)) return true;
                if (pier.OnTap(ray)) return true;
                if (diner.OnTap(ray)) return true;
                if (party.OnTap(ray)) return true;
                Vector3 at = nav.Ground(meadow.transform.position + GateAt);
                if (!new Bounds(at + Vector3.up * 0.95f, new Vector3(2.2f, 2.1f, 0.8f)).IntersectRay(ray, out d) || d > nearest) return false;
                mover.WalkTo(meadow.transform.position + new Vector3(0f, 0f, -18.1f), at, AskLeave);
                return true;
            }
            if (home.Inside || !new Bounds(gate.position + Vector3.up * 0.7f, new Vector3(1.3f, 1.5f, 1.3f)).IntersectRay(ray, out d) || d > nearest) return false;
            mover.WalkTo(GateStand(), gate.position, AskGo);
            return true;
        }

        private Vector3 GateStand()
        {
            Vector3 p = gate.position;
            p.y = 0f;
            return gardenMap.NearestFree(p - p.normalized * 0.85f);
        }

        /// <summary>누구와 갈지 물어봐요</summary>
        public void AskGo()
        {
            if (Active || moving || home.Inside || home.IsMoving || editor.IsBusy) return;
            ui.OpenChoose(Go);
        }

        private void Go(Pet buddy)
        {
            if (!moving && !Active) StartCoroutine(Move(true, buddy));
        }

        /// <summary>초대를 받아 정원에서 초원의 잔칫상으로 바로 가요</summary>
        public void GoParty()
        {
            if (Active || moving || home.Inside || home.IsMoving || editor.IsBusy) return;
            MeadowParty.Expected = true;
            StartCoroutine(Move(true, null));
        }

        /// <summary>앉아 쉬던 자리에서 일어나요 (뒤로 가기)</summary>
        public void StandUp() { rest.Rise(); }

        /// <summary>정원으로 돌아갈지 물어봐요</summary>
        public void AskLeave()
        {
            if (!Active || moving || WalkRest.Resting || TeaHouse.Busy || GreenHouse.Busy || SeaDiner.Busy || SeaTrip.Busy || MeadowParty.Busy || MeadowParty.On) return;
            confirm.Open("정원으로 돌아갈까요?", "초원은 언제든 다시 나올 수 있어요.", "돌아가기", "더 걷기", () => StartCoroutine(Move(false, null)));
        }

        // ---------- 드나들기 ----------

        private IEnumerator Move(bool go, Pet buddy)
        {
            if (moving || Active == go) yield break;
            moving = true;
            mover.InputLocked = true;
            AudioManager.Play(SfxId.Door);
            yield return curtain.Fade(1f, 0.35f);

            if (go) Enter(buddy); else Leave();
            Active = go;
            if (Changed != null) Changed();
            bool invited = go && MeadowParty.Expected;
            MeadowParty.Expected = false;
            if (invited) yield return party.SetUp();
            yield return null;      // 새 화면이 한 번 그려진 다음에 밝아져요
            yield return null;

            yield return curtain.Fade(0f, 0.6f);
            mover.InputLocked = false;
            moving = false;
            if (go && !MeadowParty.On) ui.Welcome();
        }

        private void Enter(Pet buddy)
        {
            meadow.SetActive(true);
            Vector3 o = meadow.transform.position;
            Shader.SetGlobalVector("_MG_WalkOrigin", o);
            WalkMap.Current = nav;
            Vector3 at = nav.Clamp(o + Entrance);
            mover.Warp(at, 0f);
            mongi.Warp(nav.Clamp(o + MongiEntrance), 0f);
            pets.BeginWalk(buddy, nav, nav.Clamp(o + new Vector3(0.3f, 0f, -14.2f)));
            grass.Prepare(at);

            gardenSky = RenderSettings.skybox;
            RenderSettings.skybox = sky;
            gardenSun = sun.transform.rotation;
            gardenShadow = sun.shadowStrength;
            sun.transform.rotation = Quaternion.LookRotation(-ToSun);
            sun.shadowStrength = 0.62f;
            gardenFar = cam.farClipPlane;
            gardenNear = cam.nearClipPlane;
            cam.farClipPlane = 1000f;       // 수평선까지
            cam.nearClipPlane = 0.15f;
            rig.BeginWalk(5f);
        }

        private void Leave()
        {
            WalkMap.Current = gardenMap;
            Vector3 stand = GateStand();
            float yaw = Quaternion.LookRotation(-gate.position.normalized).eulerAngles.y;
            mover.Warp(stand, yaw);
            mongi.Warp(gardenMap.NearestFree(gardenMap.Clamp(stand + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.6f, 0f, 0f))), yaw);
            pets.EndWalk(stand);
            RenderSettings.skybox = gardenSky;
            sun.transform.rotation = gardenSun;
            sun.shadowStrength = gardenShadow;
            cam.farClipPlane = gardenFar;
            cam.nearClipPlane = gardenNear;
            rig.EndWalk();
            meadow.SetActive(false);
        }
    }
}
