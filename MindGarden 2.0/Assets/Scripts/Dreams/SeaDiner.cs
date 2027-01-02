using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MindGarden
{
    /// <summary>오늘 식당에 온 손님 하나</summary>
    public class DinerGuest
    {
        public PetDefinition kind;
        public DinerWish wish;
    }

    // 바닷가의 몽이네 식당 (몽이의 다섯 번째 꿈)
    //  - 0 뒤집힌 헌 배와 팻말 → 1 화덕과 터 → 2 뼈대와 마루 → 3 식당. 단계마다 모델을 켜고 꺼요.
    //  - 다 지으면 부엌에서 요리하고(DinerUI), 마루의 긴 식탁에 앉아 바다를 보며 함께 먹어요 (WalkRest).
    //  - 손님은 하루에 셋까지, 정원에서 만난 적 있는 손님만 와요. 받지 않아도 괜찮고, 기다리다 가 버리지 않아요.
    public class SeaDiner : MonoBehaviour
    {
        // 식당의 자리. 모델과 함께 정했어요. u는 오른쪽, v는 바다 쪽, h는 바닥에서의 높이 (미터)
        public const float Yaw = -24f, Floor = 0.16f;
        private const float X = -6.6f, Y = -0.8766f, Z = 23.6f, Cos = 0.913545f, Sin = -0.406737f;
        public const int Most = 3, Thanks = 5;      // 하루 손님 수, 고맙다며 주는 햇살

        /// <summary>식당에서 본 자리를 초원에서 본 자리로</summary>
        public static Vector3 At(float u, float h, float v) { return new Vector3(X + u * Cos + v * Sin, Y + h, Z - u * Sin + v * Cos); }

        /// <summary>초원에서 본 자리를 식당에서 본 자리로 (x = u, y = v)</summary>
        public static Vector2 Local(float x, float z) { return new Vector2((x - X) * Cos - (z - Z) * Sin, (x - X) * Sin + (z - Z) * Cos); }

        [SerializeField] private MeadowNav nav;
        [SerializeField] private WalkRest rest;
        [SerializeField] private DreamStory story;
        [SerializeField] private DreamUI book;
        [SerializeField] private DinerUI kitchen;
        [SerializeField] private HomeUI curtain;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private GardenGuests guests;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private GardenFx fx;
        [SerializeField] private WalkUI ui;
        [SerializeField] private Sprite mongiSprite;
        [Tooltip("헌 배와 팻말, 1단계, 마루, 2단계, 완성")]
        [SerializeField] private GameObject[] parts = new GameObject[0];
        [Tooltip("요리 모델이 들어 있는 통 (MG_Meal.fbx). Meal_1~16과 Sides(밥그릇)가 있어요")]
        [SerializeField] private Transform dishes;
        [Tooltip("김이 되는 부드러운 동그라미 머티리얼 (MindGarden/Glow)")]
        [SerializeField] private Material steamMaterial;

        private bool building;
        private int preview = -1;
        private Transform plate, sides;
        private bool hot;
        private Pet guest;
        private ParticleSystem steam;
        private float chimney, cup;

        public static SeaDiner Instance { get; private set; }
        public static readonly List<Vector4> Lamps = new List<Vector4>(), Halos = new List<Vector4>();
        /// <summary>화면을 가리고 자리를 옮기는 중인지</summary>
        public static bool Busy { get; private set; }
        /// <summary>다 지어서 앉을 수 있는지</summary>
        public static bool Open { get { return Instance != null && Instance.Stage >= 3; } }
        private static bool Seated { get { return WalkRest.Resting && WalkRest.Current != null && WalkRest.Current.At == WalkRest.Place.Diner; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Busy = false;
            Lamps.Clear();
            Halos.Clear();
        }

        public int Stage { get { return preview >= 0 ? preview : Mathf.Clamp(MongiDreams.Of(DreamBook.Diner).stage, 0, 3); } }

        private void Awake()
        {
            steam = MakeSteam();
            sides = dishes.Find("Sides");
            foreach (Transform t in dishes) t.gameObject.SetActive(false);
            dishes.gameObject.SetActive(true);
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
            if (book != null) book.ShowNear(DreamBook.Diner, false);
            if (kitchen != null) kitchen.ShowNear(false);
            if (Instance == this) Instance = null;
        }

        private void Show()
        {
            int s = Stage;
            bool known = MongiDreams.Found || preview >= 0;
            parts[0].SetActive(s == 0 && known);
            parts[1].SetActive(s == 1);
            parts[2].SetActive(s >= 2);
            parts[3].SetActive(s == 2);
            parts[4].SetActive(s >= 3);
            nav.SetDiner(s == 0 && !known ? -1 : s);
            Lamps.Clear();
            Halos.Clear();
            if (s < 3) return;
            Vector3 o = transform.position;
            Lamps.Add(Light(o + At(0.3f, 1.35f, -0.1f), 3.2f));         // 부엌
            Lamps.Add(Light(o + At(-0.92f, 0.62f, -0.1f), 2.2f));       // 화덕
            Lamps.Add(Light(o + At(3.3f, 1.5f, 0.1f), 3.8f));           // 마루
            Halos.Add(Light(o + At(-0.92f, 0.62f, 0.02f), 1.0f));
            for (int i = 0; i < 6; i++)
            {
                float t = (i + 0.5f) / 6f, sag = 0.2f * Mathf.Sin(Mathf.PI * t);
                Halos.Add(Light(o + At(Mathf.Lerp(1.60f, 4.38f, t), Mathf.Lerp(1.61f, 1.71f, t) - sag, Mathf.Lerp(-0.98f, -1.28f, t)), 0.40f));
                Halos.Add(Light(o + At(4.38f, 1.70f - sag, Mathf.Lerp(-1.28f, 1.28f, t)), 0.40f));
                Halos.Add(Light(o + At(Mathf.Lerp(1.55f, 4.38f, t), Mathf.Lerp(1.61f, 1.71f, t) - sag, Mathf.Lerp(0.95f, 1.28f, t)), 0.40f));
            }
        }

        private static Vector4 Light(Vector3 p, float range) { return new Vector4(p.x, p.y, p.z, range); }

        private void Update()
        {
            Vector3 me = mover.transform.position - transform.position;
            Vector2 at = Local(me.x, me.z);
            bool free = !building && !Busy && !DreamStory.Running && !WalkRest.Resting && !MeadowController.Instance.IsMoving;
            bool near = at.x > -3f && at.x < 5.4f && at.y > -4.2f && at.y < 1.8f;
            book.ShowNear(DreamBook.Diner, free && near && MongiDreams.Found && preview < 0 && Stage < 3);
            kitchen.ShowNear(free && near && Stage >= 3);
            if (plate != null && !Seated && !Busy && !DreamStory.Running) Clear();
            Steam();
        }

        // ---------- 누르기 ----------

        public bool OnTap(Ray ray)
        {
            if (building || Busy || (!MongiDreams.Found && preview < 0)) return false;
            int s = Stage;
            Quaternion back = Quaternion.Euler(0f, -Yaw, 0f);
            Vector3 o = transform.position + At(0f, 0f, 0f);
            Ray inside = new Ray(back * (ray.origin - o), back * ray.direction);
            Bounds b = s == 0 ? new Bounds(new Vector3(0.5f, 0.3f, -0.2f), new Vector3(3.2f, 1.1f, 2.6f))
                : s < 3 ? new Bounds(new Vector3(1.3f, 0.6f, 0f), new Vector3(6.2f, 1.5f, 2.8f))
                : new Bounds(new Vector3(0f, 1.2f, -0.1f), new Vector3(3.3f, 2.7f, 2.6f));
            float d;
            if (!b.IntersectRay(inside, out d) || d > 30f) return false;
            mover.WalkTo(transform.position + At(s >= 3 ? 0.3f : 0.6f, 0f, s >= 3 ? -2.1f : -2.5f), o, () => { if (s >= 3) GoIn(); else if (preview < 0) book.OpenDream(DreamBook.Diner); });
            return true;
        }

        // ---------- 오늘의 손님 ----------

        private static string Today { get { return DateTime.Now.ToString("yyyy-MM-dd"); } }

        /// <summary>오늘 아직 식사하지 않은 손님들. 날마다 바뀌고, 그날 안에는 그대로예요</summary>
        public List<DinerGuest> GuestsToday()
        {
            ProgressData d = ProgressStore.Data;
            if (d.dinerDay != Today)
            {
                d.dinerDay = Today;
                d.dinerServed = new List<string>();
            }
            List<PetDefinition> met = guests.Met();
            List<DinerGuest> list = new List<DinerGuest>();
            int day = (int)(DateTime.Now.Date - new DateTime(2026, 1, 1)).TotalDays;
            int left = Most - d.dinerServed.Count;      // 그 사이 새 손님을 만나 차례가 바뀌어도 하루 셋을 넘지 않아요
            for (int i = 0; i < Mathf.Min(Most, met.Count) && list.Count < left; i++)
            {
                PetDefinition k = met[(day + i) % met.Count];
                if (d.dinerServed.Contains(k.id)) continue;
                list.Add(new DinerGuest { kind = k, wish = DinerBook.Wishes[(day * 4 + i * 2 + i * i) % DinerBook.Wishes.Length] });
            }
            return list;
        }

        // ---------- 부엌 ----------

        /// <summary>부엌에 들어가요</summary>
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
            mover.Warp(o + At(0.30f, Floor, -0.42f), Yaw + 180f);
            Vector3 spot = o + At(-0.36f, Floor + 0.30f, -0.50f);
            mongi.Warp(spot, Yaw + 172f);
            mongi.SitAt(spot, Yaw + 172f, false);
            See(new Vector3(-0.08f, 1.62f, -3.9f), 1f, 20f, 46f, false);
            kitchen.Open();
            yield return null;
            yield return curtain.Fade(0f, 0.35f);
            mover.InputLocked = false;
            Busy = false;
        }

        // eye에서 바라봐요 (식당에서 본 자리와 방향)
        private void See(Vector3 eye, float yaw, float down, float view, bool gently)
        {
            Vector3 look = eye + Quaternion.Euler(down, yaw, 0f) * Vector3.forward * 4f;
            rig.Film(transform.position + At(look.x, look.y, look.z), Yaw + yaw, down, 4f, 0f, gently, view, -2f);
        }

        public void GoOut() { if (!Busy) StartCoroutine(Exit()); }

        private IEnumerator Exit()
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.25f);
            OutOfKitchen();
            rig.EndFilm();
            rig.WalkNow(Yaw);
            kitchen.Done();
            yield return null;
            yield return curtain.Fade(0f, 0.35f);
            mover.InputLocked = false;
            Busy = false;
        }

        private void OutOfKitchen()
        {
            Vector3 o = transform.position;
            mover.Warp(nav.Ground(nav.NearestFree(o + At(0.3f, 0f, -2.1f))), Yaw);
            mongi.LeaveSeat(nav.Ground(nav.NearestFree(o + At(-0.3f, 0f, -2.6f))));
            mongi.Warp(nav.Ground(nav.NearestFree(o + At(-0.3f, 0f, -2.6f))), Yaw);
        }

        // ---------- 함께 먹기 ----------

        /// <summary>요리를 내고 식탁에 나란히 앉아요. who가 null이면 몽이와 둘이 먹어요</summary>
        public void Serve(MealSave meal, DinerGuest who)
        {
            if (Busy || meal == null || string.IsNullOrEmpty(meal.fish)) return;
            ProgressData d = ProgressStore.Data;
            d.meal = new MealSave();
            if (who != null && !d.dinerServed.Contains(who.kind.id))
            {
                d.dinerServed.Add(who.kind.id);
                Sunshine.Add(Thanks);
            }
            else if (who != null) who = null;
            ProgressStore.Save();
            StartCoroutine(Table(meal, who));
        }

        private IEnumerator Table(MealSave meal, DinerGuest who)
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.3f);
            kitchen.Done();
            OutOfKitchen();
            rest.SitNow(WalkRest.Place.Diner);
            rig.EndFilm();
            FilmTable(false);
            Put(meal);
            if (who != null)
            {
                guest = pets.Host(who.kind);
                if (guest != null) guest.Hold(transform.position + At(3.72f, Floor + 0.29f, 1.05f), Yaw + 184f);
            }
            yield return new WaitForSecondsRealtime(0.9f);      // 가려진 동안 자리에 앉아요
            yield return curtain.Fade(0f, 0.6f);
            mover.InputLocked = false;
            Busy = false;
            yield return new WaitForSecondsRealtime(0.5f);
            if (who != null)
            {
                if (guest != null) pets.Greet(guest);
                AudioManager.Play(SfxId.Sunshine, 0.4f);
                book.ShowNote(who.kind.IconOf(0), KoreanJosa.Fill("{name:이가}", who.kind.displayName) + DinerBook.Ate((Cook)meal.how), DinerBook.GuestLine(who.wish, meal) + "  햇살 +" + Thanks, 8f);
                yield break;
            }
            AudioManager.Play(SfxId.MongiHop);
            fx.Sparkle(mongi.Body.center + Vector3.up * 0.2f, 8, new Color(1f, 0.90f, 0.55f, 1f));
            book.ShowNote(mongiSprite, "몽이가" + DinerBook.Ate((Cook)meal.how), DinerBook.MongiLine, 7f);
        }

        /// <summary>식탁과 바다를 바라봐요 (WalkRest가 앉아 있는 동안 불러요)</summary>
        public void FilmTable(bool gently) { See(new Vector3(4.15f, 1.55f, -2.0f), -17f, 13f, 58f, gently); }

        private void Put(MealSave meal)
        {
            Clear();
            CatchInfo c = CatchBook.Find(meal.fish);
            MealInfo m = DinerBook.Make(c ?? CatchBook.All[1], meal.veg, (Cook)meal.how);
            plate = dishes.Find("Meal_" + (DinerBook.IndexOf(m) + 1));
            foreach (Transform t in new[] { plate, sides })
            {
                if (t != null) t.gameObject.SetActive(true);
            }
            hot = true;
        }

        private void Clear()
        {
            hot = false;
            if (plate != null) plate.gameObject.SetActive(false);
            if (sides != null) sides.gameObject.SetActive(false);
            plate = null;
            if (guest != null) Destroy(guest.gameObject);
            guest = null;
        }

        // ---------- 한 단계 짓기 ----------

        public void Tend()
        {
            if (building || Busy || DreamStory.Running || !MeadowController.Active || MeadowController.Instance.IsMoving || !MongiDreams.Full(DreamBook.Find(DreamBook.Diner))) return;
            StartCoroutine(Build());
        }

        private IEnumerator Build()
        {
            DreamInfo info = DreamBook.Find(DreamBook.Diner);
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
                rest.SitNow(WalkRest.Place.Diner);
                Put(new MealSave { fish = "mackerel", veg = "radish", how = (int)Cook.Boil });
                rig.EndFilm();
                FilmTable(false);
                yield return new WaitForSecondsRealtime(1.3f);      // 가려진 동안 자리에 앉아요
                yield return MongiDreams.Snap(cam, info.id);
            }
            else
            {
                mover.Warp(nav.Ground(nav.NearestFree(o + At(1.6f, 0f, -2.9f))), Yaw - 6f);
                Vector3 beside = nav.Ground(nav.NearestFree(o + At(2.3f, 0f, -2.75f)));
                mongi.Warp(beside, Yaw - 14f);
                mongi.PhotoSpot = beside;
                mongi.PhotoLook = o + At(1f, 0f, 0f);
                See(new Vector3(4.9f, 2.9f, -9.6f), -20.5f, 9f, 60f, false);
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
            if (last) ui.Say("몽이네 식당이 문을 열었어요.\n부엌을 누르면 요리를 할 수 있어요.");
        }

        private IEnumerator Glitter(bool last)
        {
            for (int i = 0; i < (Accessibility.ReduceMotion ? 3 : 9); i++)
            {
                Vector2 r = Random.insideUnitCircle;
                Vector3 p = last ? At(3.35f + r.x * 0.9f, 1.1f, 0.7f + r.y * 0.6f) : At(1.3f + r.x * 2.6f, 0.7f, r.y * 1.1f);
                fx.Sparkle(transform.position + p, 7, new Color(1f, 0.92f, 0.55f, 1f));
                yield return new WaitForSecondsRealtime(0.14f);
            }
        }

        // ---------- 김 ----------

        private ParticleSystem MakeSteam()
        {
            GameObject go = new GameObject("DinerSteam");
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.maxParticles = 70;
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
                Puff(At(-0.92f, 3.0f, 0.46f), 0.05f, new Vector2(0.24f, 0.38f), 0.32f, 3.4f, 0.30f);
                if (kitchen.Cooking) Puff(At(-0.98f, 0.98f, -1.05f), 0.08f, new Vector2(0.14f, 0.24f), 0.34f, 1.4f, 0.40f);
            }
            if (cup <= 0f && hot)
            {
                cup = 0.2f;
                Puff(At(3.35f, Floor + 0.58f, 0.55f), 0.05f, new Vector2(0.05f, 0.10f), 0.14f, 1.7f, 0.34f);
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
