using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 바닷가의 작은 선착장 (몽이의 네 번째 꿈)
    //  - 0 낡은 말뚝 → 1 말뚝 → 2 마루 → 3 선착장과 배. 단계마다 모델을 켜고 꺼요.
    //  - 마루가 깔리면 바다 위를 걸을 수 있고 (MeadowNav), 다 지으면 끝에 걸터앉아 쉴 수 있어요 (WalkRest).
    //  - 배를 누르면 먼 바다로 나가요 (SeaTrip). 배는 물결을 따라 살짝 흔들려요. 움직임 줄이기를 켜면 가만히 있어요.
    public class PierDream : MonoBehaviour
    {
        // 선착장의 자리. 모델과 함께 정했어요. u는 오른쪽, v는 바다 쪽, h는 바닷물에서의 높이 (미터)
        public const float X = 7f, Z = 27.55f, Sea = -1.6f, Top = 0.46f;
        private static readonly Vector3 BoatAt = new Vector3(1.62f, -0.17f, 3.05f);

        /// <summary>선착장에서 본 자리를 초원에서 본 자리로</summary>
        public static Vector3 At(float u, float h, float v) { return new Vector3(X + u, Sea + h, Z + v); }

        /// <summary>초원에서 본 자리를 선착장에서 본 자리로 (x = u, y = v)</summary>
        public static Vector2 Local(float x, float z) { return new Vector2(x - X, z - Z); }

        [SerializeField] private MeadowNav nav;
        [SerializeField] private DreamStory story;
        [SerializeField] private DreamUI book;
        [SerializeField] private HomeUI curtain;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private GardenFx fx;
        [SerializeField] private WalkUI ui;
        [Tooltip("낡은 말뚝, 1단계, 마루, 2단계, 완성")]
        [SerializeField] private GameObject[] parts = new GameObject[0];
        [Tooltip("물에 뜬 배. 축은 배의 가운데 아래예요")]
        [SerializeField] private Transform boat;

        private bool building;
        private int preview = -1;

        public static PierDream Instance { get; private set; }
        /// <summary>등불이 비추는 곳과 둘레가 번지는 곳 (DayLight가 읽어요)</summary>
        public static readonly List<Vector4> Lamps = new List<Vector4>(), Halos = new List<Vector4>();
        /// <summary>끝에 걸터앉을 수 있는지</summary>
        public static bool Open { get { return Instance != null && Instance.Stage >= 3; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Lamps.Clear();
            Halos.Clear();
        }

        public int Stage { get { return preview >= 0 ? preview : Mathf.Clamp(MongiDreams.Of(DreamBook.Pier).stage, 0, 3); } }

        private void OnEnable()
        {
            Instance = this;
            Show();
        }

        private void OnDisable()
        {
            building = false;
            Lamps.Clear();
            Halos.Clear();
            if (book != null) book.ShowNear(DreamBook.Pier, false);
            if (ui != null) ui.ShowSail(false);
            if (Instance == this) Instance = null;
        }

        private void Show()
        {
            int s = Stage;
            parts[0].SetActive(s == 0);
            parts[1].SetActive(s == 1);
            parts[2].SetActive(s >= 2);
            parts[3].SetActive(s == 2);
            parts[4].SetActive(s >= 3);
            boat.gameObject.SetActive(s >= 3);
            nav.SetPier(s);
            Lamps.Clear();
            Halos.Clear();
            if (s < 3) return;
            Vector3 o = transform.position;
            foreach (Vector3 p in new[] { At(-0.56f, 1.67f, -1.1f), At(-0.56f, 1.67f, 1.5f), At(-0.56f, 1.67f, 4.1f), At(-1.23f, 1.67f, 7.4f), At(1.23f, 1.67f, 7.4f) })
            {
                Lamps.Add(Light(o + p, 3.4f));
                Halos.Add(Light(o + p, 0.95f));
            }
        }

        private static Vector4 Light(Vector3 p, float range) { return new Vector4(p.x, p.y, p.z, range); }

        private void Update()
        {
            Vector3 me = mover.transform.position - transform.position;
            Vector2 at = Local(me.x, me.z);
            bool free = !building && !DreamStory.Running && !WalkRest.Resting && !MeadowController.Instance.IsMoving;
            book.ShowNear(DreamBook.Pier, free && MongiDreams.Found && preview < 0 && Stage < 3 && Mathf.Abs(at.x) < 3.6f && at.y > -6f);

            ui.ShowSail(free && Stage >= 3 && !SeaTrip.Out && !SeaTrip.Busy && Mathf.Abs(at.x) < 0.8f && at.y > 1.2f && at.y < 5.2f);
            if (Stage < 3 || SeaTrip.Out) return;       // 바다에 나가 있는 동안에는 SeaTrip이 배를 움직여요
            float t = Accessibility.ReduceMotion ? 0f : Time.time;
            boat.localPosition = At(BoatAt.x, BoatAt.y + Mathf.Sin(t * 1.346f) * 0.022f, BoatAt.z);
            boat.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.93f + 0.6f) * 1.1f, -1.7f, 1.1f + Mathf.Sin(t * 1.21f) * 2.0f);
        }

        // ---------- 누르기 ----------

        /// <summary>아직 다 짓지 않은 자리나 배를 눌렀으면 true</summary>
        public bool OnTap(Ray ray)
        {
            int s = Stage;
            if (building || (preview >= 0 && s < 3)) return false;      // 모습만 보는 중에도 배는 탈 수 있어요
            Vector3 o = transform.position;
            Bounds b = s == 0 ? new Bounds(At(0.1f, 0.25f, 0.5f), new Vector3(2.6f, 1.1f, 6.2f))
                : s == 1 ? new Bounds(At(0f, 0.45f, 2.3f), new Vector3(2.0f, 1.1f, 10.4f))
                : s == 2 ? new Bounds(At(-2.75f, 0.75f, -1.75f), new Vector3(2.5f, 1.0f, 2.1f))
                : new Bounds(At(BoatAt.x + 0.1f, 1.05f, BoatAt.z), new Vector3(1.3f, 2.9f, 3.2f));      // 돛 끝까지
            b.center += o;
            float d;
            if (!b.IntersectRay(ray, out d) || d > 30f) return false;
            if (s >= 3)
            {
                mover.WalkTo(o + At(0.3f, Top, 3.05f), b.center, () => { if (SeaTrip.Instance != null) SeaTrip.Instance.Ask(); });
                return true;
            }
            mover.WalkTo(o + At(s == 2 ? -1.2f : -0.9f, 0f, -3.7f), b.center, () =>
            {
                if (MongiDreams.Found) book.OpenDream(DreamBook.Pier);
                else ui.Say("낡은 말뚝만 남아 있어요.\n언젠가 몽이가 이야기를 들려줄 거예요.");
            });
            return true;
        }

        // ---------- 한 단계 짓기 ----------

        /// <summary>재료를 모두 담은 뒤 [함께 돌보기]</summary>
        public void Tend()
        {
            if (building || DreamStory.Running || !MeadowController.Active || MeadowController.Instance.IsMoving || !MongiDreams.Full(DreamBook.Find(DreamBook.Pier))) return;
            StartCoroutine(Build());
        }

        private IEnumerator Build()
        {
            DreamInfo info = DreamBook.Find(DreamBook.Pier);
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
                // 다 지은 날: 몽이가 바다를 등지고 서서 이야기해 줘요
                mover.Warp(nav.Ground(nav.NearestFree(o + At(0f, 0f, 1.6f))), 0f);
                Stand(o + At(0.05f, 0f, 5.45f), 160f);
                rig.Film(o + At(-0.046f, 0.903f, 5.48f), 13f, 13f, 2.3f, 0f, false, 56f, Sea);
                yield return new WaitForSecondsRealtime(0.4f);
                yield return MongiDreams.Snap(cam, info.id);
            }
            else
            {
                mover.Warp(nav.Ground(nav.NearestFree(o + At(-0.95f, 0f, -3.45f))), 14f);
                Stand(o + At(-0.30f, 0f, -3.20f), 212f);      // 글 상자에 가리지 않게 조금 앞에 서요
                rig.Film(o + At(-1.35f, 2.05f, -3.05f), 17f, 7.5f, 6f, 0f, false, 62f, Sea);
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
                mover.Warp(nav.Ground(nav.NearestFree(o + At(-0.15f, 0f, 3.9f))), 0f);
                mongi.Warp(nav.Ground(nav.NearestFree(o + At(0.3f, 0f, 3.2f))), 0f);
                rig.EndFilm();
                story.End();
                building = false;
                yield return curtain.Fade(0f, 0.4f);
                ui.Say("배를 누르면 먼 바다로 나가고,\n끝에 앉으면 낚시를 할 수 있어요.");
                yield break;
            }
            mongi.PhotoSpot = null;
            rig.EndFilm();
            story.End();
            building = false;
        }

        // 이야기가 끝날 때까지 몽이를 한 자리에 세워 둬요
        private void Stand(Vector3 at, float yaw)
        {
            Vector3 spot = nav.Ground(nav.NearestFree(at));
            mongi.Warp(spot, yaw);
            mongi.PhotoSpot = spot;
            mongi.PhotoLook = spot + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 3f;
        }

        private IEnumerator Glitter(bool last)
        {
            for (int i = 0; i < (Accessibility.ReduceMotion ? 3 : 9); i++)
            {
                Vector2 r = Random.insideUnitCircle;
                Vector3 p = last ? At(r.x * 0.9f, 1.0f, 6.2f + r.y * 0.5f) : At(r.x * 0.8f, 0.8f, 1.5f + r.y * 3f);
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
