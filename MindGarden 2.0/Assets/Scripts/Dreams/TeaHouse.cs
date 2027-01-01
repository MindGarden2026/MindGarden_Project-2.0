using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 초원 입구의 몽이네 찻집 (몽이의 두 번째 꿈)
    //  - 0 빈 풀밭(작은 팻말) → 1 터 → 2 뼈대 → 3 찻집. 단계마다 모델을 켜고 꺼요.
    //  - 다 지으면 창구에서 차를 끓이고(TeaUI), 테이블에 나란히 앉아 쉬어요 (WalkRest).
    //  - 건네도 햇살은 받지 않아요. 받은 친구의 몸짓을 보고, 쉬고 싶은 만큼 앉아 있어요.
    public class TeaHouse : MonoBehaviour
    {
        // 찻집의 자리. 모델과 함께 정했어요. u는 오른쪽, v는 안쪽, h는 바닥에서의 높이 (미터)
        public const float Yaw = 62f, Floor = 0.14f;
        private const float X = 6.3f, Y = -0.1528f, Z = -12.3f, Cos = 0.469472f, Sin = 0.882948f;

        /// <summary>찻집에서 본 자리를 초원에서 본 자리로</summary>
        public static Vector3 At(float u, float h, float v) { return new Vector3(X + u * Cos + v * Sin, Y + h, Z - u * Sin + v * Cos); }

        /// <summary>초원에서 본 자리를 찻집에서 본 자리로 (x = u, y = v)</summary>
        public static Vector2 Local(float x, float z) { return new Vector2((x - X) * Cos - (z - Z) * Sin, (x - X) * Sin + (z - Z) * Cos); }

        [SerializeField] private MeadowNav nav;
        [SerializeField] private MeadowGrass grass;
        [SerializeField] private WalkRest rest;
        [SerializeField] private DreamStory story;
        [SerializeField] private DreamUI book;
        [SerializeField] private TeaUI counter;
        [SerializeField] private HomeUI curtain;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private GardenGuests guests;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private GardenFx fx;
        [SerializeField] private WalkUI ui;
        [SerializeField] private Sprite mongiSprite;
        [Tooltip("팻말, 바닥돌, 1단계, 2단계, 완성")]
        [SerializeField] private GameObject[] parts = new GameObject[0];
        [Tooltip("김이 되는 부드러운 동그라미 머티리얼 (MindGarden/Glow)")]
        [SerializeField] private Material steamMaterial;

        private bool building;
        private int preview = -1;
        private SpriteRenderer served;
        private Pet guest;
        private ParticleSystem steam;
        private float chimney, cup;

        public static TeaHouse Instance { get; private set; }
        public static readonly List<Vector4> Lamps = new List<Vector4>(), Halos = new List<Vector4>();
        /// <summary>화면을 가리고 자리를 옮기는 중인지</summary>
        public static bool Busy { get; private set; }
        /// <summary>다 지어서 앉을 수 있는지</summary>
        public static bool Open { get { return Instance != null && Instance.Stage >= 3; } }
        private static bool Seated { get { return WalkRest.Resting && WalkRest.Current != null && WalkRest.Current.At == WalkRest.Place.Tea; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Busy = false;
            Lamps.Clear();
            Halos.Clear();
        }

        public int Stage { get { return preview >= 0 ? preview : Mathf.Clamp(MongiDreams.Of(DreamBook.Tea).stage, 0, 3); } }

        private void Awake()
        {
            served = new GameObject("Served").AddComponent<SpriteRenderer>();
            served.transform.SetParent(transform, false);
            served.gameObject.SetActive(false);
            steam = MakeSteam();
        }

        private void OnEnable()
        {
            Instance = this;
            Show();
        }

        private void OnDisable()
        {
            Clear();
            building = Busy = false;
            Lamps.Clear();
            Halos.Clear();
            if (book != null) book.ShowNear(DreamBook.Tea, false);
            if (counter != null) counter.ShowNear(false);
            if (Instance == this) Instance = null;
        }

        private void Show()
        {
            int s = Stage;
            parts[0].SetActive(s == 0 && MongiDreams.Found);
            parts[1].SetActive(s >= 1);
            parts[2].SetActive(s == 1);
            parts[3].SetActive(s == 2);
            parts[4].SetActive(s >= 3);
            if (nav.SetTea(s)) grass.Replant(mover.transform.position);
            Lamps.Clear();
            Halos.Clear();
            if (s < 3) return;
            Vector3 o = transform.position;
            Lamps.Add(Light(o + At(-0.45f, 1.1f, -0.3f), 3.0f));
            Lamps.Add(Light(o + At(0f, 1.2f, -2.1f), 3.4f));
            for (int i = 0; i < 8; i++)
            {
                float t = (i + 0.5f) / 8f;
                Halos.Add(Light(o + At(-1.45f + 2.9f * t, 1.465f - 0.18f * Mathf.Sin(Mathf.PI * t), -2.46f), 0.42f));
            }
            Halos.Add(Light(o + At(0f, 1.86f, -0.9f), 0.7f));
        }

        private static Vector4 Light(Vector3 p, float range) { return new Vector4(p.x, p.y, p.z, range); }

        private void Update()
        {
            Vector3 me = mover.transform.position - transform.position;
            Vector2 at = Local(me.x, me.z);
            bool free = !building && !Busy && !DreamStory.Running && !WalkRest.Resting && !MeadowController.Instance.IsMoving;
            bool near = at.x > -3f && at.x < 3f && at.y > -4.6f && at.y < 1.6f;
            book.ShowNear(DreamBook.Tea, free && near && MongiDreams.Found && preview < 0 && Stage < 3);
            counter.ShowNear(free && near && Stage >= 3);
            if (served.gameObject.activeSelf && !Seated && !Busy && !DreamStory.Running) Clear();
            Steam();
        }

        private void LateUpdate()
        {
            if (served.gameObject.activeSelf) served.transform.rotation = cam.transform.rotation;
        }

        // ---------- 누르기 ----------

        public bool OnTap(Ray ray)
        {
            if (building || Busy || !MongiDreams.Found || preview >= 0) return false;
            int s = Stage;
            Quaternion back = Quaternion.Euler(0f, -Yaw, 0f);
            Vector3 o = transform.position + At(0f, 0f, 0f);
            Ray inside = new Ray(back * (ray.origin - o), back * ray.direction);
            Bounds b = s == 0 ? new Bounds(new Vector3(0f, 0.45f, -1.6f), new Vector3(0.9f, 1.1f, 0.6f))
                : s < 3 ? new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(3f, 1.6f, 2.2f))
                : new Bounds(new Vector3(0f, 1.2f, 0f), new Vector3(2.9f, 2.5f, 2.0f));
            float d;
            if (!b.IntersectRay(inside, out d) || d > 30f) return false;
            mover.WalkTo(transform.position + At(0.3f, 0f, s >= 3 ? -2.3f : -3.1f), o, () => { if (s < 3) book.OpenDream(DreamBook.Tea); else GoIn(); });
            return true;
        }

        // ---------- 창구 ----------

        /// <summary>창구 앞에 서서 차를 끓여요</summary>
        public void GoIn()
        {
            if (Busy || building || Stage < 3 || WalkRest.Resting || !MeadowController.Active || MeadowController.Instance.IsMoving) return;
            StartCoroutine(Enter());
        }

        private IEnumerator Enter()
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.25f);
            Vector3 o = transform.position;
            mover.Warp(nav.Ground(o + At(0.66f, 0f, -1.35f)), Yaw - 60f);
            Vector3 spot = o + At(-0.50f, Floor + 0.37f, -0.50f);
            mongi.Warp(spot, Yaw - 180f);
            mongi.SitAt(spot, Yaw - 180f, false);
            rig.Film(o + At(-0.46f, 0.599f, -0.68f), Yaw, 10f, 2f, 0f, false, 50f);
            counter.Open();
            yield return null;
            yield return curtain.Fade(0f, 0.35f);
            mover.InputLocked = false;
            Busy = false;
        }

        /// <summary>창구에서 나와요</summary>
        public void GoOut() { if (!Busy) StartCoroutine(Exit()); }

        private IEnumerator Exit()
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.25f);
            OutOfCounter();
            rig.EndFilm();
            counter.Done();
            yield return curtain.Fade(0f, 0.35f);
            mover.InputLocked = false;
            Busy = false;
        }

        private void OutOfCounter()
        {
            Vector3 o = transform.position;
            mover.Warp(nav.Ground(nav.NearestFree(o + At(0.3f, 0f, -2.25f))), Yaw);
            mongi.Warp(nav.Ground(nav.NearestFree(o + At(0.35f, 0f, -3.2f))), Yaw);
        }

        // ---------- 나란히 앉기 ----------

        /// <summary>오늘 정원에 들른 손님. 없으면 만난 적 있는 손님 가운데 하나, 아무도 만난 적 없으면 null</summary>
        public PetDefinition GuestToday { get { return guests.ForTea(); } }

        /// <summary>한 잔 건네고 테이블에 나란히 앉아요. who: "me", "mongi", 또는 손님의 id</summary>
        public void Serve(Dish dish, string who)
        {
            if (Busy || !plants.Seeds.TrySpendItem(dish.id, 1)) return;
            ProgressStore.Save();
            StartCoroutine(Table(dish, who));
        }

        private IEnumerator Table(Dish dish, string who)
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.3f);
            counter.Done();
            OutOfCounter();
            rest.SitNow(WalkRest.Place.Tea);
            rig.EndFilm();
            FilmTable(false);
            Put(dish);
            PetDefinition def = who == "me" || who == "mongi" ? null : guests.DefinitionOf(who);
            if (def != null)
            {
                guest = pets.Host(def);
                if (guest != null) guest.Hold(transform.position + At(-0.66f, Floor + 0.37f, -1.24f), Yaw - 176f);
            }
            yield return new WaitForSecondsRealtime(0.9f);      // 가려진 동안 자리에 앉아요
            yield return curtain.Fade(0f, 0.6f);
            mover.InputLocked = false;
            Busy = false;
            yield return new WaitForSecondsRealtime(0.5f);
            string did = dish.snack ? " 한 입 먹었어요." : " 한 모금 마셨어요.";
            if (guest != null)
            {
                pets.Greet(guest);
                book.ShowNote(def.IconOf(0), KoreanJosa.Fill("{name:이가}", def.displayName) + did, TeaBook.GuestLine(GardenGuests.InfoOf(def.id), dish), 7f);
            }
            else if (who == "mongi")
            {
                AudioManager.Play(SfxId.MongiHop);
                fx.Sparkle(mongi.Body.center + Vector3.up * 0.2f, 8, new Color(1f, 0.90f, 0.55f, 1f));
                book.ShowNote(mongiSprite, "몽이가" + did, TeaBook.MongiLine, 7f);
            }
            else
            {
                book.ShowNote(counter.IconOf(dish.id), dish.name, TeaBook.MyLine, 7f);
                WishNotes.Tell("tea_me");
            }
        }

        /// <summary>테이블을 바라봐요 (WalkRest가 앉아 있는 동안 불러요)</summary>
        public void FilmTable(bool gently) { rig.Film(transform.position + At(-0.60f, 0.406f, -1.636f), Yaw, 15f, 4f, 0f, gently, 50f); }

        private void Put(Dish dish)
        {
            Sprite s = counter.IconOf(dish.id);
            served.sprite = s;
            served.transform.position = transform.position + At(-0.70f, Floor + 0.53f, -1.86f);
            served.transform.localScale = Vector3.one * (0.24f / Mathf.Max(0.01f, s != null ? s.bounds.size.x : 1f));
            served.gameObject.SetActive(true);
        }

        private void Clear()
        {
            if (served != null) served.gameObject.SetActive(false);
            if (guest != null) Destroy(guest.gameObject);
            guest = null;
        }

        // ---------- 한 단계 짓기 ----------

        public void Tend()
        {
            if (building || Busy || DreamStory.Running || !MeadowController.Active || MeadowController.Instance.IsMoving || !MongiDreams.Full(DreamBook.Find(DreamBook.Tea))) return;
            StartCoroutine(Build());
        }

        private IEnumerator Build()
        {
            DreamInfo info = DreamBook.Find(DreamBook.Tea);
            building = true;
            story.Begin();
            yield return curtain.Fade(1f, 0.5f);
            DreamStep step = MongiDreams.Step(info);
            MongiDreams.Advance(info);
            Show();
            Vector3 o = transform.position;
            bool last = Stage >= 3;
            if (last)
            {
                rest.SitNow(WalkRest.Place.Tea);
                Put(TeaBook.Find(TeaBook.FlowerTea));
                rig.Film(o + At(-0.60f, 0.376f, -1.75f), Yaw - 4f, 9f, 3.5f, 0f, false, 46f);
                yield return new WaitForSecondsRealtime(1.3f);      // 가려진 동안 자리에 앉아요
                yield return MongiDreams.Snap(cam, info.id);
            }
            else
            {
                mover.Warp(nav.Ground(nav.NearestFree(o + At(-0.15f, 0f, -4.05f))), Yaw - 4f);
                Vector3 beside = nav.Ground(nav.NearestFree(o + At(0.48f, 0f, -3.85f)));
                mongi.Warp(beside, Yaw - 8f);
                mongi.PhotoSpot = beside;
                mongi.PhotoLook = o + At(0f, 0f, 0f);
                rig.Film(o + At(0f, 0.88f, -1.09f), Yaw, 9f, 7.5f, 0f, false, 62f);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return curtain.Fade(0f, 0.9f);
            AudioManager.Play(SfxId.Success);
            StartCoroutine(Glitter(last));
            yield return new WaitForSecondsRealtime(last ? 1.4f : 1.8f);
            yield return story.Tell(last ? info.story : new[] { step.after }, "좋아요");
            mongi.PhotoSpot = null;
            if (last) FilmTable(true); else rig.EndFilm();
            story.End();
            building = false;
            if (last) ui.Say("몽이네 찻집이 문을 열었어요.\n창구를 누르면 차를 끓일 수 있어요.");
        }

        private IEnumerator Glitter(bool last)
        {
            for (int i = 0; i < (Accessibility.ReduceMotion ? 3 : 9); i++)
            {
                Vector2 r = Random.insideUnitCircle;
                Vector3 p = last ? At(-0.6f + r.x * 0.9f, 1.1f, -1.7f + r.y * 0.6f) : At(r.x * 1.3f, 0.6f, r.y * 0.9f);
                fx.Sparkle(transform.position + p, 7, new Color(1f, 0.92f, 0.55f, 1f));
                yield return new WaitForSecondsRealtime(0.14f);
            }
        }

        // ---------- 김 ----------

        private ParticleSystem MakeSteam()
        {
            GameObject go = new GameObject("Steam");
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f));
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(fade);
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = steamMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        private void Steam()
        {
            if (Stage < 3) return;
            float dt = Time.deltaTime * (Accessibility.ReduceMotion ? 0.4f : 1f);
            chimney -= dt;
            cup -= dt;
            if (chimney <= 0f)
            {
                chimney = 0.42f;
                Puff(At(-0.72f, 2.74f, 0.42f), 0.05f, new Vector2(0.22f, 0.34f), 0.30f, 3.4f, 0.30f);
            }
            if (cup <= 0f && served.gameObject.activeSelf)
            {
                cup = 0.22f;
                Puff(At(-0.70f, Floor + 0.60f, -1.86f), 0.02f, new Vector2(0.03f, 0.06f), 0.10f, 1.6f, 0.34f);
            }
        }

        private void Puff(Vector3 at, float spread, Vector2 size, float up, float life, float alpha)
        {
            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
            p.position = transform.position + at + Random.insideUnitSphere * spread;
            p.velocity = new Vector3(Random.Range(-0.3f, 0.3f) * up, up * Random.Range(0.8f, 1.2f), Random.Range(-0.3f, 0.3f) * up);
            p.startSize = Random.Range(size.x, size.y);
            p.startLifetime = life * Random.Range(0.8f, 1.1f);
            p.startColor = new Color(1f, 1f, 1f, alpha * Mathf.Lerp(1f, 0.45f, DayLight.Night));
            steam.Emit(p, 1);
        }

        // ---------- 시험 ----------

        /// <summary>시험용: 저장은 그대로 두고 단계의 모습만 봐요. -1이면 원래대로</summary>
        public void Preview(int stage)
        {
            preview = stage;
            Show();
        }
    }
}
