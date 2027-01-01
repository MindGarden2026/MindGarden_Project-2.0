using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 배를 타고 먼 바다로 나가기
    //  - 선착장의 배를 누르면 나가요. 배는 저절로 천천히 가고, 할 일도 시간 제한도 보상도 없어요.
    //  - 배는 먼 바다의 한 자리에 떠 있고, 물결과 섬이 뒤로 흘러가요. 그래서 화면이 떨리지 않아요.
    //  - 앉기, 일기, 편지는 앉아서 쉬기(WalkRest)를 그대로 써요. 자리만 배를 따라가게 해요.
    //  - 시간과 날씨에 따라 만나는 풍경이 달라요. 돌고래와 고래는 가끔 지나가고, 놓쳐도 아무 말 하지 않아요.
    public class SeaTrip : MonoBehaviour
    {
        // 초원 가운데에서 본 자리. 초원이 수평선의 작은 섬처럼 보일 만큼 멀어요
        public static readonly Vector3 SeaAt = new Vector3(0f, PierDream.Sea, 360f);
        private const float Draft = -0.17f, Speed = 0.7f, HomeYaw = 197f;
        // 배에서 본 자리. 모델과 함께 정했어요
        private static readonly Vector3 MySeat = new Vector3(0f, 0.2055f, -0.655f), MongiSeat = new Vector3(0f, 0.3825f, 0.74f), BowLamp = new Vector3(0f, 0.79f, 1.34f);
        private static readonly Vector3 MySeatRain = new Vector3(-0.19f, 0.2055f, -0.655f), MongiSeatRain = new Vector3(0.20f, 0.3825f, -0.74f);

        [SerializeField] private WalkRest rest;
        [SerializeField] private MeadowNav nav;
        [SerializeField] private HomeUI curtain;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [Tooltip("선착장의 배 (물결에 흔들리는 축)")]
        [SerializeField] private Transform boat;
        [Tooltip("돛대를 축으로 도는 돛")]
        [SerializeField] private Transform sail;
        [SerializeField] private Transform umbrella;
        [SerializeField] private Material wakeMaterial;
        [Tooltip("물보라 동그라미 (MG_Dot)")]
        [SerializeField] private Material dotMaterial;
        [Tooltip("갈매기. 자식으로 WingL, WingR이 있어요")]
        [SerializeField] private Transform[] gulls = new Transform[0];
        [SerializeField] private Transform[] dolphins = new Transform[0];
        [SerializeField] private Transform whaleBack, whaleTail, island;

        public static SeaTrip Instance { get; private set; }
        /// <summary>배를 타고 있는지 (나가고 돌아오는 동안도 포함)</summary>
        public static bool Out { get; private set; }
        /// <summary>화면을 가리고 자리를 옮기는 중인지</summary>
        public static bool Busy { get; private set; }
        /// <summary>새벽 물안개의 짙기 (DayLight가 읽어요)</summary>
        public static float Mist { get; private set; }
        public static readonly List<Vector4> Lamps = new List<Vector4>(), Halos = new List<Vector4>();
        /// <summary>몽이가 하는 말 (MongiTalkUI가 들어요)</summary>
        public static event Action<string> Spoke;

        private static readonly int FlowId = Shader.PropertyToID("_MG_SeaFlow"), SunId = Shader.PropertyToID("_MG_SunSet"), ScrollId = Shader.PropertyToID("_Scroll"), NightId = Shader.PropertyToID("_Night"), FadeId = Shader.PropertyToID("_Fade");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Out = Busy = false;
            Mist = 0f;
            Spoke = null;
            Lamps.Clear();
            Halos.Clear();
        }

        /// <summary>배의 가운데 (월드)</summary>
        public Vector3 Middle { get { return transform.position + at; } }

        private Vector3 at;             // 배가 뜬 자리 (초원 가운데에서 본 자리)
        private float heading, moved, together, look, lookGoal, lookUntil, tripTime;
        private bool home;              // 돌아오는 길
        private Transform wake;
        private Mesh wakeMesh;
        private Renderer wakeView;
        private MaterialPropertyBlock props;
        private ParticleSystem spray;

        private void Awake()
        {
            wake = new GameObject("BoatWake", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            wake.SetParent(transform, false);
            const float X = 8f, Back = 11f, Front = 7f;
            wakeMesh = new Mesh
            {
                name = "MG_BoatWake",
                vertices = new[] { new Vector3(-X, 0f, -Back), new Vector3(-X, 0f, Front), new Vector3(X, 0f, Front), new Vector3(X, 0f, -Back) },
                uv = new[] { new Vector2(-X, -Back), new Vector2(-X, Front), new Vector2(X, Front), new Vector2(X, -Back) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            wakeMesh.RecalculateBounds();
            wake.GetComponent<MeshFilter>().sharedMesh = wakeMesh;
            wakeView = wake.GetComponent<MeshRenderer>();
            wakeView.sharedMaterial = wakeMaterial;
            wakeView.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            wakeView.receiveShadows = false;
            spray = MakeSpray();
            umbrella.gameObject.SetActive(false);
            HideSea();
        }

        private void OnEnable() { Instance = this; }

        private void OnDisable()
        {
            if (Out) EndTrip();
            Busy = false;
            if (Instance == this) Instance = null;
        }

        private void OnDestroy() { if (wakeMesh != null) Destroy(wakeMesh); }

        private ParticleSystem MakeSpray()
        {
            GameObject go = new GameObject("Spray");
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.maxParticles = 160;
            main.gravityModifier = 0.55f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = dotMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // 물보라. up: 솟는 빠르기, wide: 퍼지는 빠르기
        private void Spray(Vector3 from, int count, float up, float wide, float big)
        {
            float dim = Mathf.Lerp(1f, 0.45f, DayLight.Night);
            for (int i = 0; i < count; i++)
            {
                Vector2 c = UnityEngine.Random.insideUnitCircle;
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
                p.position = from + new Vector3(c.x, 0f, c.y) * big * 1.6f;
                p.velocity = new Vector3(c.x * wide, up * UnityEngine.Random.Range(0.45f, 1f), c.y * wide);
                p.startSize = big * UnityEngine.Random.Range(0.5f, 1.1f);
                p.startLifetime = UnityEngine.Random.Range(0.5f, 1f) * Mathf.Max(0.7f, up * 0.34f);
                p.startColor = new Color(dim, dim, dim, 0.9f);
                spray.Emit(p, 1);
            }
        }

        // ---------- 나가고 돌아오기 ----------

        /// <summary>바다로 나갈지 물어봐요</summary>
        public void Ask()
        {
            if (Out || Busy || WalkRest.Resting) return;
            confirm.Open("바다로 나가 볼까요?", "물결이 미는 만큼만 천천히 다녀와요.\n돌아오고 싶으면 언제든 돌아올 수 있어요.", "배 타기", "다음에", Go);
        }

        public void Go()
        {
            if (Out || Busy || WalkRest.Resting || DreamStory.Running || !MeadowController.Active || MeadowController.Instance.IsMoving) return;
            StartCoroutine(Leave());
        }

        private IEnumerator Leave()
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.5f);
            at = SeaAt;
            heading = moved = tripTime = look = lookGoal = 0f;
            home = false;
            together = GardenWeather.Raining ? 1f : 0f;
            Out = true;
            StartSea();
            MoveBoat();
            rest.SitNow(WalkRest.Place.Boat);
            Seats();
            float yaw, far, high, tilt;
            View(out yaw, out far, out high, out tilt);
            rig.RestNow(yaw, far, tilt, new Vector3(0f, high, 0.8f));
            yield return null;
            yield return null;
            yield return curtain.Fade(0f, 0.9f);
            mover.InputLocked = false;
            Busy = false;
        }

        /// <summary>선착장으로 돌아가요</summary>
        public void GoBack()
        {
            if (Out && !Busy) StartCoroutine(Return());
        }

        private IEnumerator Return()
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.5f);
            home = true;
            heading = HomeYaw;
            at = PierDream.At(3.5f, 0f, 15.4f);
            HideSea();
            SetSky(0f);
            MoveBoat();
            Seats();
            // 왼쪽 뒤에서, 몽이와 선착장이 함께 보이게
            rig.Film(transform.position + PierDream.At(2.81f, 1.32f, 13.57f), 222f, 6f, 6f, 0f, false, 58f, PierDream.Sea);
            yield return null;
            yield return null;
            yield return curtain.Fade(0f, 0.9f);
            Say("우리 선착장이 보여요.\n돌아올 곳이 있어서 좋아요.", 0f);
            yield return new WaitForSecondsRealtime(5.2f);
            yield return curtain.Fade(1f, 0.6f);

            EndTrip();
            Vector3 o = transform.position;
            mover.Warp(nav.Ground(nav.NearestFree(o + PierDream.At(0.2f, 0f, 2.6f))), 180f);
            mongi.Warp(nav.Ground(nav.NearestFree(o + PierDream.At(-0.25f, 0f, 1.9f))), 180f);
            rig.WalkNow(180f);
            yield return null;
            yield return curtain.Fade(0f, 0.6f);
            mover.InputLocked = false;
            Busy = false;
        }

        // 배에서 내리고 모두 제자리로
        private void EndTrip()
        {
            Out = home = false;
            if (rest != null && mover != null && mongi != null) rest.Leave();
            HideSea();
            SetSky(0f);
            Shader.SetGlobalVector(FlowId, Vector4.zero);
            Lamps.Clear();
            Halos.Clear();
            if (sail != null) sail.localRotation = Quaternion.identity;
            if (umbrella != null) umbrella.gameObject.SetActive(false);
        }

        // 처음 바라보는 쪽과 거리. 그때의 풍경이 잘 보이는 쪽이에요
        private static void View(out float yaw, out float far, out float high, out float tilt)
        {
            float night, dusk, dawn;
            Clock(out night, out dusk, out dawn);
            far = 4.9f;
            high = 0.45f;
            tilt = 9f;
            if (GardenWeather.Raining) { yaw = 150f; far = 4.2f; high = 0f; }
            else if (night > 0.6f) { yaw = -28f; high = 0.9f; tilt = 11f; }
            else if (dusk > 0.3f) { yaw = 66f; high = 0.1f; tilt = 6f; }
            else yaw = 26f;
        }

        private static void Clock(out float night, out float dusk, out float dawn)
        {
            night = dusk = dawn = 0f;
            if (TimeOfDay.Enabled) TimeOfDay.Get(out night, out dusk, out dawn);
        }

        // ---------- 매 프레임 ----------

        private void Update()
        {
            if (!Out) return;
            float dt = Time.deltaTime, calm = Accessibility.ReduceMotion ? 0.35f : 1f;
            tripTime += dt;
            moved += dt * Speed * calm;
            if (home) at += Quaternion.Euler(0f, heading, 0f) * Vector3.forward * (dt * 0.55f);
            else
            {
                Shader.SetGlobalVector(FlowId, new Vector4(0f, moved, 0f, 0f));
                float night, dusk, dawn;
                Clock(out night, out dusk, out dawn);
                SetSky(dusk * (1f - GardenWeather.Now.overcast));
                Mist = GardenWeather.Falling ? 0f : dawn * 0.2f;
                Friends(dt, night, dusk);
            }
            together = Mathf.MoveTowards(together, GardenWeather.Raining ? 1f : 0f, dt / 1.2f);
            MoveBoat();
        }

        private void LateUpdate() { if (Out) Seats(); }

        private static void SetSky(float sun)
        {
            if (sun <= 0f) Mist = 0f;
            Shader.SetGlobalFloat(SunId, sun);
        }

        private void MoveBoat()
        {
            float t = Accessibility.ReduceMotion ? 0f : Time.time;
            boat.localPosition = at + new Vector3(0f, Draft + Mathf.Sin(t * 1.1f) * 0.018f, 0f);
            boat.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.83f + 0.6f) * 1.2f, heading, Mathf.Sin(t * 1.05f) * 1.8f);
            // 돛은 지금 보는 쪽을 가리지 않는 편으로 펼쳐요
            sail.localRotation = Quaternion.Euler(0f, SailYaw() + Mathf.Sin(t * 0.6f) * 2.5f, 0f);
            bool open = together > 0.35f;
            if (umbrella.gameObject.activeSelf != open) umbrella.gameObject.SetActive(open);
            if (open) umbrella.localScale = Vector3.one * Mathf.SmoothStep(0.2f, 1f, Mathf.InverseLerp(0.35f, 1f, together));

            wake.localPosition = at + new Vector3(0f, 0.016f, 0f);
            wake.localRotation = Quaternion.Euler(0f, heading, 0f);
            wakeView.enabled = true;
            if (props == null) props = new MaterialPropertyBlock();
            props.SetFloat(ScrollId, moved);
            props.SetFloat(NightId, DayLight.Night);
            props.SetFloat(FadeId, home ? 0.75f : 1f);
            wakeView.SetPropertyBlock(props);

            Lamps.Clear();
            Halos.Clear();
            Vector3 l = boat.TransformPoint(BowLamp);
            Lamps.Add(new Vector4(l.x, l.y, l.z, 2.6f));
            Halos.Add(new Vector4(l.x, l.y, l.z, 0.8f));
        }

        private float sailNow = -57f;
        private float SailYaw()
        {
            float want = home ? -57f : sailNow > 0f ? 50f : -57f;
            if (!home)
            {
                // 카메라가 배의 어느 쪽에서 보는지에 따라 반대편으로 넘겨요. 조금 돌렸다고 펄럭이지 않게 여유를 둬요
                float side = Mathf.Sin((cam.transform.eulerAngles.y - heading) * Mathf.Deg2Rad);
                if (side > 0.2f) want = -57f; else if (side < -0.2f) want = 50f;
                if (GardenWeather.Raining && Mathf.Cos((cam.transform.eulerAngles.y - heading) * Mathf.Deg2Rad) < 0f) want = side > 0f ? -66f : 66f;
            }
            sailNow = Mathf.MoveTowards(sailNow, want, Busy ? 999f : Time.deltaTime * 32f);
            return sailNow;
        }

        // 나와 몽이를 배의 자리에 앉혀요
        private void Seats()
        {
            float k = Mathf.SmoothStep(0f, 1f, together);
            mover.transform.SetPositionAndRotation(boat.TransformPoint(Vector3.Lerp(MySeat, MySeatRain, k)), boat.rotation);
            Vector3 m = Vector3.Lerp(MongiSeat, MongiSeatRain, k);
            m.y += Mathf.Sin(k * Mathf.PI) * 0.25f;         // 우산 밑으로 폴짝 옮겨 앉아요
            if (Time.time > lookUntil) lookGoal = 0f;
            look = Mathf.MoveTowards(look, lookGoal * (1f - k), Time.deltaTime * 160f);
            mongi.transform.SetPositionAndRotation(boat.TransformPoint(m), boat.rotation * Quaternion.Euler(0f, look, 0f));
        }

        // 몽이가 이쪽을 돌아보며 말해요
        private void Say(string text, float turn)
        {
            lookGoal = turn;
            lookUntil = Time.time + 5f;
            if (Spoke != null) Spoke(text);
        }

        // ---------- 바다 친구들 ----------

        private enum Visit { None, Dolphins, Whale }
        private Visit visit;
        private float visitTime, next, gullYaw, islandZ, islandX, islandYaw;
        private bool metDolphins, metWhale, welcomed;
        private Vector3 path, dir;
        private readonly bool[] under = new bool[2];
        private int spouts;

        private void StartSea()
        {
            visit = Visit.None;
            metDolphins = metWhale = welcomed = false;
            float night, dusk, dawn;
            Clock(out night, out dusk, out dawn);
            next = UnityEngine.Random.Range(10f, 18f);
            float far, high, tilt;
            View(out gullYaw, out far, out high, out tilt);
            islandX = 15f;
            islandZ = 66f;
            islandYaw = 0f;
            island.gameObject.SetActive(true);
        }

        private void HideSea()
        {
            foreach (Transform g in gulls) if (g != null) g.gameObject.SetActive(false);
            foreach (Transform d in dolphins) if (d != null) d.gameObject.SetActive(false);
            if (whaleBack != null) whaleBack.gameObject.SetActive(false);
            if (whaleTail != null) whaleTail.gameObject.SetActive(false);
            if (island != null) island.gameObject.SetActive(false);
            if (wakeView != null) wakeView.enabled = false;
            visit = Visit.None;
        }

        // 바라보는 쪽
        private static Vector3 Toward(float yaw) { return Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; }

        private void Friends(float dt, float night, float dusk)
        {
            float calm = Accessibility.ReduceMotion ? 0.35f : 1f;
            if (!welcomed && tripTime > 7f)
            {
                welcomed = true;
                string hello = GardenWeather.Raining ? "우산 하나면 둘이 충분해요.\n빗소리가 톡톡 나요."
                    : GardenWeather.Id == EnvironmentId.Snow ? "눈이 바다에 닿으면\n소리 없이 바다가 돼요."
                    : night > 0.6f ? "물결이 반짝여요!\n바다에도 별이 사나 봐요."
                    : Mist > 0.05f ? "물안개가 꼈어요.\n바다가 아직 이불 속인가 봐요." : null;
                if (hello != null) Say(hello, 150f);
            }

            // 작은 섬이 천천히 뒤로 지나가요. 아주 멀어지면 앞쪽에 다른 섬이 나타나요
            islandZ -= Speed * calm * dt;
            if (islandZ < -75f)
            {
                islandZ = 185f;
                islandX = UnityEngine.Random.Range(20f, 38f) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
                islandYaw = UnityEngine.Random.Range(0f, 360f);
            }
            island.localPosition = at + new Vector3(islandX, 0f, islandZ);
            island.localRotation = Quaternion.Euler(0f, islandYaw, 0f);
            island.localScale = Vector3.one * (4.4f * Mathf.SmoothStep(0.02f, 1f, Mathf.InverseLerp(185f, 150f, islandZ)));

            float eye = cam.transform.eulerAngles.y;
            Gulls(dt, eye, !GardenWeather.Falling && night < 0.5f);

            if (visit == Visit.Dolphins) { Leaping(dt); return; }
            if (visit == Visit.Whale) { Passing(dt); return; }
            if (GardenUIBase.AnyWindowOpen) return;        // 글을 쓰는 동안에는 기다려 줘요
            next -= dt;
            if (next > 0f) return;
            next = 20f;
            if (GardenWeather.Falling || night > 0.6f) return;
            if (UnityEngine.Random.value < (dusk > 0.25f ? 0.75f : metDolphins && !metWhale ? 0.45f : 0.12f)) CallWhale(); else CallDolphins();
        }

        private void Gulls(float dt, float eye, bool show)
        {
            gullYaw += Mathf.DeltaAngle(gullYaw, eye - 7f) * (1f - Mathf.Exp(-0.35f * dt));
            Vector3 middle = at + Toward(gullYaw) * 9.5f + Vector3.up * 3.7f;
            float t = Time.time;
            for (int i = 0; i < gulls.Length; i++)
            {
                Transform g = gulls[i];
                if (g.gameObject.activeSelf != show) g.gameObject.SetActive(show);
                if (!show) continue;
                float a = t * (0.34f + 0.05f * i) + i * 2.1f, r = 3.2f + i * 1.1f;
                g.localPosition = middle + new Vector3(Mathf.Cos(a) * r, 0.9f * i + Mathf.Sin(t * 0.5f + i) * 0.35f, Mathf.Sin(a) * r);
                g.localRotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a))) * Quaternion.Euler(0f, 0f, 16f);
                float flap = Mathf.Clamp01(Mathf.Sin(t * 0.55f + i * 2.4f) * 2f), wing = 6f + Mathf.Sin(t * 9f + i) * 26f * flap;
                g.GetChild(1).localRotation = Quaternion.Euler(0f, 0f, -wing);
                g.GetChild(2).localRotation = Quaternion.Euler(0f, 0f, wing);
            }
        }

        /// <summary>돌고래 두 마리가 뛰며 지나가요</summary>
        public void CallDolphins()
        {
            if (!Out || home || visit != Visit.None) return;
            float eye = cam.transform.eulerAngles.y;
            visit = Visit.Dolphins;
            visitTime = 0f;
            path = at + Toward(eye - 15f) * 8f;        // 왼쪽 앞에서 오른쪽 먼 쪽으로, 오래 보이게
            dir = Toward(eye + 32f);
            under[0] = under[1] = true;
        }

        private const float LeapSeconds = 1.25f, LeapGap = 0.95f;
        private const int Leaps = 4;

        private void Leaping(float dt)
        {
            visitTime += dt;
            bool any = false;
            for (int i = 0; i < dolphins.Length; i++)
            {
                float t = visitTime - i * 0.5f, whole = LeapSeconds + LeapGap;
                int n = Mathf.FloorToInt(t / whole);
                if (t < 0f) { any = true; continue; }
                if (n >= Leaps) { dolphins[i].gameObject.SetActive(false); continue; }
                any = true;
                float u = (t - n * whole) / LeapSeconds;
                bool up = u < 1f;
                if (dolphins[i].gameObject.activeSelf != up) dolphins[i].gameObject.SetActive(up);
                if (!up) continue;
                Vector3 side = new Vector3(dir.z, 0f, -dir.x);
                float y = -0.75f + 1.5f * Mathf.Sin(u * Mathf.PI);
                Vector3 p = path + dir * (t * 1.7f - i * 1.1f) - side * (i * 1.3f) + Vector3.up * y;
                dolphins[i].localPosition = p;
                dolphins[i].localRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(-42f * Mathf.Cos(u * Mathf.PI), 0f, 0f);
                bool wet = y < -0.1f;
                if (wet != under[i])
                {
                    under[i] = wet;
                    Spray(transform.position + new Vector3(p.x, at.y + 0.05f, p.z), 14, 1.9f, 0.8f, 0.11f);
                }
            }
            if (!metDolphins && visitTime > 0.8f)
            {
                metDolphins = true;
                Say("저기 봐요! 돌고래예요.\n우리한테 인사하러 왔나 봐요.", 0f);
            }
            if (any) return;
            visit = Visit.None;
            next = UnityEngine.Random.Range(50f, 110f);
        }

        /// <summary>멀리서 고래가 지나가요</summary>
        public void CallWhale()
        {
            if (!Out || home || visit != Visit.None) return;
            float eye = cam.transform.eulerAngles.y;
            visit = Visit.Whale;
            visitTime = 0f;
            spouts = 0;
            path = at + Toward(eye - 8f) * 27f;
            dir = Toward(eye + 90f);
            path -= dir * 4f;
        }

        private void Passing(float dt)
        {
            visitTime += dt;
            float t = visitTime;
            // 등이 천천히 떠올라 물을 뿜고, 잠긴 다음 꼬리를 들어요
            float back = Rise(t, 0f, 3f, 8f, 11f), tail = Rise(t, 10f, 12f, 13.6f, 16f);
            whaleBack.gameObject.SetActive(back > 0.01f);
            whaleTail.gameObject.SetActive(tail > 0.01f);
            Quaternion way = Quaternion.LookRotation(dir);
            Vector3 b = path + dir * (t * 0.85f);
            whaleBack.localPosition = b + Vector3.up * Mathf.Lerp(-1.5f, 0f, back);
            whaleBack.localRotation = way * Quaternion.Euler(Mathf.Lerp(-5f, 8f, Mathf.Clamp01((t - 2f) / 8f)), 0f, 0f);
            whaleTail.localPosition = path + dir * 8.6f + Vector3.up * Mathf.Lerp(-2.1f, 0f, tail);
            whaleTail.localRotation = way * Quaternion.Euler(Mathf.Lerp(18f, -12f, Mathf.Clamp01((t - 10f) / 6f)), 0f, 0f);
            if ((spouts == 0 && t > 3f) || (spouts == 1 && t > 3.35f) || (spouts == 2 && t > 3.7f))
            {
                spouts++;
                Spray(transform.position + b + dir * 1.3f + Vector3.up * 0.75f, 22, 4.2f, 0.7f, 0.26f);
            }
            if (spouts == 3 && t > 15f) { spouts++; Spray(transform.position + path + dir * 8.6f, 18, 2f, 1.2f, 0.22f); }
            if (!metWhale && t > 3.4f)
            {
                metWhale = true;
                Say("쉿, 고래예요!\n저렇게 큰데도 참 조용하네요.", 0f);
            }
            if (t < 16.5f) return;
            whaleBack.gameObject.SetActive(false);
            whaleTail.gameObject.SetActive(false);
            visit = Visit.None;
            next = UnityEngine.Random.Range(70f, 130f);
        }

        private static float Rise(float t, float a, float b, float c, float d)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c, d, t)));
        }
    }
}
