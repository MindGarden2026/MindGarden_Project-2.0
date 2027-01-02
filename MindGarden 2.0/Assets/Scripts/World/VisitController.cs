using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 친구 정원에 놀러 가기
    //  - 섬은 같은 것을 쓰고, 내 밭, 나무, 집, 가구, 반려동물은 잠깐 감춘 뒤 그 자리에 친구의 것을 세워요.
    //  - 구경만 할 수 있어요. 내 정원과 친구의 정원 모두 아무것도 바뀌거나 저장되지 않아요.
    //  - 날씨와 시간은 내 것을 따라요 (친구의 날씨는 마음을 짐작할 수 있어서 서버에 없어요).
    public class VisitController : MonoBehaviour
    {
        [Header("내 정원")]
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private GardenTrees trees;
        [SerializeField] private GardenHouse house;
        [SerializeField] private GardenFurniture furniture;
        [SerializeField] private GardenNav gardenMap;
        [SerializeField] private VisitNav nav;
        [SerializeField] private Transform gate;
        [SerializeField] private HomeController home;
        [SerializeField] private HomeUI curtain;
        [SerializeField] private GardenPlotEditor editor;

        [Header("연결")]
        [SerializeField] private ShopKeeper keeper;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private VisitFriend friend;
        [SerializeField] private VisitUI ui;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private Mailbox mailbox;
        [SerializeField] private GuestbookUI book;

        private const int MostFurniture = 120, MostTrees = 60, MostPets = 6;      // 이상한 정보가 와도 느려지지 않게

        private readonly List<GameObject> hidden = new List<GameObject>();
        private readonly List<FurnitureField.Piece> pieces = new List<FurnitureField.Piece>();
        private readonly List<Material> houseMaterials = new List<Material>();
        private Transform root;
        private List<Rect> myGrass;
        private float houseAlpha = 1f;
        private bool moving;

        /// <summary>지금 친구 정원에 있는지</summary>
        public static bool Active { get; private set; }
        /// <summary>친구 정원에 가거나 돌아왔을 때</summary>
        public static event Action Changed;
        public static VisitController Instance { get; private set; }

        public bool IsMoving { get { return moving; } }
        public string FriendId { get; private set; }
        /// <summary>화면에 보이는 친구 이름 (메모가 있으면 메모)</summary>
        public string FriendName { get; private set; }
        public VisitFriend Friend { get { return friend; } }
        /// <summary>친구 집과 가구 (밤에 불빛이 나는 자리를 찾을 때 써요)</summary>
        public bool HasHouse { get; private set; }
        public Vector3 HouseCenter { get; private set; }
        public IList<FurnitureField.Piece> Pieces { get { return pieces; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Active = false;
            Changed = null;
            Instance = null;
        }

        private void Awake()
        {
            Instance = this;
            friend.gameObject.SetActive(false);
            book.Posted += friend.Wave;
        }

        private void OnDestroy()
        {
            if (book != null) book.Posted -= friend.Wave;
            ClearHouse();
            if (Instance != this) return;
            Instance = null;
            Active = false;
        }

        // ---------- 누르기 ----------

        /// <summary>친구 정원에서 눌렀을 때. 처리했으면 true (아니면 그 자리로 걸어가요)</summary>
        public bool OnTap(Ray ray)
        {
            if (moving) return true;
            float petFar, far;
            Pet pet = pets.Hit(ray, out petFar);
            bool onFriend = friend.Hit(ray, out far);
            if (pet != null && (!onFriend || petFar < far))
            {
                pets.Greet(pet);
                return true;
            }
            if (onFriend)
            {
                friend.Wave();
                return true;
            }
            if (!new Bounds(gate.position + Vector3.up * 0.7f, new Vector3(1.3f, 1.5f, 1.3f)).IntersectRay(ray, out far)) return false;
            mover.WalkTo(GateStand(nav), gate.position, AskLeave);
            return true;
        }

        private Vector3 GateStand(WalkMap map)
        {
            Vector3 p = gate.position;
            p.y = 0f;
            return map.NearestFree(p - p.normalized * 0.85f);
        }

        // ---------- 드나들기 ----------

        /// <summary>지금 놀러 갈 수 있는지 (집 안이나 산책 중, 정원을 가꾸는 중에는 안 돼요)</summary>
        public bool CanGo { get { return !Active && !moving && !home.Inside && !home.IsMoving && !editor.IsBusy && !MeadowController.Active && !MeadowController.Instance.IsMoving; } }

        public void Go(string friendId, string shownName, PublicGardenData garden)
        {
            if (!CanGo || garden == null) return;
            FriendId = friendId;
            FriendName = shownName;
            StartCoroutine(Move(true, garden));
        }

        public void AskLeave()
        {
            if (!Active || moving) return;
            confirm.Open("내 정원으로 돌아갈까요?", "친구 정원에는 언제든 다시 놀러 올 수 있어요.", "돌아가기", "더 둘러보기", () => StartCoroutine(Move(false, null)));
        }

        private IEnumerator Move(bool go, PublicGardenData garden)
        {
            if (moving || Active == go) yield break;
            moving = true;
            mover.InputLocked = true;
            AudioManager.Play(SfxId.Door);
            yield return curtain.Fade(1f, 0.35f);

            if (go) Enter(garden); else Leave();
            Active = go;
            if (Changed != null) Changed();
            for (int i = 0; i < 3; i++) yield return null;      // 풀과 새 화면이 한 번 그려진 다음에 밝아져요

            if (go) AudioManager.Play(SfxId.Visit);
            yield return curtain.Fade(0f, 0.6f);
            mover.InputLocked = false;
            moving = false;
        }

        private void Enter(PublicGardenData d)
        {
            hidden.Clear();
            foreach (Transform t in plots.transform) Hide(t.gameObject);
            Hide(house.View);
            List<Rect> grass = new List<Rect> { mailbox.GrassArea };

            root = new GameObject("FriendGarden").transform;
            nav.Begin(gardenMap);
            BuildHouse(d, grass);
            BuildTrees(d, grass);
            BuildFurniture(d, grass);
            myGrass = GrassMask.Swap(grass);

            // 친구는 집 앞이나 정원 가운데에서 기다려요
            Vector3 spot = HasHouse ? HouseCenter + new Vector3(0.35f, 0f, -2.45f) : new Vector3(0f, 0f, -0.8f);
            spot = nav.NearestRest(nav.Ground(nav.Clamp(spot)));      // 화단 위에는 서지 않아요
            nav.AddRound(spot, 0.16f);
            WalkMap.Current = nav;

            Vector3 at = GateStand(nav);
            float yaw = Quaternion.LookRotation(-gate.position.normalized).eulerAngles.y;
            Vector3 toGate = at - spot;
            toGate.y = 0f;
            friend.Stand(d.look, keeper.Catalog, spot, toGate.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toGate).eulerAngles.y : 180f);
            mover.Warp(at, yaw);
            mongi.Warp(nav.NearestFree(nav.Clamp(at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.6f, 0f, 0f))), yaw);
            pets.BeginVisit(d.pets, MostPets, nav, spot, HasHouse ? GardenHouse.DoorStandAt(HouseCenter) : (Vector3?)null);
            rig.EndWalk();      // 카메라를 바로 옮겨요
        }

        private void Leave()
        {
            friend.gameObject.SetActive(false);
            if (root != null) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
            root = null;
            pieces.Clear();
            ClearHouse();
            foreach (GameObject go in hidden) if (go != null) go.SetActive(true);
            hidden.Clear();
            GrassMask.Swap(myGrass);
            myGrass = null;

            WalkMap.Current = gardenMap;
            Vector3 at = GateStand(gardenMap);
            float yaw = Quaternion.LookRotation(-gate.position.normalized).eulerAngles.y;
            mover.Warp(at, yaw);
            mongi.Warp(gardenMap.NearestFree(gardenMap.Clamp(at + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0.6f, 0f, 0f))), yaw);
            pets.EndVisit(at);
            rig.EndWalk();
        }

        private void Hide(GameObject go)
        {
            if (go == null || !go.activeSelf) return;
            go.SetActive(false);
            hidden.Add(go);
        }

        // ---------- 친구 정원 세우기 ----------

        private static bool InGrid(int x, int z) { return x >= -GardenPlots.HalfCells && x < GardenPlots.HalfCells && z >= -GardenPlots.HalfCells && z < GardenPlots.HalfCells; }

        private void BuildHouse(PublicGardenData d, List<Rect> grass)
        {
            HasHouse = d.hasHouse && InGrid(d.houseGx, d.houseGy);
            if (!HasHouse) return;
            Vector3 c = HouseCenter = GardenPlots.CellCenter(new Vector2Int(d.houseGx, d.houseGy));
            GameObject view = Instantiate(house.View, root, false);
            view.transform.localScale = Vector3.one;
            view.transform.position = c;
            view.SetActive(true);
            // 내 집과 따로 비쳐 보이게 색을 새로 만들어요
            houseAlpha = 1f;
            foreach (Renderer r in view.GetComponentsInChildren<Renderer>()) houseMaterials.AddRange(r.materials);
            foreach (Material m in houseMaterials) RenderWeight.Fade(m, 1f);
            grass.AddRange(GardenHouse.GrassAreas(c));
            nav.Add(p => GardenHouse.BlocksAt(c, p, nav.Body));
        }

        private void ClearHouse()
        {
            foreach (Material m in houseMaterials) if (m != null) Destroy(m);
            houseMaterials.Clear();
            HasHouse = false;
        }

        private void BuildTrees(PublicGardenData d, List<Rect> grass)
        {
            int count = 0;
            foreach (PublicTreeEntry t in d.trees)
            {
                if (t == null || !InGrid(t.gx, t.gy) || plants.TypeOf(t.id) == null || count++ >= MostTrees) continue;
                Vector2Int cell = new Vector2Int(t.gx, t.gy);
                trees.Show(t.id, cell, root);
                grass.Add(GardenTrees.AreaOf(cell));
                nav.AddRound(GardenPlots.CellCenter(cell), GardenNav.Trunk);
            }
        }

        private void BuildFurniture(PublicGardenData d, List<Rect> grass)
        {
            pieces.Clear();
            foreach (PublicFurnitureEntry f in d.furniture)
            {
                if (f == null || !InGrid(f.gx, f.gy) || pieces.Count >= MostFurniture) continue;
                ShopItem item = keeper.Catalog.Find(f.id);
                if (item == null || item.kind != ShopItemKind.Furniture || item.model == null) continue;
                FurnitureField.Piece p = furniture.Show(item, f.gx, f.gy, ((f.turn % 4) + 4) % 4, root);
                pieces.Add(p);
                grass.Add(furniture.AreaOf(p));
                if (FurnitureField.IsBed(item)) nav.AddBed(furniture.BedOf(p));
                else nav.Add(at => furniture.BlockedBy(p, at, nav.Body));
            }
        }

        // 내 캐릭터나 몽이, 친구가 집 뒤에 있으면 집이 비쳐 보여요
        private void LateUpdate()
        {
            if (!Active || !HasHouse) return;
            float want = Behind(mover.transform) || Behind(mongi.transform) || Behind(friend.transform) ? 0.4f : 1f;
            if (Mathf.Approximately(houseAlpha, want)) return;
            houseAlpha = Mathf.MoveTowards(houseAlpha, want, Time.deltaTime * 2.5f);
            foreach (Material m in houseMaterials) RenderWeight.Fade(m, houseAlpha);
        }

        private bool Behind(Transform who)
        {
            Vector3 from = cam.transform.position, to = who.position + Vector3.up * 0.4f - from;
            float d;
            return GardenHouse.HitAt(HouseCenter, new Ray(from, to), out d) && d < to.magnitude - 0.1f;
        }
    }
}
