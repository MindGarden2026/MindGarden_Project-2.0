using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    public enum PartyKind { None, Three, Birthday }

    // 초원의 잔칫상
    //  - 초원 잔치: 큰 꿈 셋을 이룬 뒤 한 번. 만난 손님들이 모이고, 몽이의 꿈 그림이 걸려요.
    //  - 생일 파티: 적어 둔 생일에 (늦으면 30일까지). 큰 꿈이나 손님과 상관없이 열리고, 함께 지내는 반려동물도 와요.
    //  - 상은 마칠 때까지 그대로 기다리고, 마친 날까지만 놓여 있어요. 보상은 없어요.
    //  - 창과 단추는 PartyUI가 그려요.
    // ※ 이야기 글은 AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요
    public class MeadowParty : MonoBehaviour
    {
        // 상의 자리. 모델과 함께 정했어요. u는 오른쪽, v는 안쪽, h는 높이 (미터)
        public const float Yaw = 42f;
        private const float X = -2.9f, Y = 0.1542f, Z = -7.3f, Cos = 0.743145f, Sin = 0.669131f, Stool = 0.50f;

        public static Vector3 At(float u, float h, float v) { return new Vector3(X + u * Cos + v * Sin, Y + h, Z - u * Sin + v * Cos); }
        public static Vector2 Local(float x, float z) { return new Vector2((x - X) * Cos - (z - Z) * Sin, (x - X) * Sin + (z - Z) * Cos); }

        public const string StoryTitle = "꿈 셋을 이룬 날", PhotoId = "party";
        public static readonly string[] Story =
        {
            "\"연못도, 찻집도, 온실도\n다 우리가 했어요.\n아주 천천히요.\"",
            "\"정원지기님 꿈이었는데,\n어느새 우리 꿈이\n됐네요.\"",
            "\"수첩에 아직\n빈 장이 많아요.\n천천히 채워 가요, 우리.\"",
        };
        private static readonly string[] Wish =
        {
            "\"촛불이 꺼질 때,\n바람이 살짝\n웃은 것 같아요.\"",
            "\"소원은 말 안 해도 돼요.\n저도 똑같은 걸\n빌었을지도 몰라요.\"",
            "\"내년 이날에도\n여기서 기다릴게요.\n생일 축하해요.\"",
        };

        [SerializeField] private MeadowNav nav;
        [SerializeField] private MeadowGrass grass;
        [SerializeField] private DreamStory story;
        [SerializeField] private PartyUI ui;
        [SerializeField] private HomeUI curtain;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private GardenGuests guests;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private GardenFx fx;
        [Tooltip("상, 꿈 그림 줄, 글자 깃발과 풍선, 촛불")]
        [SerializeField] private GameObject[] parts = new GameObject[0];
        [Tooltip("꽃잎 머티리얼 (MG_Weather_petal)")]
        [SerializeField] private Material petalMaterial;

        // 손님마다 앉는 그루터기 (GardenGuests.Book 순서: 고슴도치, 다람쥐, 파랑새, 개구리, 여우)
        private static readonly Vector2[] Stools = { new Vector2(-0.90f, 0.66f), new Vector2(-0.50f, 0.70f), new Vector2(1.10f, 0.50f), new Vector2(0.80f, 0.68f), new Vector2(0.43f, 0.72f) };
        private static readonly Vector2[] PetSpots = { new Vector2(-0.02f, -1.28f), new Vector2(0.56f, -1.10f), new Vector2(1.06f, -0.94f) };

        private readonly List<Pet> here = new List<Pet>();
        private readonly List<Pet> away = new List<Pet>();      // 잠깐 자리를 비운 진짜 반려동물
        private ParticleSystem petals;
        private PartyKind preview;

        public static MeadowParty Instance { get; private set; }
        public static readonly List<Vector4> Lamps = new List<Vector4>(), Halos = new List<Vector4>();
        /// <summary>화면을 가리고 자리를 옮기는 중인지</summary>
        public static bool Busy { get; private set; }
        /// <summary>잔치를 하는 중인지</summary>
        public static bool On { get; private set; }
        /// <summary>정원에서 초대를 받아 초원으로 가는 중인지</summary>
        public static bool Expected { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Busy = On = Expected = false;
            Lamps.Clear();
            Halos.Clear();
        }

        // ---------- 무슨 잔치인지 ----------

        private const string LastKey = "party_last";
        private static string Today { get { return DateTime.Now.ToString("yyyy-MM-dd"); } }

        /// <summary>큰 꿈 셋을 이뤘는데 아직 잔치를 안 했는지. 생일 파티를 한 날에는 다음 날로 미뤄요</summary>
        public static bool ThreeDue
        {
            get
            {
                if (!string.IsNullOrEmpty(ProgressStore.Data.partyDay)) return false;
                if (Birthday.PartyDue > 0 || PlayerPrefs.GetString(LastKey, "") == Today + "|" + PartyKind.Birthday) return false;
                foreach (string id in new[] { DreamBook.Pond, DreamBook.Tea, DreamBook.Green }) if (!MongiDreams.Done(DreamBook.Find(id))) return false;
                return true;
            }
        }

        /// <summary>지금 열 수 있는 잔치</summary>
        public static PartyKind Due { get { return Birthday.PartyDue > 0 ? PartyKind.Birthday : ThreeDue ? PartyKind.Three : PartyKind.None; } }

        private PartyKind Shown
        {
            get
            {
                if (preview != PartyKind.None) return preview;
                if (On) return now;
                if (Due != PartyKind.None) return Due;
                string last = PlayerPrefs.GetString(LastKey, "");       // 마친 날에는 상을 치우지 않아요
                return last == Today + "|" + PartyKind.Birthday ? PartyKind.Birthday : last == Today + "|" + PartyKind.Three ? PartyKind.Three : PartyKind.None;
            }
        }

        private PartyKind now;
        private int year;
        private bool lit, done;

        // ---------- 상 차리기 ----------

        private void Awake() { petals = MakePetals(); }

        private void OnEnable()
        {
            Instance = this;
            MongiDreams.Changed += Show;
            Show();
        }

        private void OnDisable()
        {
            MongiDreams.Changed -= Show;
            SendHome();
            Busy = On = false;
            Lamps.Clear();
            Halos.Clear();
            if (ui != null) { ui.Hide(); ui.ShowNear(PartyKind.None); }
            if (Instance == this) Instance = null;
        }

        /// <summary>지금 상황에 맞게 상을 놓거나 치워요</summary>
        public void Show()
        {
            PartyKind k = Shown;
            bool birth = k == PartyKind.Birthday;
            parts[0].SetActive(k != PartyKind.None);
            parts[1].SetActive(k == PartyKind.Three);
            parts[2].SetActive(birth);
            parts[3].SetActive(birth && (On ? lit : preview != PartyKind.None || Due == PartyKind.Birthday));
            if (nav.SetParty(k == PartyKind.None ? 0 : birth ? 2 : 1)) grass.Replant(mover.transform.position);
            Lamps.Clear();
            Halos.Clear();
            if (k == PartyKind.None) return;
            Lamps.Add(Light(At(0f, 1.7f, -0.3f), 3.6f));
            Lamps.Add(Light(At(0f, 1.1f, 0.1f), 2.2f));
            for (int s = -1; s <= 1; s += 2)
            {
                Bulbs(new Vector3(s * 1.75f, 1.95f, -1.35f), new Vector3(s * 1.55f, 1.95f, 1.25f), 0.20f, 7);
                Bulbs(new Vector3(s * -1.75f, 1.95f, -1.35f), new Vector3(s * 1.55f, 1.95f, 1.25f), 0.30f, 9);
            }
            if (parts[3].activeSelf) Halos.Add(Light(At(0f, 0.88f, 0.06f), 0.5f));
        }

        private void Bulbs(Vector3 a, Vector3 b, float sag, int n)
        {
            for (int i = 0; i < n; i += 2)
            {
                float t = (i + 0.5f) / n;
                Vector3 p = Vector3.Lerp(a, b, t);
                Halos.Add(Light(At(p.x, p.y - sag * Mathf.Sin(Mathf.PI * t) - 0.055f, p.z), 0.42f));
            }
        }

        private Vector4 Light(Vector3 p, float range)
        {
            p += transform.position;
            return new Vector4(p.x, p.y, p.z, range);
        }

        private void Update()
        {
            Vector3 me = mover.transform.position - transform.position;
            Vector2 at = Local(me.x, me.z);
            bool near = at.x > -2.8f && at.x < 2.8f && at.y > -3.6f && at.y < 2.2f;
            bool free = !On && !Busy && preview == PartyKind.None && !DreamStory.Running && !WalkRest.Resting && !MeadowController.Instance.IsMoving;
            ui.ShowNear(near && free ? Due : PartyKind.None);
        }

        public bool OnTap(Ray ray)
        {
            if (On || Busy || preview != PartyKind.None || Due == PartyKind.None) return false;
            Quaternion back = Quaternion.Euler(0f, -Yaw, 0f);
            Vector3 o = transform.position + At(0f, 0f, 0f);
            float d;
            if (!new Bounds(new Vector3(0f, 0.5f, 0.1f), new Vector3(2.4f, 1.1f, 1.4f)).IntersectRay(new Ray(back * (ray.origin - o), back * ray.direction), out d) || d > 30f) return false;
            mover.WalkTo(transform.position + At(-0.2f, 0f, -1.6f), o, Begin);
            return true;
        }

        // ---------- 잔치 시작 ----------

        /// <summary>초원에 있을 때 잔치를 열어요</summary>
        public void Begin()
        {
            if (On || Busy || Due == PartyKind.None || !MeadowController.Active || MeadowController.Instance.IsMoving || DreamStory.Running) return;
            StartCoroutine(Open());
        }

        private IEnumerator Open()
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.4f);
            yield return SetUp();
            yield return curtain.Fade(0f, 0.7f);
            mover.InputLocked = false;
        }

        /// <summary>화면이 가려진 동안 모두 자리에 앉아요 (정원에서 바로 올 때는 MeadowController가 불러요)</summary>
        public IEnumerator SetUp()
        {
            Expected = false;
            now = Due;
            if (now == PartyKind.None) { Busy = false; yield break; }
            year = Birthday.PartyDue;
            Busy = On = true;
            lit = now == PartyKind.Birthday;
            done = false;
            if (WalkRest.Resting && WalkRest.Current != null) WalkRest.Current.Rise();
            Show();
            Invite();
            Gather();
            Wide(false);
            ui.Open(now, false);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return MongiDreams.Snap(cam, now == PartyKind.Birthday ? Birthday.PhotoId(year) : PhotoId);
            AudioManager.Play(SfxId.Success);
            Busy = false;
        }

        private void Invite()
        {
            SendHome();
            Vector3 o = transform.position;
            List<PetDefinition> met = guests.Met();
            for (int i = 0; i < GardenGuests.Book.Length && i < Stools.Length; i++)
            {
                PetDefinition def = met.Find(d => d.id == GardenGuests.Book[i].id);
                if (def != null) Seat(pets.Host(def), o + At(Stools[i].x, Stool, Stools[i].y), Yaw + 180f + Stools[i].x * 22f);
            }
            if (now != PartyKind.Birthday) { pets.RestSpot = nav.Ground(o + At(0f, 0f, -1.35f)); return; }
            int n = 0;
            foreach (Pet p in pets.Pets)
            {
                if (p.gameObject.activeSelf)
                {
                    away.Add(p);
                    p.gameObject.SetActive(false);
                }
                if (n >= PetSpots.Length) continue;
                Seat(pets.Copy(p.Entry), nav.Ground(o + At(PetSpots[n].x, 0f, PetSpots[n].y)), Yaw - PetSpots[n].x * 20f);
                n++;
            }
        }

        private void Seat(Pet p, Vector3 at, float yaw)
        {
            if (p == null) return;
            p.Hold(at, yaw);
            here.Add(p);
        }

        private void SendHome()
        {
            foreach (Pet p in here) if (p != null) { p.gameObject.SetActive(false); Destroy(p.gameObject); }
            here.Clear();
            foreach (Pet p in away)
            {
                if (p == null) continue;
                p.gameObject.SetActive(true);
                p.Stroll(true, nav.Ground(nav.NearestFree(transform.position + At(0.7f, 0f, -2.2f))), Yaw);
            }
            away.Clear();
            if (pets != null) pets.RestSpot = null;
        }

        // 나와 몽이의 자리
        private void Gather()
        {
            Vector3 o = transform.position;
            mongi.PhotoSpot = null;
            if (now == PartyKind.Birthday) mover.Warp(nav.Ground(o + At(-0.62f, 0f, -0.98f)), Yaw + 20f);
            else mover.Warp(nav.Ground(o + At(-0.78f, 0f, -0.98f)), Yaw + 28f);
            MongiOnStool();
        }

        // 몽이는 상 가운데의 그루터기에 있어요. 상 앞에 서면 이야기 종이에 가려져요
        private void MongiOnStool()
        {
            Vector3 stool = transform.position + At(0f, Stool, 0.74f);
            mongi.Warp(stool, Yaw + 180f);
            mongi.SitAt(stool, Yaw + 180f, false);
        }

        private void Wide(bool gently) { rig.Film(transform.position + At(0f, 0.855f, -0.032f), Yaw, 14f, 4.5f, 0f, gently, 62f); }

        // ---------- 촛불과 이야기 ----------

        /// <summary>생일: 케이크 앞으로 가요</summary>
        public void ToCake() { if (On && !Busy && lit && now == PartyKind.Birthday) StartCoroutine(Cake()); }

        private IEnumerator Cake()
        {
            Busy = true;
            yield return curtain.Fade(1f, 0.3f);
            mover.Warp(nav.Ground(transform.position + At(0f, 0f, -2.8f)), Yaw);
            rig.Film(transform.position + At(0f, 0.555f, -0.009f), Yaw, 20f, 1.8f, 0f, false, 52f);
            ui.Candle();
            yield return curtain.Fade(0f, 0.5f);
            Busy = false;
        }

        /// <summary>후 - : 촛불이 꺼지고 꽃잎이 날려요</summary>
        public void Blow() { if (On && !Busy && lit) StartCoroutine(Blown()); }

        private IEnumerator Blown()
        {
            Busy = true;
            lit = false;
            Show();
            Petals(Accessibility.ReduceMotion ? 20 : 90);
            fx.Sparkle(transform.position + At(0f, 0.95f, 0.06f), 14, new Color(1f, 0.90f, 0.55f, 1f));
            AudioManager.Play(SfxId.Success);
            foreach (Pet p in here) if (p != null) pets.Greet(p);
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Talk(Wish);
        }

        /// <summary>초원 잔치: 상 너머의 몽이를 가까이 보며 이야기를 들어요</summary>
        public void ToStory() { if (On && !Busy && now == PartyKind.Three) StartCoroutine(Tale()); }

        private IEnumerator Tale()
        {
            Busy = true;
            yield return curtain.Fade(1f, 0.3f);
            Vector3 o = transform.position;
            mover.Warp(nav.Ground(o + At(0f, 0f, -3.0f)), Yaw);
            rig.Film(o + At(0f, 0.632f, -0.535f), Yaw, 17f, 1.9f, 0f, false, 58f);
            ui.Hide();
            yield return curtain.Fade(0f, 0.5f);
            yield return Talk(Story);
        }

        private IEnumerator Talk(string[] pages)
        {
            ui.Hide();
            story.Begin();
            yield return story.Tell(pages, "좋아요");
            Finish();
            yield return curtain.Fade(1f, 0.3f);
            story.End();
            Gather();
            Wide(false);
            ui.Open(now, true);
            yield return curtain.Fade(0f, 0.5f);
            Busy = false;
        }

        private void Finish()
        {
            if (done) return;
            done = true;
            PlayerPrefs.SetString(LastKey, Today + "|" + now);
            if (now == PartyKind.Birthday) { Birthday.EndParty(year); PlayerPrefs.Save(); return; }
            ProgressStore.Data.partyDay = Today;
            PlayerPrefs.Save();
            ProgressStore.Save();
        }

        // ---------- 함께 놀기 ----------

        /// <summary>모두 차를 한 모금 마셔요</summary>
        public void Sip()
        {
            if (!On || Busy) return;
            AudioManager.Play(SfxId.Water);
            foreach (Pet p in here) if (p != null) pets.Greet(p);
            fx.Sparkle(transform.position + At(0f, 0.75f, 0f), 10, new Color(1f, 0.92f, 0.62f, 1f));
        }

        /// <summary>기념사진을 다시 찍어요</summary>
        public void Shoot() { if (On && !Busy) StartCoroutine(Again()); }

        private IEnumerator Again()
        {
            Busy = true;
            AudioManager.Play(SfxId.Shutter);
            yield return curtain.Fade(1f, 0.12f);
            byte[] jpg = null;
            bool kept = false;
            yield return MongiDreams.Snap(cam, now == PartyKind.Birthday ? Birthday.PhotoId(year) : PhotoId, 2, (j, k) => { jpg = j; kept = k; });
            ui.ShowShot(jpg, kept);
            yield return curtain.Fade(0f, 0.35f);
            Busy = false;
        }

        /// <summary>잔치에서 일어나요. 촛불이나 이야기를 안 봤으면 상은 그대로 기다려요</summary>
        public void Leave() { if (On && !Busy) StartCoroutine(Close()); }

        private IEnumerator Close()
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.3f);
            SendHome();
            mongi.PhotoSpot = null;
            On = false;
            now = PartyKind.None;
            Vector3 o = transform.position;
            mover.Warp(nav.Ground(nav.NearestFree(o + At(-0.2f, 0f, -2.0f))), Yaw);
            mongi.Warp(nav.Ground(nav.NearestFree(o + At(0.45f, 0f, -2.3f))), Yaw);
            rig.EndFilm();
            ui.Close();
            Show();
            yield return curtain.Fade(0f, 0.5f);
            mover.InputLocked = false;
            Busy = false;
        }

        // ---------- 꽃잎 ----------

        private ParticleSystem MakePetals()
        {
            GameObject go = new GameObject("PartyPetals");
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.03f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(fade);
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = petalMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        private static readonly Color[] Colors = { new Color(1f, 0.70f, 0.77f), new Color(1f, 0.84f, 0.55f), new Color(1f, 0.98f, 0.94f), new Color(0.75f, 0.89f, 0.81f) };

        private void Petals(int count)
        {
            for (int i = 0; i < count; i++)
            {
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
                p.position = transform.position + At(UnityEngine.Random.Range(-1.1f, 1.1f), UnityEngine.Random.Range(1.1f, 2.1f), UnityEngine.Random.Range(-0.6f, 1.1f));
                p.velocity = new Vector3(UnityEngine.Random.Range(-0.12f, 0.12f), UnityEngine.Random.Range(-0.32f, -0.12f), UnityEngine.Random.Range(-0.12f, 0.12f));
                p.startSize = UnityEngine.Random.Range(0.04f, 0.075f);
                p.startLifetime = UnityEngine.Random.Range(3.5f, 6.5f);
                p.rotation = UnityEngine.Random.Range(0f, 360f);
                p.startColor = Colors[i % Colors.Length];
                petals.Emit(p, 1);
            }
        }

        // ---------- 시험 ----------

        /// <summary>시험용: 저장은 그대로 두고 상의 모습만 봐요. None이면 원래대로</summary>
        public void Preview(PartyKind k)
        {
            if (On) return;
            preview = k;
            Show();
        }

        /// <summary>시험용: 잔치를 마친 기록을 지워요</summary>
        public static void Forget()
        {
            ProgressStore.Data.partyDay = "";
            PlayerPrefs.DeleteKey(LastKey);
            PlayerPrefs.DeleteKey("party_invited");
            if (System.IO.File.Exists(MongiDreams.PhotoPath(PhotoId))) System.IO.File.Delete(MongiDreams.PhotoPath(PhotoId));
        }
    }
}
