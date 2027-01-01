using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 초원의 연못 (몽이의 첫 번째 꿈)
    //  - 0 풀이 우거진 물가 → 1 치운 물가 → 2 나무 데크 → 3 연꽃과 등불. 단계마다 모델을 켜고 꺼요.
    //  - 데크가 생기면 그 위를 걷고, 끝에 앉아 쉴 수 있어요 (MeadowNav, WalkRest).
    //  - 앉아 있는 동안 [물속 보기]를 누르면 물을 내려다봐요. 물고기는 PondFish가 맡아요.
    public class PondDream : MonoBehaviour
    {
        // 초원 가운데에서 본 자리. 모델과 함께 정했어요
        public static readonly Vector3 Middle = new Vector3(-8.2f, -0.27f, -3.2f);
        public static readonly Vector2 Half = new Vector2(3.7f, 3.0f);
        private static readonly Vector3 Shore = new Vector3(-3.75f, 0f, -4.05f), MongiShore = new Vector3(-3.72f, 0f, -3.35f);
        private static readonly Vector3[] Posts = { new Vector3(-8f, 0.52f, -4.5f), new Vector3(-8f, 0.52f, -2.1f), new Vector3(-6.4f, 0.52f, -4.5f), new Vector3(-6.4f, 0.52f, -2.1f), new Vector3(-4.35f, 0.06f, -4.15f), new Vector3(-4.35f, 0.06f, -2.45f) };

        [SerializeField] private MeadowNav nav;
        [SerializeField] private WalkRest rest;
        [SerializeField] private PondFish fish;
        [SerializeField] private DreamStory story;
        [SerializeField] private DreamUI book;
        [SerializeField] private HomeUI curtain;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private GardenFx fx;
        [SerializeField] private WalkUI ui;
        [Tooltip("단계마다 새로 생기는 것. 0은 처음에만, 1은 물가를 치운 때에만 보여요")]
        [SerializeField] private GameObject[] stages = new GameObject[0];
        [Tooltip("데크가 들어설 자리에 있던 물풀과 돌")]
        [SerializeField] private GameObject old;
        [SerializeField] private Renderer water;

        private static readonly int ClearId = Shader.PropertyToID("_Clear"), DeepId = Shader.PropertyToID("_Deep");
        private static readonly Color OldWater = new Color(0.184f, 0.561f, 0.659f), NewWater = new Color(0.20f, 0.66f, 0.75f);

        private MaterialPropertyBlock props;
        private bool looking, building;
        private float clear;
        private int preview = -1;

        public static PondDream Instance { get; private set; }
        /// <summary>등불이 비추는 곳과 둘레가 번지는 곳 (DayLight가 읽어요)</summary>
        public static readonly List<Vector4> Lamps = new List<Vector4>(), Halos = new List<Vector4>();
        /// <summary>등불이 켜진 연못 가까이에 있는지 (반딧불이 더 많이 나와요)</summary>
        public static bool Near { get; private set; }
        public static bool HasDeck { get { return Instance != null && Instance.Stage >= 2; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            Near = false;
            Lamps.Clear();
            Halos.Clear();
        }

        public int Stage { get { return preview >= 0 ? preview : Mathf.Clamp(MongiDreams.Of(DreamBook.Pond).stage, 0, 3); } }
        /// <summary>물속을 내려다보는 중인지</summary>
        public bool Looking { get { return looking; } }

        private void OnEnable()
        {
            Instance = this;
            clear = 0f;
            Show();
        }

        private void OnDisable()
        {
            if (looking) rig.EndFilm();
            looking = building = Near = false;
            if (book != null) book.ShowNear(false);
            Lamps.Clear();
            Halos.Clear();
            if (Instance == this) Instance = null;
        }

        private void Show()
        {
            int s = Stage;
            for (int i = 0; i < stages.Length; i++) stages[i].SetActive(i < 2 ? s == i : s >= i);
            old.SetActive(s < 2);
            nav.SetDeck(s >= 2);
            fish.SetStage(s);
            Lamps.Clear();
            Halos.Clear();
            if (s < 3) return;
            Vector3 o = transform.position;
            Lamps.Add(Lamp(o + new Vector3(-7.9f, 0.75f, -3.3f), 3.4f));
            Lamps.Add(Lamp(o + new Vector3(-6.0f, 0.75f, -3.3f), 2.8f));
            Lamps.Add(Lamp(o + new Vector3(-4.35f, 0.5f, -3.3f), 2.4f));
            foreach (Vector3 p in Posts) Halos.Add(Lamp(o + p, 0.62f));
        }

        private static Vector4 Lamp(Vector3 p, float range) { return new Vector4(p.x, p.y, p.z, range); }

        private void Update()
        {
            Vector3 to = mover.transform.position - transform.position - Middle;
            to.y = 0f;
            float far = to.magnitude;
            Near = Stage >= 3 && far < 7f;
            book.ShowNear(MongiDreams.Found && !building && !DreamStory.Running && !WalkRest.Resting && preview < 0 && Stage < 3 && far < 5.6f && !MeadowController.Instance.IsMoving);

            if (looking && !Seated) SetLook(false);
            if (looking) rig.Film(transform.position + new Vector3(-9.15f, Middle.y, -3.3f), -90f, 55f, 3.0f, 0f, true);

            // 물가를 치우면 물이 맑아지고, 내려다보면 더 잘 보여요
            clear = Mathf.MoveTowards(clear, looking ? 0.62f : Stage >= 1 ? 0.28f : 0f, Time.deltaTime * 0.5f);
            if (props == null) props = new MaterialPropertyBlock();
            props.SetFloat(ClearId, clear);
            props.SetColor(DeepId, Stage >= 1 ? NewWater : OldWater);
            water.SetPropertyBlock(props);
        }

        // ---------- 물속 보기 ----------

        /// <summary>데크에 앉아 있는지</summary>
        public static bool Seated { get { return WalkRest.Current != null && WalkRest.Current.At == WalkRest.Place.Deck && WalkRest.Resting; } }

        public void ToggleLook() { SetLook(!looking && Seated); }

        private void SetLook(bool on)
        {
            if (looking == on) return;
            looking = on;
            if (!on) rig.EndFilm();
            ui.ShowWaterButton(Seated, looking);
        }

        // ---------- 누르기 ----------

        /// <summary>아직 다 되살리지 않은 연못을 눌렀으면 true</summary>
        public bool OnTap(Ray ray)
        {
            if (building || Stage >= 3 || preview >= 0) return false;
            float d;
            if (Stage >= 2 && new Plane(Vector3.up, new Vector3(0f, transform.position.y + MeadowNav.DeckTop, 0f)).Raycast(ray, out d) && nav.OnDeck(ray.GetPoint(d))) return false;     // 데크 위는 걸어가요
            if (!new Plane(Vector3.up, new Vector3(0f, transform.position.y + Middle.y, 0f)).Raycast(ray, out d)) return false;
            Vector3 at = ray.GetPoint(d) - transform.position - Middle;
            if (new Vector2(at.x / Half.x, at.z / Half.y).magnitude > 1.02f || d > 30f) return false;
            mover.WalkTo(transform.position + Shore, transform.position + Middle, () =>
            {
                if (MongiDreams.Found) book.OpenDream(DreamBook.Pond);
                else ui.Say("오래 돌보지 않은 물가예요.\n언젠가 몽이가 이야기를 들려줄 거예요.");
            });
            return true;
        }

        // ---------- 한 단계 돌보기 ----------

        /// <summary>재료를 모두 담은 뒤 [함께 돌보기]</summary>
        public void Tend()
        {
            if (building || DreamStory.Running || !MeadowController.Active || MeadowController.Instance.IsMoving || !MongiDreams.Full(DreamBook.Find(DreamBook.Pond))) return;
            StartCoroutine(Build());
        }

        private IEnumerator Build()
        {
            DreamInfo info = DreamBook.Find(DreamBook.Pond);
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
                rest.SitNow(WalkRest.Place.Deck);
                // 연못 쪽에서 나란히 앉은 둘을 바라봐요
                rig.Film(o + new Vector3(-7.75f, 0.38f, -3.30f), 68f, 9f, 3.7f, 0.13f);
                yield return new WaitForSecondsRealtime(1.3f);      // 가려진 동안 자리에 앉아요
                yield return Snap(info.id);
            }
            else
            {
                mover.Warp(nav.Ground(nav.NearestFree(o + Shore)), -78f);
                Vector3 beside = nav.Ground(nav.NearestFree(o + MongiShore));
                mongi.Warp(beside, -95f);
                mongi.PhotoSpot = beside;       // 이야기가 끝날 때까지 나란히 서서 연못을 봐요
                mongi.PhotoLook = o + Middle;
                rig.Film(o + new Vector3(-6.3f, 0.1f, -3.3f), -62f, 15f, 7.0f, 0.12f);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            yield return curtain.Fade(0f, 0.9f);
            AudioManager.Play(SfxId.Success);
            StartCoroutine(Glitter(last));
            yield return new WaitForSecondsRealtime(last ? 1.4f : 1.8f);
            yield return story.Tell(last ? info.story : new[] { step.after }, "좋아요");
            mongi.PhotoSpot = null;
            rig.EndFilm();
            story.End();
            building = false;
            if (last)
            {
                ui.OnRest(true);        // [일어나기]와 [물속 보기]
                ui.Say("반딧불 연못이 되살아났어요.\n언제든 데크에 앉아 쉬어 가요.");
            }
        }

        private IEnumerator Glitter(bool last)
        {
            for (int i = 0; i < (Accessibility.ReduceMotion ? 3 : 9); i++)
            {
                Vector2 r = Random.insideUnitCircle;
                Vector3 p = last ? new Vector3(-7.6f + r.x * 1.2f, 0.5f, -3.3f + r.y * 1.3f) : new Vector3(-6.2f + r.x * 1.8f, 0.15f, -3.3f + r.y * 1.4f);
                fx.Sparkle(transform.position + p, 7, new Color(1f, 0.92f, 0.55f, 1f));
                yield return new WaitForSecondsRealtime(0.14f);
            }
        }

        // 완성한 날의 기념사진. 화면이 가려진 동안 한 번만 찍어서 이 기기에 남겨요
        private IEnumerator Snap(string id)
        {
            RenderTexture rt = new RenderTexture(924, 628, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            yield return new WaitForEndOfFrame();
            cam.targetTexture = null;
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
            t.Apply(false);
            RenderTexture.active = before;
            rt.Release();
            Destroy(rt);
            try { System.IO.File.WriteAllBytes(MongiDreams.PhotoPath(id), t.EncodeToJPG(88)); }
            catch (System.Exception e) { Debug.LogWarning("[몽이의 꿈] 기념사진을 남기지 못했어요: " + e.Message); }
            Destroy(t);
        }

        // ---------- 시험 ----------

        /// <summary>시험용: 저장은 그대로 두고 단계의 모습만 봐요. -1이면 원래대로</summary>
        public void Preview(int stage)
        {
            preview = stage;
            Show();
        }

        public PondFish Fish { get { return fish; } }
    }
}
