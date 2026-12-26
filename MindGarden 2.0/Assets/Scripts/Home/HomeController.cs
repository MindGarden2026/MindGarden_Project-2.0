using System;
using System.Collections;
using UnityEngine;

namespace MindGarden
{
    // 집에 드나들기
    //  - 정원에서 집을 누르면 문 앞까지 걸어가서 집 안으로 들어가요. 몽이도 같이 들어와요.
    //  - 집 안에서 문이나 [정원으로]를 누르면 한 번 물어보고 정원으로 나가요.
    //  - 방은 같은 장면의 먼 곳에 있어요. 정원에 있을 때는 꺼 두어서 그리지 않아요.
    public class HomeController : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private GardenHouse house;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private WalkMap gardenMap;
        [SerializeField] private WalkMap roomMap;
        [SerializeField] private HomeUI ui;
        [SerializeField] private RoomEditor decor;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private SeedPickerUI messages;     // 안내 문구를 띄워 주는 곳

        [Header("방")]
        [SerializeField] private Transform room;
        [Tooltip("방 바깥에 보이는 색")]
        [SerializeField] private Color roomBackground = new Color(0.76f, 0.84f, 0.78f);

        private static readonly Vector3 DoorStand = new Vector3(1.12f, 0f, 1.45f);
        private static readonly Vector3 DoorPoint = new Vector3(1.12f, 0f, 2f);
        private static readonly Vector3 MongiStand = new Vector3(0.44f, 0f, 1.4f);

        private bool moving;
        private CameraClearFlags gardenFlags;

        /// <summary>지금 집 안에 있는지</summary>
        public bool Inside { get; private set; }
        /// <summary>낮에 방 바깥에 보이는 색</summary>
        public Color RoomBackground { get { return roomBackground; } }
        public bool IsMoving { get { return moving; } }
        /// <summary>방을 꾸미는 중인지</summary>
        public bool Decorating { get { return decor != null && decor.IsActive; } }
        public RoomEditor Decor { get { return decor; } }
        public GardenHouse House { get { return house; } }
        /// <summary>집에 들어가거나 정원으로 나왔을 때</summary>
        public event Action InsideChanged;

        private void Start()
        {
            room.gameObject.SetActive(false);
        }

        /// <summary>집이나 방의 문을 눌렀으면 true. plantDistance보다 멀면 앞의 식물이 먼저예요.</summary>
        public bool OnTap(Ray ray, float plantDistance)
        {
            if (moving) return true;
            float d;
            if (!Inside)
            {
                if (!house.Hit(ray, out d) || d > plantDistance) return false;
                GoIn();
                return true;
            }
            Bounds door = new Bounds(room.position + new Vector3(1.12f, 0.6f, 1.98f), new Vector3(0.8f, 1.2f, 0.25f));
            if (!door.IntersectRay(ray, out d)) return false;
            mover.WalkTo(room.position + DoorStand, room.position + DoorPoint, AskLeave);
            return true;
        }

        private void GoIn()
        {
            Vector3 stand = house.DoorStand;
            mover.WalkTo(stand, house.DoorPoint, () =>
            {
                Vector3 left = mover.transform.position - stand;
                left.y = 0f;
                if (left.magnitude > 0.5f) messages.Toast("문 앞까지 갈 길이 막혀 있어요.\n[정원 가꾸기]에서 밭이나 집을 조금 옮겨 보세요.");
                else StartCoroutine(Move(true));
            });
        }

        /// <summary>정원으로 나갈지 물어봐요</summary>
        public void AskLeave()
        {
            if (!Inside || moving || Decorating) return;
            confirm.Open("정원으로 이동하시겠습니까?", "몽이도 같이 나가요.\n언제든 다시 들어올 수 있어요.", "나가기", "더 있기", () => StartCoroutine(Move(false)));
        }

        private IEnumerator Move(bool enter)
        {
            if (moving) yield break;
            moving = true;
            mover.InputLocked = true;
            AudioManager.Play(SfxId.Door);
            yield return ui.Fade(1f, 0.35f);

            if (enter) Enter(); else Leave();
            Inside = enter;
            if (InsideChanged != null) InsideChanged();
            yield return null;      // 새 화면이 한 번 그려진 다음에 밝아져요

            yield return ui.Fade(0f, 0.45f);
            mover.InputLocked = false;
            moving = false;
        }

        private void Enter()
        {
            room.gameObject.SetActive(true);
            WalkMap.Current = roomMap;
            mover.Warp(room.position + DoorStand, 180f);
            mongi.Warp(roomMap.NearestFree(room.position + MongiStand), 180f);
            gardenFlags = cam.clearFlags;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = roomBackground;
            rig.EnterRoom(room.position);
        }

        private void Leave()
        {
            WalkMap.Current = gardenMap;
            mover.Warp(house.DoorStand, 180f);
            mongi.Warp(house.MongiStand, 180f);
            cam.clearFlags = gardenFlags;
            rig.LeaveRoom();
            room.gameObject.SetActive(false);
        }
    }
}
