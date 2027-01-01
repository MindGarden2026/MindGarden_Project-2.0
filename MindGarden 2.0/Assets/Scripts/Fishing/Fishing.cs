using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MindGarden
{
    // 낚시
    //  - 선착장 끝이나 배에 앉아서 해요 (WalkRest). 드리우고, 기다리고, 찌가 들어가면 톡, 꾹 눌러 감고, 만나요.
    //  - 놓쳐도 잃는 것이 없고, 줄이 끊어지지도 않아요. 미끼, 횟수 제한, 남은 시간 표시도 없어요.
    //  - [편한 낚시]를 켜면 톡 한 번으로 만나요 (Accessibility.EasyFishing).
    //  - 물고기가 당길 때 놓으면 더 빨리 지쳐서, 놓는 쪽이 조금 빨라요. 계속 눌러도 괜찮아요.
    //  - 자리와 카메라는 미리보기 그림과 함께 정했어요. u 오른쪽, h 바닷물에서의 높이, v 앞쪽 (미터)
    [DefaultExecutionOrder(60)]
    public class Fishing : MonoBehaviour
    {
        private class Spot
        {
            public Vector3 flo;                         // 찌
            public Vector3 tipWait, bendWait, tipBite, bendBite, tipPull, bendPull, tipMeet, bendMeet;      // 낚싯대 끝과 휘는 점
            public Vector3 far, near, meet;             // 감기 시작하는 곳, 다 감은 곳, 만나는 곳
            public Shot wait, bite, pull, face;
            public float restYaw, restFar, restTilt;
        }

        private struct Shot { public Vector3 eye, look; public float view; }

        private static Shot Aim(float u, float h, float v, float yaw, float down, float view)
        {
            Vector3 eye = new Vector3(u, h, v);
            return new Shot { eye = eye, look = eye + Quaternion.Euler(down, yaw, 0f) * Vector3.forward * 4f, view = view };
        }

        private static Shot See(Vector3 eye, Vector3 look, float view) { return new Shot { eye = eye, look = look, view = view }; }

        private static readonly Spot OnPier = new Spot
        {
            flo = new Vector3(0.45f, 0.03f, 10.15f),
            tipWait = new Vector3(0.05f, 1.42f, 8.75f), bendWait = new Vector3(-0.17f, 1.20f, 8.0f),
            tipBite = new Vector3(-0.02f, 1.30f, 8.78f), bendBite = new Vector3(-0.20f, 1.18f, 8.0f),
            tipPull = new Vector3(0.30f, 1.10f, 8.70f), bendPull = new Vector3(-0.24f, 1.62f, 8.05f),
            tipMeet = new Vector3(0.26f, 1.72f, 8.30f), bendMeet = new Vector3(-0.52f, 1.52f, 7.90f),
            far = new Vector3(1.15f, 0f, 9.75f), near = new Vector3(0.55f, 0f, 8.9f), meet = new Vector3(0.335f, 0f, 8.43f),
            wait = Aim(-3.3f, 1.85f, 4.7f, 44f, 11f, 56f), bite = Aim(-1.75f, 1.75f, 5.55f, 25f, 19f, 56f),
            pull = Aim(1.75f, 1.50f, 12.5f, 201f, 11f, 54f), face = Aim(0.95f, 1.10f, 10.35f, 196f, 3f, 54f),
            restYaw = 42f, restFar = 4.1f, restTilt = 9f,
        };

        private static readonly Spot OnBoat = new Spot
        {
            flo = new Vector3(1.45f, 0.03f, 1.35f),
            tipWait = new Vector3(1.05f, 1.42f, 0.25f), bendWait = new Vector3(0.42f, 1.25f, -0.25f),
            tipBite = new Vector3(1.06f, 1.28f, 0.30f), bendBite = new Vector3(0.44f, 1.24f, -0.22f),
            tipPull = new Vector3(0.72f, 1.12f, 0.45f), bendPull = new Vector3(0.10f, 1.55f, -0.25f),
            tipMeet = new Vector3(0.66f, 1.62f, -0.02f), bendMeet = new Vector3(-0.16f, 1.48f, -0.34f),
            far = new Vector3(1.38f, 0f, 1.25f), near = new Vector3(1.0f, 0f, 0.65f), meet = new Vector3(0.74f, 0f, 0.02f),
            wait = See(new Vector3(2.95f, 2.45f, -4.6f), new Vector3(0.28f, 1.02f, 0.9f), 58f),
            bite = See(new Vector3(2.45f, 2.1f, -3.5f), new Vector3(0.80f, 0.60f, 0.9f), 56f),
            pull = See(new Vector3(2.75f, 1.55f, 3.25f), new Vector3(0.55f, 0.72f, 0.25f), 54f),
            face = See(new Vector3(2.05f, 1.12f, 1.75f), new Vector3(0.38f, 0.80f, -0.12f), 54f),
            restYaw = -26f, restFar = 5f, restTilt = 11f,
        };

        [SerializeField] private WalkRest rest;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private Animator animator;
        [SerializeField] private FishingUI ui;
        [SerializeField] private WalkUI walkUi;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private GardenFx fx;
        [Tooltip("물고기 마흔과 찌, 감개가 들어 있는 모델 (MG_Catch.fbx). 꺼 둔 채로 있어요")]
        [SerializeField] private Transform models;
        [SerializeField] private Material thinMaterial, rodMaterial;
        [Tooltip("물보라 동그라미 (MG_Dot)")]
        [SerializeField] private Material dotMaterial;

        public static Fishing Instance { get; private set; }
        /// <summary>낚시하는 중인지</summary>
        public static bool On { get; private set; }
        /// <summary>몽이가 하는 말 (MongiTalkUI가 들어요)</summary>
        public static event Action<string> Spoke;
        /// <summary>시험용: 다음에 올 친구와 바로 오게 하기</summary>
        public static string NextId;
        public static bool Hurry;
        /// <summary>시험용: 마흔 가지를 차례로. -1이면 꺼 둔 것</summary>
        public static int Parade = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            On = Hurry = false;
            NextId = null;
            Parade = -1;
            Spoke = null;
        }

        private enum Step { Off, Cast, Wait, Bite, Reel, Meet, Gone }

        private static readonly int KindId = Shader.PropertyToID("_Kind"), TintId = Shader.PropertyToID("_Tint"), WidthId = Shader.PropertyToID("_Width"), WagId = Shader.PropertyToID("_Wag"), ColorId = Shader.PropertyToID("_BaseColor");
        private const int Rings = 20, Sides = 6, LinePoints = 18;

        private Step step;
        private Spot spot;
        private bool boat;
        private float hold, stepTime;               // hold: 낚싯대를 든 정도 (0~1)
        private Vector3 tip, bend, tipGoal, bendGoal;       // 자리에서 본 점
        private float grip, gripGoal;
        private string last;
        private Transform handL, handR, foreL, foreR, armL, armR;
        private Transform flo, reel, tray, rodGo;
        private Mesh rodMesh, quad;
        private Vector3[] rodV, rodN;
        private LineRenderer line;
        private readonly Renderer[] rings = new Renderer[3];
        private Renderer shade;
        private readonly List<Material> made = new List<Material>();
        private Material lineMat, shadeMat;
        private readonly Material[] ringMats = new Material[3];
        private ParticleSystem spray;
        private MaterialPropertyBlock props;

        // 지금 온 친구
        private CatchInfo fish;
        private float fishCm, fishLong;
        private bool fishGlow;
        private Transform body;
        private Vector3 bodyAt, bodySize;           // 모델 통에서의 자리와 크기
        private Quaternion bodyTurn;
        private Vector3 nose, top;                  // 줄이 닿는 곳 (통에서 본 점)
        private float pullLeft, restLeft, d, splash;
        private bool pulling;
        private Vector3 mouth, shadeAt;
        private float shadeShow;

        // ---------- 준비 ----------

        private void Awake()
        {
            armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            foreL = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            foreR = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            handL = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
            props = new MaterialPropertyBlock();

            tray = new GameObject("FishHold").transform;
            tray.SetParent(transform, false);
            flo = Holder("Float", "float", 0.186f);
            reel = Holder("Reel", "reel", 0.075f);
            MakeRod();
            quad = new Mesh
            {
                name = "MG_CatchQuad",
                vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            quad.RecalculateBounds();
            for (int i = 0; i < rings.Length; i++) rings[i] = Flat("Ring_" + i, 1f, out ringMats[i]);
            shade = Flat("Shade", 2f, out shadeMat);

            GameObject l = new GameObject("FishLine");
            l.transform.SetParent(transform, false);
            line = l.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMat = Thin(0f);
            line.useWorldSpace = true;
            line.positionCount = LinePoints;
            line.widthMultiplier = 0.0055f;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 0;
            spray = MakeSpray();
            ShowThings(false);
        }

        private void OnEnable() { Instance = this; }

        private void OnDisable()
        {
            End();
            if (Instance == this) Instance = null;
        }

        private void OnDestroy()
        {
            foreach (Material m in made) if (m != null) Destroy(m);
            if (rodMesh != null) Destroy(rodMesh);
            if (quad != null) Destroy(quad);
        }

        private Material Thin(float kind)
        {
            Material m = new Material(thinMaterial);
            m.SetFloat(KindId, kind);
            made.Add(m);
            return m;
        }

        private Renderer Flat(string name, float kind, out Material m)
        {
            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = quad;
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m = Thin(kind);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // 모델 하나를 꺼내 통에 담아요. 가장 긴 쪽이 size가 되게 맞춰요
        private Transform Holder(string name, string model, float size)
        {
            Transform h = new GameObject(name).transform;
            h.SetParent(transform, false);
            Vector3 a, b;
            Quaternion c;
            Bounds e;
            Put(models.Find(model), h, size, out a, out b, out c, out e);
            return h;
        }

        private static void Put(Transform model, Transform into, float size, out Vector3 at, out Vector3 scale, out Quaternion turn, out Bounds inside)
        {
            at = model.localPosition;
            scale = model.localScale;
            turn = model.localRotation;
            Quaternion q = Quaternion.Euler(0f, 180f, 0f) * turn;       // 앞이 +z가 되게
            Bounds b = model.GetComponent<MeshFilter>().sharedMesh.bounds;
            inside = new Bounds(q * Vector3.Scale(b.center, scale), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                inside.Encapsulate(q * Vector3.Scale(p, scale));
            }
            float k = size / Mathf.Max(0.0001f, Mathf.Max(inside.size.x, Mathf.Max(inside.size.y, inside.size.z)));
            inside = new Bounds(inside.center * k, inside.size * k);
            model.SetParent(into, false);
            model.localPosition = Vector3.zero;
            model.localRotation = q;
            model.localScale = scale * k;
            model.gameObject.SetActive(true);
        }

        private void MakeRod()
        {
            GameObject go = new GameObject("FishRod", typeof(MeshFilter), typeof(MeshRenderer));
            rodGo = go.transform;
            rodGo.SetParent(transform, false);
            rodV = new Vector3[Rings * (Sides + 1)];
            rodN = new Vector3[rodV.Length];
            Vector2[] uv = new Vector2[rodV.Length];
            int[] tri = new int[(Rings - 1) * Sides * 6];
            for (int i = 0, t = 0; i < Rings; i++)
                for (int k = 0; k <= Sides; k++)
                {
                    int v = i * (Sides + 1) + k;
                    uv[v] = new Vector2(i / (Rings - 1f), 0.5f);
                    if (i == Rings - 1 || k == Sides) continue;
                    tri[t++] = v; tri[t++] = v + Sides + 1; tri[t++] = v + 1;
                    tri[t++] = v + 1; tri[t++] = v + Sides + 1; tri[t++] = v + Sides + 2;
                }
            rodMesh = new Mesh { name = "MG_FishRod" };
            rodMesh.MarkDynamic();
            rodMesh.vertices = rodV;
            rodMesh.normals = rodN;
            rodMesh.uv = uv;
            rodMesh.triangles = tri;
            go.GetComponent<MeshFilter>().sharedMesh = rodMesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = rodMaterial;
        }

        private ParticleSystem MakeSpray()
        {
            GameObject go = new GameObject("FishSpray");
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.maxParticles = 140;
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

        private static float Dim { get { return Mathf.Lerp(1f, 0.45f, DayLight.Night); } }

        private void Spray(Vector3 from, int count, float up, float wide, float big)
        {
            float dim = Dim;
            if (Accessibility.ReduceMotion) count = (count + 1) / 2;
            for (int i = 0; i < count; i++)
            {
                Vector2 c = UnityEngine.Random.insideUnitCircle;
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
                p.position = from + new Vector3(c.x, 0f, c.y) * big * 2f;
                p.velocity = new Vector3(c.x * wide, up * UnityEngine.Random.Range(0.45f, 1f), c.y * wide);
                p.startSize = big * UnityEngine.Random.Range(0.5f, 1.1f);
                p.startLifetime = UnityEngine.Random.Range(0.35f, 0.7f);
                p.startColor = new Color(dim, dim, dim, 0.9f);
                spray.Emit(p, 1);
            }
        }

        private void ShowThings(bool on)
        {
            if (rodGo == null || flo == null) return;
            rodGo.gameObject.SetActive(on);
            reel.gameObject.SetActive(on);
            flo.gameObject.SetActive(on);
            line.enabled = on;
            foreach (Renderer r in rings) r.enabled = false;
            shade.enabled = false;
        }

        // ---------- 시작과 끝 ----------

        /// <summary>낚시를 할 수 있는 자리에 앉아 있는지</summary>
        public static bool CanStart
        {
            get
            {
                WalkRest r = WalkRest.Current;
                return Instance != null && !On && r != null && (r.At == WalkRest.Place.Pier || r.At == WalkRest.Place.Boat) && !SeaTrip.Busy && !DreamStory.Running;
            }
        }

        public void Begin()
        {
            if (!CanStart) return;
            boat = WalkRest.Current.At == WalkRest.Place.Boat;
            spot = boat ? OnBoat : OnPier;
            On = true;
            hold = 0f;
            last = null;
            tip = tipGoal = spot.tipWait + Vector3.up * 0.25f;
            bend = bendGoal = spot.bendWait;
            grip = gripGoal = 0.31f;
            walkUi.HideRise();
            ui.Begin(End, Tap);
            ShowThings(true);
            StartCoroutine(Run());
        }

        /// <summary>그만하기. 하던 것은 그대로 두고 편히 앉아 쉬어요</summary>
        public void End()
        {
            if (!On) return;
            StopAllCoroutines();
            On = false;
            step = Step.Off;
            tapped = false;
            TakeAway();
            ShowThings(false);
            if (ui != null) ui.End();
            if (rig != null) { rig.EndFilm(); if (spot != null && rest != null && WalkRest.Resting) Settle(); }
        }

        private void Settle() { rig.BeginRest(spot.restYaw, spot.restFar, spot.restTilt); }

        private bool tapped;
        private void Tap() { tapped = true; }

        private void Say(string text) { if (Spoke != null) Spoke(text); }

        // ---------- 차례 ----------

        private void Go(Step s)
        {
            step = s;
            stepTime = 0f;
        }

        private IEnumerator Run()
        {
            bool fresh = !FishLog.Any;
            Cut(spot.wait, true);
            while (true)
            {
                // 드리우기
                Go(Step.Cast);
                AudioManager.Play(SfxId.FishCast);
                while (stepTime < 1.15f) yield return null;
                Spray(World(spot.flo), 7, 1.1f, 0.35f, 0.045f);
                ui.Hint("가만히 기다려요", "찌가 쏙 들어가면 누군가 온 거예요.");

                // 기다리기
                Go(Step.Wait);
                fish = null;
                float wait = Hurry ? 3.2f : fresh ? UnityEngine.Random.Range(7f, 10f) : UnityEngine.Random.Range(10f, 28f), chat = UnityEngine.Random.Range(4f, 8f), view = 2.5f;
                while (wait > 0f)
                {
                    float dt = Time.deltaTime;
                    bool busy = GardenUIBase.AnyWindowOpen;
                    if (!busy) { wait -= dt; chat -= dt; }
                    if (view > 0f) { view -= dt; if (view <= 0f) { rig.EndFilm(); Settle(); } }        // 이제 마음대로 둘러볼 수 있어요
                    if (chat <= 0f && wait > 5f) { chat = UnityEngine.Random.Range(13f, 22f); Say(Murmur()); }
                    if (fish == null && wait < 2.8f) Choose();
                    yield return null;
                }
                fresh = false;

                // 톡톡
                Go(Step.Bite);
                tapped = false;
                ui.Bite(true);
                ui.Hint("화면을 톡 눌러요", "천천히 눌러도 괜찮아요.");
                float again = 0f, left = 8f;
                Film(spot.bite, true);
                while (!tapped && left > 0f)
                {
                    left -= Time.deltaTime;
                    again -= Time.deltaTime;
                    if (again <= 0f)
                    {
                        again = 2.1f;
                        AudioManager.Play(SfxId.FishBite);
                        PhoneBuzz.Soft();
                        Spray(World(spot.flo), 5, 0.9f, 0.4f, 0.04f);
                    }
                    yield return null;
                }
                ui.Bite(false);
                if (!tapped)
                {
                    Go(Step.Gone);
                    fish = null;
                    Say("갔네요. 괜찮아요.\n바다가 집이니까요.");
                    ui.Hint("다시 드리울게요", null);
                    while (stepTime < 2.8f) yield return null;
                    Film(spot.wait, true);
                    continue;
                }

                // 감기
                bool easy = Accessibility.EasyFishing;
                Bring();
                Go(Step.Reel);
                Cut(spot.pull, false);
                AudioManager.Play(SfxId.FishSplash);
                Spray(World(spot.far), 16, 1.9f, 0.9f, 0.07f);
                d = 1f;
                pulling = false;
                restLeft = 1.6f;
                float tick = 0f;
                ui.Pad(!easy);
                while (d > 0f)
                {
                    float dt = Time.deltaTime;
                    bool held = easy || ui.Held;
                    if (pulling)
                    {
                        pullLeft -= dt * (held && !easy ? 1f : 1.8f);       // 놓아 주면 더 빨리 지쳐요
                        if (pullLeft <= 0f) { pulling = false; restLeft = UnityEngine.Random.Range(1.5f, 2.4f); }
                    }
                    else if (held || restLeft > 0.4f)
                    {
                        restLeft -= dt;
                        if (restLeft <= 0f && d > 0.12f) { pulling = true; pullLeft = UnityEngine.Random.Range(1.3f, 2.1f); AudioManager.Play(SfxId.FishSplash, 0f, 0.6f); }
                    }
                    if (held) d -= dt * (pulling ? 0.035f : 0.25f) / Mathf.Lerp(0.85f, 1.35f, Mathf.InverseLerp(0.2f, 0.66f, fishLong));
                    ui.Hint(pulling ? easy ? "힘이 세네요!" : "잠깐 놓아 주세요" : easy ? "줄을 감고 있어요" : "꾹 누르면 줄을 감아요", easy ? "가만히 보고 있어도 돼요." : pulling ? "물고기가 당기고 있어요." : "줄은 끊어지지 않아요.");
                    if (held && !pulling) { tick -= dt; if (tick <= 0f) { tick = 0.16f; AudioManager.Play(SfxId.FishReel); } }
                    splash -= dt;
                    if (splash <= 0f)
                    {
                        splash = pulling ? 0.07f : 0.16f;
                        Spray(new Vector3(mouth.x, World(Vector3.zero).y + 0.03f, mouth.z), pulling ? 4 : 2, pulling ? 1.7f : 1.0f, pulling ? 0.9f : 0.5f, 0.055f);
                    }
                    yield return null;
                }
                ui.Pad(false);

                // 만나기
                Go(Step.Meet);
                tip = tipGoal = spot.tipMeet;
                bend = bendGoal = spot.bendMeet;
                grip = gripGoal = 0.41f;
                Cut(spot.face, false);
                CatchSave before = FishLog.Of(fish);
                bool bigger = before != null && fishCm > before.size;
                bool first = FishLog.Write(fish, fishCm, fishGlow, boat);
                AudioManager.Play(first ? SfxId.Discover : SfxId.Harvest, 0.1f);
                AudioManager.Play(SfxId.FishSplash, 0f, 0.5f);
                last = fish.id;
                ui.Hint(null, null);
                if (fish.tale || fishGlow) StartCoroutine(Glitter());
                yield return new WaitForSeconds(0.45f);
                if (first && !System.IO.File.Exists(FishLog.PhotoPath(fish))) yield return Snap(fish);
                yield return new WaitForSeconds(0.25f);
                int answer = 0;
                ui.Meet(fish, fishCm, fishGlow, first, bigger, keep => answer = keep ? 2 : 1);
                while (answer == 0) yield return null;
                if (answer == 2)
                {
                    plants.Seeds.AddItem(CatchBook.ItemOf(fish), 1);
                    ProgressStore.Save();
                    AudioManager.Play(SfxId.Harvest, 0f, 0.7f);
                }
                else
                {
                    dropping = true;
                    dropTime = 0f;
                    while (dropTime < 0.42f) { dropTime += Time.deltaTime; yield return null; }
                    dropping = false;
                    AudioManager.Play(SfxId.FishSplash);
                    Spray(new Vector3(tray.position.x, World(Vector3.zero).y + 0.03f, tray.position.z), 14, 1.7f, 0.8f, 0.07f);
                    TakeAway();
                    yield return new WaitForSeconds(0.9f);
                }
                TakeAway();
                Cut(spot.wait, false);
                if (answer == 1) Say(Bye[UnityEngine.Random.Range(0, Bye.Length)]);
            }
        }

        private bool dropping;
        private float dropTime;

        // ---------- 몽이의 말 ----------
        // ※ AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요

        private static readonly string[] Bye = { "잘 가요! 또 놀러 와요.", "집에 잘 가고 있어요.", "꼬리로 인사했어요. 봤어요?", "바다가 다시 한 마리만큼 채워졌네요." };

        private static readonly string[] Talk =
        {
            "찌가 둥둥.\n우리도 둥둥.", "안 와도 괜찮아요.\n앉아 있는 것도 낚시예요.", "물고기도 지금\n쉬는 중일지 몰라요.",
            "아무것도 안 하는데\n심심하지 않네요.", "바다가 숨 쉬는 소리가 나요.\n들려요?", "누가 오려나.\n천천히 와도 돼요.",
            "이렇게 가만히 있으면\n바람이 먼저 와요.", "낚싯대가 꼭\n기다란 안테나 같아요.",
        };
        private static readonly string[] TalkNight = { "찌에 불이 켜졌어요.\n반딧불 같아요.", "우리 등불 보고\n오징어가 올지도 몰라요.", "밤바다는 까만 이불 같아요.\n포근해요." };
        private static readonly string[] TalkRain = { "빗방울도 톡톡,\n찌도 톡톡.", "비 오는 날에는\n물고기도 신이 난대요." };
        private static readonly string[] TalkSnow = { "눈이 찌 위에 앉았어요.\n둘이 친구인가 봐요.", "손 시리면 말해요.\n제 배가 따뜻해요." };

        private string spoken;

        private string Murmur()
        {
            string[] from = Talk;
            float night, dusk, dawn;
            TimeOfDay.Get(out night, out dusk, out dawn);
            if (UnityEngine.Random.value < 0.45f)
            {
                if (GardenWeather.Raining) from = TalkRain;
                else if (GardenWeather.Id == EnvironmentId.Snow) from = TalkSnow;
                else if (night > 0.6f) from = TalkNight;
            }
            string s = from[UnityEngine.Random.Range(0, from.Length)];
            if (s == spoken) s = from[(Array.IndexOf(from, s) + 1) % from.Length];
            return spoken = s;
        }

        // ---------- 친구 부르기 ----------

        private void Choose()
        {
            fish = NextId != null ? CatchBook.Find(NextId) : null;
            NextId = null;
            if (fish == null && Parade >= 0) fish = CatchBook.All[Parade++ % CatchBook.All.Length];
            if (fish == null) fish = CatchBook.Pick(boat, last);
            fishCm = CatchBook.SizeOf(fish);
            fishGlow = !fish.tale && UnityEngine.Random.value < 0.025f;
            fishLong = Mathf.Clamp(0.078f * Mathf.Sqrt(fishCm), 0.2f, 0.66f);      // 화면에서는 아주 작거나 큰 친구도 알아보기 좋은 크기로
            shadeAt = spot.flo + new Vector3(0.9f, 0f, 1.1f);
            shadeShow = 0f;
        }

        private void Bring()
        {
            TakeAway();
            Bounds b;
            body = models.Find(fish.id);
            Put(body, tray, fishLong, out bodyAt, out bodySize, out bodyTurn, out b);
            nose = new Vector3(0f, b.center.y * 0.5f, b.max.z);
            top = new Vector3(0f, b.max.y, b.center.z);
            Renderer r = body.GetComponent<Renderer>();
            if (fishGlow) props.SetColor(ColorId, Warm); else props.Clear();
            r.SetPropertyBlock(fishGlow ? props : null);
        }

        /// <summary>아주 가끔 만나는 노을빛 친구의 색 (곱해요)</summary>
        public static readonly Color Warm = new Color(1.12f, 0.84f, 0.60f, 1f);

        private void TakeAway()
        {
            dropping = false;
            if (body == null || models == null) return;
            body.SetParent(models, false);
            body.localPosition = bodyAt;
            body.localRotation = bodyTurn;
            body.localScale = bodySize;
            body = null;
        }

        private IEnumerator Glitter()
        {
            for (int i = 0; i < (Accessibility.ReduceMotion ? 2 : 6); i++)
            {
                fx.Sparkle(tray.position + UnityEngine.Random.insideUnitSphere * 0.3f, 5, new Color(1f, 0.92f, 0.62f, 1f));
                yield return new WaitForSeconds(0.2f);
            }
        }

        // 처음 만난 날의 사진. 화면은 그대로 두고 옆에 카메라를 하나 더 놓아 찍어요
        private IEnumerator Snap(CatchInfo c)
        {
            GameObject go = new GameObject("FishShot");
            Camera eye = go.AddComponent<Camera>();
            eye.CopyFrom(cam);
            go.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation * Quaternion.Euler(-1.5f, 0f, 0f));
            eye.fieldOfView = 34f;
            eye.depth = cam.depth - 2f;
            eye.GetUniversalAdditionalCameraData().renderPostProcessing = cam.GetUniversalAdditionalCameraData().renderPostProcessing;
            RenderTexture rt = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            eye.targetTexture = rt;
            yield return new WaitForEndOfFrame();
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
            t.Apply(false);
            RenderTexture.active = before;
            eye.targetTexture = null;
            Destroy(go);
            rt.Release();
            Destroy(rt);
            FishLog.KeepPhoto(c, t.EncodeToJPG(90));
            Destroy(t);
        }

        // ---------- 카메라 ----------

        private Vector3 World(Vector3 p)
        {
            if (boat && SeaTrip.Instance != null) return SeaTrip.Instance.Middle + p;
            return transform.position + PierDream.At(p.x, p.y, p.z);
        }

        private void Cut(Shot s, bool gently)
        {
            if (!gently) rig.EndFilm();
            Film(s, gently);
        }

        private void Film(Shot s, bool gently)
        {
            Vector3 eye = World(s.eye), look = World(s.look), way = look - eye;
            float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, down = Mathf.Asin(-way.y / way.magnitude) * Mathf.Rad2Deg;
            rig.Film(look, yaw, down, way.magnitude, 0f, gently, s.view, World(Vector3.zero).y);
        }

        // ---------- 매 프레임 ----------

        private void Update()
        {
            if (!On) return;
            if (rest == null || !WalkRest.Resting || DreamStory.Running) { End(); return; }
            float dt = Time.deltaTime;
            stepTime += dt;
            hold = Mathf.MoveTowards(hold, 1f, dt / 0.45f);
            Aim();
            float k = 1f - Mathf.Exp(-(step == Step.Cast ? 7f : 9f) * dt);
            tip = Vector3.Lerp(tip, tipGoal, k);
            bend = Vector3.Lerp(bend, bendGoal, k);
            grip = Mathf.Lerp(grip, gripGoal, k);
        }

        // 지금 낚싯대가 있어야 할 자리
        private void Aim()
        {
            float t = Time.time, calm = Accessibility.ReduceMotion ? 0.3f : 1f;
            switch (step)
            {
                case Step.Cast:
                    // 뒤로 젖혔다가 앞으로
                    bool back = stepTime < 0.42f;
                    tipGoal = back ? spot.bendWait + new Vector3(0.05f, 0.75f, -0.55f) : spot.tipWait + new Vector3(0f, -0.12f, 0.12f);
                    bendGoal = back ? spot.bendWait + new Vector3(0f, 0.18f, -0.15f) : spot.bendWait;
                    gripGoal = back ? 0.38f : 0.31f;
                    break;
                case Step.Bite:
                    float jerk = Mathf.Max(0f, Mathf.Sin(t * 9f)) * 0.07f * calm;
                    tipGoal = spot.tipBite - Vector3.up * jerk;
                    bendGoal = spot.bendBite;
                    gripGoal = 0.32f;
                    break;
                case Step.Reel:
                    float pull = pulling ? 1f : 0f;
                    tipGoal = spot.tipPull + new Vector3(Mathf.Sin(t * 2.2f) * 0.05f * calm, -0.10f * pull + Mathf.Sin(t * 17f) * 0.015f * pull * calm, 0f);
                    bendGoal = spot.bendPull + Vector3.up * 0.05f * pull;
                    gripGoal = 0.37f;
                    break;
                case Step.Meet:
                    tipGoal = spot.tipMeet + Vector3.up * (body == null ? 0.06f : 0f);
                    bendGoal = spot.bendMeet;
                    gripGoal = 0.41f;
                    break;
                default:
                    tipGoal = spot.tipWait + Vector3.up * Mathf.Sin(t * 0.9f) * 0.012f * calm;
                    bendGoal = spot.bendWait;
                    gripGoal = 0.31f;
                    break;
            }
            if (boat && GardenWeather.Raining && step != Step.Meet && step != Step.Reel)
            {
                // 우산 밑으로 낮게 내밀어요
                tipGoal.y -= 0.42f;
                bendGoal.y -= 0.42f;
            }
        }

        private void LateUpdate()
        {
            if (!On) return;
            Transform me = mover.transform;
            Vector3 hands = me.TransformPoint(new Vector3(0f, grip, step == Step.Meet ? 0.17f : 0.145f));
            Vector3 side = me.right * 0.055f;
            float k = Mathf.SmoothStep(0f, 1f, hold);
            Reach(armL, foreL, handL, hands - side, k);
            Reach(armR, foreR, handR, hands + side, k);

            Vector3 a = hands, b = World(bend), c = World(tip), start = (b - a).normalized;
            DrawRod(a - start * 0.16f, b, c);
            Vector3 r = Curve(a - start * 0.16f, b, c, 0.17f);
            reel.SetPositionAndRotation(r - Vector3.up * 0.036f, me.rotation);
            MoveFloat(c);
            MoveShade();
            MoveFish(c);
            DrawLine(c);
            MoveRings();
        }

        private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, float t) { return Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t); }

        // 손이 닿을 자리로 팔을 굽혀요
        private static void Reach(Transform up, Transform low, Transform hand, Vector3 target, float k)
        {
            if (up == null || low == null || hand == null || k <= 0f) return;
            target = Vector3.Lerp(hand.position, target, k);
            Vector3 u = up.position - low.position, v = hand.position - low.position;
            float a = u.magnitude, b = v.magnitude;
            if (a < 1e-4f || b < 1e-4f) return;
            float far = Mathf.Clamp((target - up.position).magnitude, Mathf.Abs(a - b) + 0.002f, a + b - 0.002f);
            float want = Mathf.Acos(Mathf.Clamp((a * a + b * b - far * far) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 axis = Vector3.Cross(u, v);
            if (axis.sqrMagnitude < 1e-10f) axis = up.right;
            low.rotation = Quaternion.AngleAxis(want - Vector3.Angle(u, v), axis.normalized) * low.rotation;
            up.rotation = Quaternion.FromToRotation(hand.position - up.position, target - up.position) * up.rotation;
        }

        private void DrawRod(Vector3 a, Vector3 b, Vector3 c)
        {
            rodGo.SetPositionAndRotation(a, Quaternion.identity);
            Vector3 right = Vector3.zero;
            for (int i = 0; i < Rings; i++)
            {
                float t = i / (Rings - 1f);
                Vector3 p = Curve(a, b, c, t) - a, way = (Curve(a, b, c, Mathf.Min(1f, t + 0.02f)) - Curve(a, b, c, Mathf.Max(0f, t - 0.02f))).normalized;
                right = i == 0 ? Vector3.Cross(way, Vector3.up) : right - way * Vector3.Dot(right, way);
                if (right.sqrMagnitude < 1e-6f) right = Vector3.Cross(way, Vector3.forward);
                right.Normalize();
                Vector3 up = Vector3.Cross(right, way);
                float fat = t < 0.09f ? 0.0168f : 0.0138f * (1f - 0.78f * t);
                for (int k = 0; k <= Sides; k++)
                {
                    float q = k * Mathf.PI * 2f / Sides;
                    Vector3 n = right * Mathf.Cos(q) + up * Mathf.Sin(q);
                    int v = i * (Sides + 1) + k;
                    rodV[v] = p + n * fat;
                    rodN[v] = n;
                }
            }
            rodMesh.vertices = rodV;
            rodMesh.normals = rodN;
            rodMesh.RecalculateBounds();
        }

        private void MoveFloat(Vector3 rodTip)
        {
            bool show = step == Step.Cast || step == Step.Wait || step == Step.Bite || step == Step.Gone;
            if (flo.gameObject.activeSelf != show) flo.gameObject.SetActive(show);
            if (!show) return;
            float t = Time.time, calm = Accessibility.ReduceMotion ? 0.35f : 1f;
            Vector3 at = World(spot.flo);
            float lean = 6f;
            if (step == Step.Cast)
            {
                float fly = Mathf.InverseLerp(0.5f, 1.15f, stepTime);
                Vector3 hang = rodTip - Vector3.up * 0.30f;
                at = Vector3.Lerp(hang, at, fly) + Vector3.up * (Mathf.Sin(fly * Mathf.PI) * 0.55f);
                lean = 40f * Mathf.Sin(fly * Mathf.PI);
            }
            else if (step == Step.Bite)
            {
                float dip = Mathf.Repeat(t * 0.9f, 1f);
                at.y -= (0.045f + 0.035f * Mathf.Abs(Mathf.Sin(t * 8f)) * (dip < 0.6f ? 1f : 0.3f)) * Mathf.Max(0.6f, calm);
                lean = 16f;
            }
            else at.y += Mathf.Sin(t * 1.9f) * 0.008f * calm;
            flo.SetPositionAndRotation(at, Quaternion.Euler(Mathf.Sin(t * 1.3f) * lean * calm, 0f, Mathf.Cos(t * 1.1f) * lean * calm));
        }

        // 다가오는 그림자. 이야기 속 물고기도 그림자는 똑같아요
        private void MoveShade()
        {
            bool near = (step == Step.Wait && fish != null) || step == Step.Bite, away = step == Step.Gone;
            shadeShow = Mathf.MoveTowards(shadeShow, near ? 1f : 0f, Time.deltaTime / (away ? 1.4f : 1.1f));
            shade.enabled = shadeShow > 0f && (near || away);
            if (!shade.enabled) return;
            float t = Time.time;
            Vector3 want = spot.flo + (step == Step.Bite ? new Vector3(0.20f, 0f, 0.26f) : away ? new Vector3(1.6f, 0f, 2.0f) : new Vector3(0.34f, 0f, 0.42f));
            want += new Vector3(Mathf.Sin(t * 1.3f), 0f, Mathf.Cos(t * 1.1f)) * 0.05f;
            Vector3 was = shadeAt;
            shadeAt = Vector3.MoveTowards(shadeAt, want, Time.deltaTime * (away ? 0.9f : 0.42f));
            Vector3 way = away ? shadeAt - was : spot.flo - shadeAt;
            way.y = 0f;
            Vector3 p = World(shadeAt);
            p.y = World(Vector3.zero).y + 0.018f;
            float size = Mathf.Lerp(0.32f, 0.62f, Mathf.InverseLerp(0.2f, 0.66f, fishLong));
            shade.transform.position = p;
            if (way.sqrMagnitude > 1e-6f) shade.transform.rotation = Quaternion.Slerp(shade.transform.rotation, Quaternion.LookRotation(way), 1f - Mathf.Exp(-6f * Time.deltaTime));
            shade.transform.localScale = Vector3.one * size;
            shadeMat.SetFloat(WagId, t * 7f);
            shadeMat.SetColor(TintId, new Color(0.04f, 0.24f, 0.36f, 0.42f * shadeShow));
        }

        private void MoveFish(Vector3 rodTip)
        {
            if (body == null) return;
            float t = Time.time, calm = Accessibility.ReduceMotion ? 0.35f : 1f, sea = World(Vector3.zero).y;
            if (step == Step.Reel)
            {
                Vector3 p = World(Vector3.Lerp(spot.near, spot.far, d)), way = rodTip - p;
                way.y = 0f;
                Vector3 across = Vector3.Cross(Vector3.up, way.normalized);
                p += across * (Mathf.Sin(t * 1.9f) * 0.20f * d * (pulling ? 1.3f : 1f));
                p.y = sea - 0.02f + (pulling ? Mathf.Abs(Mathf.Sin(t * 5.2f)) * 0.13f : 0.03f + Mathf.Sin(t * 4f) * 0.02f) * Mathf.Max(0.5f, calm);
                float wag = Mathf.Sin(t * (pulling ? 15f : 9f)) * (pulling ? 24f : 14f) * calm;
                Vector3 look = fish.hang != CatchHang.Front ? way : -way;
                tray.SetPositionAndRotation(p, Quaternion.LookRotation(look) * Quaternion.Euler(pulling ? -38f : -24f, wag, Mathf.Sin(t * 6f) * 12f * calm));
                mouth = tray.TransformPoint(fish.hang == CatchHang.Side || fish.hang == CatchHang.Back ? nose : top);
                return;
            }
            if (step != Step.Meet) return;
            Vector3 face = cam.transform.position - tray.position;
            face.y = 0f;
            face.Normalize();
            Vector3 right = Vector3.Cross(face, Vector3.up);        // 화면의 오른쪽
            Quaternion q;
            Vector3 hook = nose;
            switch (fish.hang)
            {
                case CatchHang.Back: q = Quaternion.LookRotation(Vector3.up * 0.97f - right * 0.2f, face); break;
                case CatchHang.Stand: q = Quaternion.LookRotation(face * 0.45f - right * 0.9f); hook = top; break;
                case CatchHang.Front: q = Quaternion.LookRotation(face * 0.9f - right * 0.25f - Vector3.up * 0.34f); hook = top; break;
                default: q = Quaternion.LookRotation(Vector3.up * 0.93f - right * 0.37f, right); break;
            }
            float swing = Mathf.Sin(t * 2.1f) * 5f * calm * Mathf.Lerp(2.2f, 1f, Mathf.Clamp01(stepTime / 2f));
            q = Quaternion.AngleAxis(swing, face) * Quaternion.AngleAxis(Mathf.Sin(t * 7f) * 4f * calm * Mathf.Clamp01(1.6f - stepTime * 0.5f), Vector3.up) * q;
            Vector3 m = World(spot.meet);
            m.y = sea + Mathf.Clamp(0.72f + fishLong * 0.85f, 0.9f, 1.3f);
            mouth = m;
            if (dropping) m.y -= 5.2f * dropTime * dropTime + 0.6f * dropTime;
            tray.SetPositionAndRotation(m - q * hook, q);
        }

        private void DrawLine(Vector3 rodTip)
        {
            Vector3 end;
            float sag;
            if (step == Step.Reel) { end = mouth; sag = 0.01f; }
            else if (step == Step.Meet) { end = body != null && !dropping ? mouth : rodTip - Vector3.up * 0.5f; sag = 0f; }
            else { end = flo.TransformPoint(new Vector3(0f, 0.075f, 0f)); sag = step == Step.Bite ? 0.08f : step == Step.Cast ? 0.1f : 0.32f; }
            float floor = World(Vector3.zero).y + 0.02f;
            for (int i = 0; i < LinePoints; i++)
            {
                float t = i / (LinePoints - 1f);
                Vector3 p = Vector3.Lerp(rodTip, end, t);
                p.y = Mathf.Max(p.y - Mathf.Sin(Mathf.PI * t) * sag, Mathf.Min(floor, end.y));
                line.SetPosition(i, p);
            }
            float dim = Dim;
            lineMat.SetColor(TintId, new Color(dim, dim, dim, 0.85f));
        }

        private void MoveRings()
        {
            bool still = step == Step.Wait, bite = step == Step.Bite, pull = step == Step.Reel;
            float dim = Dim, sea = World(Vector3.zero).y + 0.022f;
            Vector3 at = pull ? mouth : World(spot.flo);
            at.y = sea;
            for (int i = 0; i < rings.Length; i++)
            {
                Renderer r = rings[i];
                bool show = (still && i < 2) || bite || (pull && i < 2);
                r.enabled = show;
                if (!show) continue;
                float k = Mathf.Repeat(Time.time * (still ? 0.34f : bite ? 0.95f : 1.1f) * (Accessibility.ReduceMotion ? 0.5f : 1f) + i / (still || pull ? 2f : 3f), 1f);
                r.transform.position = at;
                r.transform.localScale = Vector3.one * Mathf.Lerp(still ? 0.14f : 0.18f, still ? 0.62f : bite ? 0.98f : 1.05f, k);
                ringMats[i].SetFloat(WidthId, Mathf.Lerp(0.16f, 0.06f, k));
                ringMats[i].SetColor(TintId, new Color(dim, dim, dim, (still ? 0.45f : 0.8f) * (1f - k)));
            }
        }

        /// <summary>찌의 자리 ([톡톡!] 말풍선)</summary>
        public Vector3 FloatAt { get { return World(spot != null ? spot.flo : Vector3.zero); } }
    }
}
