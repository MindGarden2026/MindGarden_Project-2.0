using UnityEngine;

namespace MindGarden
{
    // 울타리 문 옆의 우편함
    //  - 내 정원: 누르면 받은 인사와 정원 소식을 읽어요. 읽지 않은 것이 있으면 깃발이 올라가고 하트 말풍선이 떠요 (개수는 보여 주지 않아요).
    //  - 친구 정원: 누르면 인사를 남겨요. 남기고 나면 깃발이 올라가요.
    public class Mailbox : MonoBehaviour
    {
        [SerializeField] private Transform flag;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private GuestbookUI book;
        [Tooltip("켜 두는 동안 새 인사를 살펴보는 간격 (분)")]
        [SerializeField] private float checkMinutes = 10f;

        private float nextCheck, angle = -90f;
        private bool posted;

        /// <summary>하트 말풍선이 뜨는 자리</summary>
        public Vector3 BubblePoint { get { return transform.position + Vector3.up * 0.95f; } }

        /// <summary>밑동 둘레에 풀을 비우는 자리</summary>
        public Rect GrassArea { get { return new Rect(transform.position.x - 0.19f, transform.position.z - 0.19f, 0.38f, 0.38f); } }

        private void OnEnable()
        {
            ServerConfig.Changed += CheckSoon;
            VisitController.Changed += OnVisit;
            book.Posted += OnPosted;
        }

        private void OnDisable()
        {
            ServerConfig.Changed -= CheckSoon;
            VisitController.Changed -= OnVisit;
            book.Posted -= OnPosted;
        }

        private void Start()
        {
            GrassMask.AddArea(GrassArea);
            CheckSoon();
        }

        private void CheckSoon() { nextCheck = Time.unscaledTime + 2f; }
        private void OnPosted() { posted = true; }

        private void OnVisit()
        {
            posted = false;
            angle = Raised ? 0f : -90f;
            if (!VisitController.Active) CheckSoon();
        }

        /// <summary>깃발이 올라가 있는지 (읽지 않은 인사나 소식, 내 편지가 있거나, 친구 정원에서 인사를 남긴 뒤)</summary>
        public bool Raised { get { return VisitController.Active ? posted : GuestbookServer.Instance.HasNew || NewsBoard.HasNew || Letters.HasNew; } }

        private void Update()
        {
            if (ServerConfig.UseServer && Time.unscaledTime >= nextCheck && !VisitController.Active)
            {
                nextCheck = Time.unscaledTime + checkMinutes * 60f;
                GuestbookServer.Instance.RefreshAsync();
            }
            angle = Mathf.MoveTowards(angle, Raised ? 0f : -90f, Time.deltaTime * 160f);
            flag.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }

        /// <summary>우편함을 눌렀으면 true. nearest보다 멀면 앞의 것이 먼저예요.</summary>
        public bool OnTap(Ray ray, float nearest)
        {
            float d;
            if (!new Bounds(transform.position + Vector3.up * 0.45f, new Vector3(0.5f, 0.95f, 0.5f)).IntersectRay(ray, out d) || d > nearest) return false;
            Vector3 at = transform.position;
            at.y = 0f;
            WalkMap map = WalkMap.Current;
            Vector3 stand = at - at.normalized * 0.6f;
            if (map != null) stand = map.NearestFree(map.Clamp(stand));
            mover.WalkTo(stand, at, Open);
            return true;
        }

        private void Open()
        {
            if (VisitController.Active) book.OpenWrite(); else book.OpenRead();
        }
    }
}
