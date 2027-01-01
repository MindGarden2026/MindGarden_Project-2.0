using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 초원의 유리 온실 (몽이의 세 번째 꿈)
    //  - 0 빈 풀밭(작은 팻말) → 1 터 → 2 뼈대 → 3 온실. 단계마다 모델을 켜고 꺼요.
    //  - 다 지으면 안에 들어가 꽃 두 송이를 나란히 심어요 (GreenUI). 다음 날 새 색의 씨앗이 맺혀요 (GreenBook).
    public class GreenHouse : MonoBehaviour
    {
        // 온실의 자리. 모델과 함께 정했어요. u는 오른쪽, v는 안쪽, h는 바닥에서의 높이 (미터)
        public const float Yaw = 50f, Floor = 0.06f;
        private const float X = 9f, Y = 0.684f, Z = -1f, Cos = 0.642788f, Sin = 0.766044f;

        /// <summary>온실에서 본 자리를 초원에서 본 자리로</summary>
        public static Vector3 At(float u, float h, float v) { return new Vector3(X + u * Cos + v * Sin, Y + h, Z - u * Sin + v * Cos); }

        /// <summary>초원에서 본 자리를 온실에서 본 자리로 (x = u, y = v)</summary>
        public static Vector2 Local(float x, float z) { return new Vector2((x - X) * Cos - (z - Z) * Sin, (x - X) * Sin + (z - Z) * Cos); }

        [SerializeField] private MeadowNav nav;
        [SerializeField] private MeadowGrass grass;
        [SerializeField] private DreamStory story;
        [SerializeField] private DreamUI book;
        [SerializeField] private GreenUI table;
        [SerializeField] private HomeUI curtain;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private GardenFx fx;
        [SerializeField] private WalkUI ui;
        [Tooltip("팻말, 디딤돌, 1단계, 뼈대, 2단계, 완성, 유리, 화분의 꽃")]
        [SerializeField] private GameObject[] parts = new GameObject[0];

        private bool building;
        private int preview = -1;
        private readonly Transform[] beds = new Transform[3];       // 왼쪽 꽃, 오른쪽 꽃, 가운데 새싹
        private readonly string[] shown = { "", "", "" };
        private float nextLook;

        public static GreenHouse Instance { get; private set; }
        public static readonly List<Vector4> Lamps = new List<Vector4>(), Halos = new List<Vector4>();
        /// <summary>화면을 가리고 자리를 옮기는 중인지</summary>
        public static bool Busy { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Busy = false;
            Lamps.Clear();
            Halos.Clear();
        }

        public int Stage { get { return preview >= 0 ? preview : Mathf.Clamp(MongiDreams.Of(DreamBook.Green).stage, 0, 3); } }

        private void Awake()
        {
            for (int i = 0; i < beds.Length; i++)
            {
                beds[i] = new GameObject("Bed_" + i).transform;
                beds[i].SetParent(transform, false);
                beds[i].localPosition = i < 2 ? At(i == 0 ? -0.25f : 0.25f, 0.485f, 0.55f) : At(0f, 0.485f, 0.45f);
                beds[i].localRotation = Quaternion.Euler(0f, Yaw + 180f, 0f);
            }
        }

        private void OnEnable()
        {
            Instance = this;
            Show();
        }

        private void OnDisable()
        {
            building = Busy = false;
            Lamps.Clear();
            Halos.Clear();
            if (book != null) book.ShowNear(DreamBook.Green, false);
            if (table != null) table.ShowNear(false);
            if (Instance == this) Instance = null;
        }

        private void Show()
        {
            int s = Stage;
            parts[0].SetActive(s == 0 && MongiDreams.Found);
            parts[1].SetActive(s >= 1);
            parts[2].SetActive(s == 1);
            parts[3].SetActive(s >= 2);
            parts[4].SetActive(s == 2);
            for (int i = 5; i < parts.Length; i++) parts[i].SetActive(s >= 3);
            if (nav.SetGreen(s)) grass.Replant(mover.transform.position);
            ShowBeds();
            Lamps.Clear();
            Halos.Clear();
            if (s < 3) return;
            Vector3 o = transform.position;
            Lamps.Add(Light(o + At(0f, 1.5f, -0.2f), 3.2f));
            Lamps.Add(Light(o + At(0f, 1.3f, -1.8f), 2.6f));
            for (int i = 0; i < 8; i++) Halos.Add(Light(o + At(i < 4 ? -0.8f : 0.8f, 1.86f, -0.9375f + 0.625f * (i % 4)), 0.42f));
        }

        private static Vector4 Light(Vector3 p, float range) { return new Vector4(p.x, p.y, p.z, range); }

        private void Update()
        {
            Vector3 me = mover.transform.position - transform.position;
            Vector2 at = Local(me.x, me.z);
            bool free = !building && !Busy && !DreamStory.Running && !WalkRest.Resting && !MeadowController.Instance.IsMoving;
            bool near = at.x > -3f && at.x < 3f && at.y > -4.8f && at.y < 1.9f;
            book.ShowNear(DreamBook.Green, free && near && MongiDreams.Found && preview < 0 && Stage < 3);
            table.ShowNear(free && near && preview < 0 && Stage >= 3);
            if (Stage < 3 || Busy || building || table.Choosing || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 2f;      // 초원에 있는 동안 날짜가 바뀌어도 새싹이 돋아요
            ShowBeds();
        }

        // ---------- 나란히 심은 꽃 ----------

        /// <summary>심어 둔 꽃을 보여 줘요. 씨앗이 맺혔으면 가운데에 새싹도 보여요</summary>
        public void ShowBeds()
        {
            bool on = Stage >= 3 && GreenBook.Planted;
            Put(0, on ? GreenBook.First : "", 3);
            Put(1, on ? GreenBook.Second : "", 3);
            Put(2, on && GreenBook.Ready ? GreenBook.Of(GreenBook.First, GreenBook.Second).id : "", 1);
        }

        /// <summary>고르는 동안 꽃을 먼저 놓아 봐요</summary>
        public void Try(PlantData a, PlantData b)
        {
            Put(0, a != null ? a.id : "", 3);
            Put(1, b != null ? b.id : "", 3);
            Put(2, "", 1);
        }

        private void Put(int i, string id, int stage)
        {
            if (beds[i] == null || shown[i] == id) return;
            shown[i] = id;
            for (int k = beds[i].childCount - 1; k >= 0; k--)
            {
                GameObject old = beds[i].GetChild(k).gameObject;
                old.SetActive(false);
                Destroy(old);
            }
            PlantData p = id.Length > 0 ? GreenBook.Plant(plants.Types, id) : null;
            GameObject model = p != null ? p.GetModel(stage) : null;
            if (model == null) return;
            beds[i].localScale = Vector3.one;
            Renderer[] all = Instantiate(model, beds[i], false).GetComponentsInChildren<Renderer>(true);
            if (all.Length == 0) return;
            Bounds b = all[0].bounds;
            foreach (Renderer r in all) b.Encapsulate(r.bounds);
            float want = i == 2 ? 0.14f : id == "sunflower" ? 0.68f : 0.62f;
            float size = want / Mathf.Max(0.05f, b.max.y - beds[i].position.y);
            if (i == 2) size = Mathf.Min(size, 0.24f / Mathf.Max(0.05f, Mathf.Max(b.size.x, b.size.z)));
            beds[i].localScale = Vector3.one * size;
        }

        /// <summary>꽃을 심거나 씨앗을 받을 때 반짝여요</summary>
        public void Shine() { fx.Sparkle(transform.position + At(0f, 0.75f, 0.45f), 12, new Color(1f, 0.92f, 0.55f, 1f)); }

        // ---------- 누르기 ----------

        public bool OnTap(Ray ray)
        {
            if (building || Busy || !MongiDreams.Found || preview >= 0) return false;
            int s = Stage;
            Quaternion back = Quaternion.Euler(0f, -Yaw, 0f);
            Vector3 o = transform.position + At(0f, 0f, 0f);
            Ray inside = new Ray(back * (ray.origin - o), back * ray.direction);
            Bounds b = s == 0 ? new Bounds(new Vector3(0f, 0.35f, -1.9f), new Vector3(0.9f, 1.1f, 0.6f))
                : s < 3 ? new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(3.2f, 1.6f, 2.8f))
                : new Bounds(new Vector3(0f, 1.2f, 0f), new Vector3(3.1f, 2.6f, 2.8f));
            float d;
            if (!b.IntersectRay(inside, out d) || d > 30f) return false;
            mover.WalkTo(transform.position + At(0f, 0f, s >= 3 ? -2.3f : -3.1f), o, () => { if (s < 3) book.OpenDream(DreamBook.Green); else GoIn(); });
            return true;
        }

        // ---------- 안으로 ----------

        /// <summary>온실에 들어가 꽃 심는 자리 앞에 서요</summary>
        public void GoIn()
        {
            if (Busy || building || Stage < 3 || preview >= 0 || WalkRest.Resting || !MeadowController.Active || MeadowController.Instance.IsMoving) return;
            StartCoroutine(Enter());
        }

        private IEnumerator Enter()
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.25f);
            Vector3 o = transform.position;
            mover.Warp(nav.Ground(o + At(-0.66f, 0f, -0.80f)), Yaw + 30f);
            Vector3 spot = o + At(0f, Floor + 0.36f, 0.93f);      // 몽이는 꽃 사이로 빼꼼 내다봐요
            mongi.Warp(spot, Yaw + 180f);
            mongi.SitAt(spot, Yaw + 180f, false);
            ShowBeds();
            rig.Film(o + At(0f, 0.490f, 0.275f), Yaw, 22f, 2.4f, 0f, false, 52f);
            table.Open();
            yield return null;
            yield return curtain.Fade(0f, 0.35f);
            mover.InputLocked = false;
            Busy = false;
        }

        /// <summary>온실에서 나와요</summary>
        public void GoOut() { if (!Busy) StartCoroutine(Exit()); }

        private IEnumerator Exit()
        {
            Busy = true;
            mover.InputLocked = true;
            yield return curtain.Fade(1f, 0.25f);
            StepOut();
            rig.EndFilm();
            table.Done();
            yield return curtain.Fade(0f, 0.35f);
            mover.InputLocked = false;
            Busy = false;
        }

        private void StepOut()
        {
            Vector3 o = transform.position;
            ShowBeds();
            mover.Warp(nav.Ground(nav.NearestFree(o + At(-0.1f, 0f, -2.3f))), Yaw);
            mongi.Warp(nav.Ground(nav.NearestFree(o + At(0.45f, 0f, -3.0f))), Yaw);
        }

        // ---------- 한 단계 짓기 ----------

        public void Tend()
        {
            if (building || Busy || DreamStory.Running || !MeadowController.Active || MeadowController.Instance.IsMoving || !MongiDreams.Full(DreamBook.Find(DreamBook.Green))) return;
            StartCoroutine(Build());
        }

        private IEnumerator Build()
        {
            DreamInfo info = DreamBook.Find(DreamBook.Green);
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
                // 다 지은 날: 몽이가 꽃 앞에서 이야기해 줘요
                Put(0, "rose", 3);
                Put(1, "cosmos", 3);
                mover.Warp(nav.Ground(nav.NearestFree(o + At(0f, 0f, -2.7f))), Yaw);
                Vector3 front = nav.Ground(nav.NearestFree(o + At(0f, 0f, 0.10f)));
                mongi.Warp(front, Yaw + 184f);
                mongi.PhotoSpot = front;
                mongi.PhotoLook = front + Quaternion.Euler(0f, Yaw + 184f, 0f) * Vector3.forward * 3f;
                rig.Film(o + At(0f, 0.488f, 0.252f), Yaw, 16f, 1.5f, 0f, false, 58f);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return MongiDreams.Snap(cam, info.id);
            }
            else
            {
                mover.Warp(nav.Ground(nav.NearestFree(o + At(-0.34f, 0f, -4.25f))), Yaw - 4f);
                Vector3 beside = nav.Ground(nav.NearestFree(o + At(0.34f, 0f, -4.05f)));
                mongi.Warp(beside, Yaw - 8f);
                mongi.PhotoSpot = beside;
                mongi.PhotoLook = o + At(0f, 0f, 0f);
                rig.Film(o + At(0f, 1.124f, -0.856f), Yaw, 7f, 7.5f, 0f, false, 62f);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return curtain.Fade(0f, 0.9f);
            AudioManager.Play(SfxId.Success);
            StartCoroutine(Glitter(last));
            yield return new WaitForSecondsRealtime(last ? 1.4f : 1.8f);
            yield return story.Tell(last ? info.story : new[] { step.after }, "좋아요");
            if (last)
            {
                yield return curtain.Fade(1f, 0.3f);
                mongi.PhotoSpot = null;
                StepOut();
                rig.EndFilm();
                story.End();
                building = false;
                yield return curtain.Fade(0f, 0.4f);
                ui.Say("유리 온실이 문을 열었어요.\n온실을 누르면 꽃을 나란히 심을 수 있어요.");
                yield break;
            }
            mongi.PhotoSpot = null;
            rig.EndFilm();
            story.End();
            building = false;
        }

        private IEnumerator Glitter(bool last)
        {
            for (int i = 0; i < (Accessibility.ReduceMotion ? 3 : 9); i++)
            {
                Vector2 r = Random.insideUnitCircle;
                Vector3 p = last ? At(r.x * 0.45f, 0.95f, 0.5f + r.y * 0.25f) : At(r.x * 1.4f, 0.7f, r.y * 1.2f);
                fx.Sparkle(transform.position + p, 7, new Color(1f, 0.92f, 0.55f, 1f));
                yield return new WaitForSecondsRealtime(0.14f);
            }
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
