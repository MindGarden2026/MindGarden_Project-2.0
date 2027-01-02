using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 앉아서 쉬기 (산책 초원과 정원의 나무 아래 벤치가 하나씩 써요)
    //  - 초원의 벤치, 큰 나무 아래, 모래사장의 통나무에 앉을 수 있어요. 누르거나, 가까이 가면 나오는 [앉아서 쉬기]로 앉아요.
    //  - 연못을 되살리면 데크 끝에도, 선착장을 지으면 바다 위의 끝자리에도 앉을 수 있어요 (PondDream, PierDream).
    //  - 정원에서는 벤치를 누르면 앉아요. 앉아 있는 동안 식물은 계속 자라요.
    //  - 앉으면 화면을 비우고 카메라가 천천히 물러나요. 시간 제한도 보상도 없어요.
    //  - 화면을 누르면 [일어나기]가 보여요. 둘러보기와 확대·축소는 앉아서도 할 수 있어요.
    //  - 앉는 자세는 대기 동작 위에 다리와 팔을 더 움직여서 만들어요 (PlayerActions와 같은 방법).
    public class WalkRest : MonoBehaviour
    {
        public enum Place { Bench, Tree, Log, GardenBench, Deck, Tea, Pier, Boat, Diner }

        private class Seat
        {
            public Place place;
            public Vector3 middle, size;                // 누르는 자리
            public Vector3 player, mongi, pet, stand;   // 모두 초원 가운데에서 본 자리. player와 mongi는 앉았을 때의 발 기준점
            public float yaw, mongiYaw;
            public float cameraYaw, cameraDistance;
            public bool ground;                         // 땅바닥에 다리를 뻗고 앉아요
            public bool edge;                           // 끝에 걸터앉아 종아리를 조금 앞으로 내밀어요. 더 안쪽에 앉으면 종아리가 앞쪽 널빤지를 뚫어요
        }

        // 자리는 초원 모델과 함께 정했어요. 모델을 바꾸면 높이도 다시 맞춰야 해요
        private static readonly Seat[] Seats =
        {
            new Seat
            {
                place = Place.Bench, middle = new Vector3(1.55f, 2.35f, 6.6f), size = new Vector3(1.7f, 1.1f, 1.6f),
                player = new Vector3(1.646f, 2.078f, 6.235f), mongi = new Vector3(1.28f, 2.213f, 6.74f), pet = new Vector3(2.16f, 0f, 5.68f), stand = new Vector3(1.11f, 0f, 5.87f),
                yaw = -142f, mongiYaw = -142f, cameraYaw = -122f, cameraDistance = 4.6f, edge = true,      // 큰 나무가 가리지 않는 쪽
            },
            new Seat
            {
                place = Place.Tree, middle = new Vector3(4.2f, 3.9f, 9f), size = new Vector3(1.0f, 2.4f, 1.0f),
                player = new Vector3(3.58f, 2.625f, 9.08f), mongi = new Vector3(3.31f, 2.685f, 8.74f), pet = new Vector3(3.42f, 0f, 9.63f), stand = new Vector3(2.98f, 0f, 9.32f),
                yaw = -68f, mongiYaw = -58f, cameraYaw = 4f, cameraDistance = 5.2f, ground = true,
            },
            new Seat
            {
                place = Place.Log, middle = new Vector3(-0.08f, -0.45f, 22.6f), size = new Vector3(2.3f, 0.7f, 1.3f),
                player = new Vector3(-0.522f, -0.555f, 22.534f), mongi = new Vector3(0.07f, -0.457f, 22.67f), pet = new Vector3(-1.18f, 0f, 22.77f), stand = new Vector3(-0.47f, 0f, 23.26f),
                yaw = -21.3f, mongiYaw = -21.3f, cameraYaw = -14f, cameraDistance = 5.4f, edge = true,
            },
            new Seat
            {
                place = Place.Deck, middle = new Vector3(-7.45f, 0.25f, -3.3f), size = new Vector3(1.2f, 0.6f, 2.1f),
                player = new Vector3(-8.04f, -0.145f, -3.62f), mongi = new Vector3(-7.80f, 0.04f, -2.98f), pet = new Vector3(-7.05f, 0f, -2.60f), stand = new Vector3(-7.45f, 0f, -3.62f),
                yaw = -90f, mongiYaw = -90f, cameraYaw = -66f, cameraDistance = 3.9f, edge = true,
            },
            new Seat
            {
                place = Place.Tea, middle = TeaHouse.At(-0.62f, 0.45f, -1.72f), size = new Vector3(1.25f, 0.8f, 1.25f),
                player = TeaHouse.At(-1.039f, TeaHouse.Floor + 0.115f, -1.90f), mongi = TeaHouse.At(-0.13f, TeaHouse.Floor + 0.27f, -1.84f), pet = TeaHouse.At(0.25f, 0f, -2.15f), stand = TeaHouse.At(-0.62f, 0f, -2.30f),
                yaw = TeaHouse.Yaw + 114f, mongiYaw = TeaHouse.Yaw - 118f, cameraYaw = TeaHouse.Yaw, cameraDistance = 4f, edge = true,
            },
            new Seat
            {
                place = Place.Pier, middle = PierDream.At(0f, 0.65f, 7.0f), size = new Vector3(2.2f, 0.6f, 1.0f),
                player = PierDream.At(-0.34f, PierDream.Top - 0.215f, 7.462f), mongi = PierDream.At(0.30f, PierDream.Top - 0.03f, 7.23f), pet = PierDream.At(0.95f, 0f, 6.75f), stand = PierDream.At(-0.34f, 0f, 6.85f),
                yaw = 0f, mongiYaw = 0f, cameraYaw = 46f, cameraDistance = 4.2f, edge = true,
            },
            new Seat
            {
                place = Place.Diner, middle = SeaDiner.At(3.35f, 0.50f, 0.25f), size = new Vector3(1.9f, 0.9f, 1.5f),
                player = SeaDiner.At(3.12f, SeaDiner.Floor + 0.085f, 0.12f), mongi = SeaDiner.At(3.66f, SeaDiner.Floor + 0.30f, 0.08f), pet = SeaDiner.At(3.95f, 0f, -0.72f), stand = SeaDiner.At(3.30f, 0f, -0.62f),
                yaw = SeaDiner.Yaw, mongiYaw = SeaDiner.Yaw + 6f, cameraYaw = SeaDiner.Yaw - 17f, cameraDistance = 4f, edge = true,
            },
            new Seat
            {
                // 먼 바다의 배. 앉은 자리는 SeaTrip이 배를 따라 옮겨요. 반려동물은 선착장에서 기다려요
                place = Place.Boat, middle = SeaTrip.SeaAt, size = Vector3.zero,
                player = SeaTrip.SeaAt, mongi = SeaTrip.SeaAt, pet = PierDream.At(0.2f, 0f, 3.4f), stand = SeaTrip.SeaAt,
                cameraYaw = 26f, cameraDistance = 4.6f, edge = true,
            },
        };

        // 정원 벤치. 자리는 벤치 가운데에서 본 것이고, 장면 만들기의 벤치 크기(BenchSize)와 함께 정했어요
        private static readonly Seat[] GardenSeats =
        {
            new Seat
            {
                place = Place.GardenBench, middle = new Vector3(0f, 0.34f, 0f), size = new Vector3(1.2f, 0.7f, 0.8f),
                player = new Vector3(0.282f, 0.107f, -0.073f), mongi = new Vector3(-0.215f, 0.242f, -0.110f), stand = new Vector3(0.43f, 0f, -0.48f),
                yaw = 160f, mongiYaw = 160f, cameraYaw = -20f, cameraDistance = 4.2f, edge = true,
            },
        };

        /// <summary>앉기 전에 서는 자리들 (초원 가운데에서 본 자리). 작은 발견을 이 위에 놓지 않아요</summary>
        public static IEnumerable<Vector3> Stands { get { foreach (Seat s in Seats) yield return s.stand; } }

        private const float NearDistance = 1.9f, SitSeconds = 0.55f;

        [Tooltip("정원의 벤치인지 (끄면 산책 초원의 자리들)")]
        [SerializeField] private bool garden;
        [SerializeField] private WalkMap nav;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private WalkUI ui;
        [SerializeField] private Animator animator;

        private Seat[] Mine { get { return garden ? GardenSeats : Seats; } }

        /// <summary>앉아 있는 자리</summary>
        public Place At { get { return seat != null ? seat.place : Place.Bench; } }

        private static bool Ready(Seat s) { return s.place == Place.Boat ? false : s.place == Place.Deck ? PondDream.HasDeck : s.place == Place.Pier ? PierDream.Open : s.place == Place.Diner ? SeaDiner.Open : s.place != Place.Tea || TeaHouse.Open; }

        /// <summary>걸어가지 않고 바로 앉아요 (화면이 가려진 동안 불러 주세요)</summary>
        public void SitNow(Place place)
        {
            Seat s = Array.Find(Mine, x => x.place == place);
            if (s == null || Resting) return;
            Vector3 o = transform.position, back = Quaternion.Euler(0f, s.yaw, 0f) * new Vector3(0f, 0f, -0.4f);
            mover.Warp(nav.Ground(o + s.stand), s.yaw);
            mongi.Warp(nav.Ground(o + s.mongi + back), s.mongiYaw);
            Sit(s);
        }

        private bool on;                // 내 자리에 앉아 있는지 (앉거나 일어나는 동안도 포함)
        private Seat seat;              // 앉아 있거나 앉으러 가는 자리
        private float blend, goal;      // 0 서 있음 ~ 1 앉음
        private Vector3 from;
        private Quaternion fromTurn;
        private Transform legL, legR, shinL, shinR, armL, armR, foreL, foreR, spine;

        /// <summary>앉아 있는지 (앉거나 일어나는 동안도 포함)</summary>
        public static bool Resting { get; private set; }
        /// <summary>지금 앉아 있는 곳. 앉아 있지 않으면 null</summary>
        public static WalkRest Current { get; private set; }
        /// <summary>앉았을 때</summary>
        public static event Action<Place> Sat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Resting = false;
            Current = null;
            Sat = null;
        }

        private void Awake()
        {
            legL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            legR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            shinL = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            shinR = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            foreL = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            foreR = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        }

        // 초원이 꺼질 때 (정원으로 돌아갈 때) 앉은 채로 남지 않게
        private void OnDisable() { if (on && mover != null && mongi != null) Finish(); }

        // ---------- 바깥에서 부르는 것 ----------

        /// <summary>앉을 자리를 눌렀으면 true. 앉아 있을 때는 어디를 눌러도 [일어나기]를 보여 줘요.</summary>
        public bool OnTap(Ray ray, float far = float.MaxValue)
        {
            if (Resting) { if (!Fishing.On) ui.ShowRise(); return true; }
            foreach (Seat s in Mine)
            {
                float d;
                if (!Ready(s)) continue;
                if (!new Bounds(transform.position + s.middle, s.size).IntersectRay(ray, out d) || d > far) continue;
                Go(s);
                return true;
            }
            return false;
        }

        /// <summary>가까운 자리에 앉아요</summary>
        public void SitNear()
        {
            Seat s = Nearest();
            if (s != null && !Resting) Go(s);
        }

        /// <summary>일어나요. 배에서는 선착장으로 돌아가요</summary>
        public void Rise()
        {
            if (on && seat.place == Place.Boat) { if (SeaTrip.Instance != null) SeaTrip.Instance.GoBack(); return; }
            if (!on || goal < 1f) return;
            goal = 0f;
            from = nav.Ground(transform.position + seat.stand);
            mongi.LeaveSeat(nav.Ground(nav.NearestFree(transform.position + seat.stand + Quaternion.Euler(0f, seat.yaw, 0f) * new Vector3(0.5f, 0f, -0.1f))));
            EndView();
        }

        // ---------- 앉기 ----------

        private Seat Nearest()
        {
            Vector3 me = mover.transform.position - transform.position;
            Seat found = null;
            float best = NearDistance;
            foreach (Seat s in Mine)
            {
                if (!Ready(s)) continue;
                float d = new Vector2(me.x - s.player.x, me.z - s.player.z).magnitude;
                if (d < best) { best = d; found = s; }
            }
            return found;
        }

        private void Go(Seat s)
        {
            Vector3 o = transform.position;
            if (garden)
            {
                // 앞을 가구로 막아 두었으면 앉으러 갈 수 없어요
                nav.FindPath(mover.transform.position, o + s.stand, path);
                Vector3 end = path.Count > 0 ? path[path.Count - 1] : mover.transform.position;
                if (new Vector2(end.x - o.x - s.stand.x, end.z - o.z - s.stand.z).magnitude > 0.6f) { ui.Say("벤치 앞이 막혀 있어요.\n앞의 가구를 옮기면 앉을 수 있어요."); return; }
            }
            mover.WalkTo(o + s.stand, o + s.stand + Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward, () => Sit(s));
        }

        private void Sit(Seat s)
        {
            if (Resting) return;
            seat = s;
            on = Resting = true;
            Current = this;
            goal = 1f;
            blend = 0f;
            from = mover.transform.position;
            fromTurn = mover.transform.rotation;
            mover.Seated = true;
            Vector3 o = transform.position;
            mongi.SitAt(o + s.mongi, s.mongiYaw, s.ground);
            if (!garden)
            {
                pets.RestSpot = nav.Ground(o + s.pet);
                rig.BeginRest(s.cameraYaw, s.cameraDistance);
            }
            ui.OnRest(true);
            if (Sat != null) Sat(s.place);
        }

        /// <summary>화면이 가려진 동안 바로 일어나요 (배에서 내릴 때)</summary>
        public void Leave() { if (on) Finish(); }

        private void Finish()
        {
            if (Fishing.On && Fishing.Instance != null) Fishing.Instance.End();
            on = Resting = false;
            Current = null;
            blend = goal = 0f;
            mover.Seated = false;
            mongi.LeaveSeat(mongi.transform.position);
            EndView();
            ui.OnRest(false);
        }

        private readonly List<Vector3> path = new List<Vector3>();

        private void EndView()
        {
            if (garden) { rig.EndFilm(); return; }
            if (seat != null && (seat.place == Place.Tea || seat.place == Place.Diner)) rig.EndFilm();
            pets.RestSpot = null;
            rig.EndRest();
        }

        private void Update()
        {
            if (!on && garden) return;
            if (!on) { ui.ShowSit(!MeadowController.Instance.IsMoving && Nearest() != null); return; }
            blend = Mathf.MoveTowards(blend, goal, Time.deltaTime / SitSeconds);
            if (seat.place == Place.Boat) return;       // 배를 따라 흔들려요 (SeaTrip)
            float k = Mathf.SmoothStep(0f, 1f, blend);
            Transform t = mover.transform;
            Vector3 p = Vector3.Lerp(from, transform.position + seat.player, k);
            p.y += Mathf.Sin(k * Mathf.PI) * (seat.ground ? 0.02f : 0.07f);        // 엉덩이를 살짝 들어 올려 앉아요
            t.SetPositionAndRotation(p, goal > 0f ? Quaternion.Slerp(fromTurn, Quaternion.Euler(0f, seat.yaw, 0f), k) : Quaternion.Euler(0f, seat.yaw, 0f));
            if (garden && goal > 0f) rig.Film(transform.position + new Vector3(0f, 0.45f, 0f), seat.cameraYaw, 20f, seat.cameraDistance, 0f);     // 벤치 앞에서 낮게 바라봐요
            if (seat.place == Place.Tea && goal > 0f && !DreamStory.Running && !TeaHouse.Busy && TeaHouse.Instance != null) TeaHouse.Instance.FilmTable(true);     // 테이블이 다 보이는 앞쪽에서
            if (seat.place == Place.Diner && goal > 0f && !DreamStory.Running && !SeaDiner.Busy && SeaDiner.Instance != null) SeaDiner.Instance.FilmTable(true);     // 식탁 너머로 바다가 보이는 쪽에서
            if (goal <= 0f && blend <= 0f) Finish();
        }

        private void LateUpdate()
        {
            if (!on) return;
            float k = Mathf.SmoothStep(0f, 1f, blend);
            // 다리를 번갈아 살랑살랑 흔들어요. 땅에 앉으면 뻗은 채로 가만히 있어요
            float swing = seat.ground || Accessibility.ReduceMotion ? 0f : Mathf.Sin(Time.time * 1.5f) * 9f * Mathf.Clamp01(blend * 2f - 1f);
            float thigh = seat.ground ? -86f : -84f, shin = seat.ground ? 6f : seat.edge ? 60f : 74f;
            Bend(legL, thigh * k);
            Bend(legR, (thigh + (seat.ground ? 4f : 0f)) * k);
            Bend(shinL, (shin + swing) * k);
            Bend(shinR, (shin - swing) * k);
            Bend(spine, (seat.ground ? -7f : 2f) * k);
            Bend(armL, -24f * k);
            Bend(armR, -24f * k);
            Bend(foreL, -34f * k);
            Bend(foreR, -34f * k);
        }

        // 캐릭터의 오른쪽을 축으로 굽혀요 (- 앞으로 들기)
        private void Bend(Transform bone, float degrees)
        {
            if (bone != null) bone.Rotate(mover.transform.right, degrees, Space.World);
        }
    }
}
