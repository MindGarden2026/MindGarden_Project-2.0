using UnityEngine;

namespace MindGarden
{
    // 정원에서 맞아 주는 친구의 캐릭터 (친구가 지금 접속해 있다는 뜻은 아니에요)
    //  - 내가 다가가면 이쪽을 보고, 처음 만났을 때와 누를 때마다 손을 흔들어요.
    public class VisitFriend : MonoBehaviour
    {
        [SerializeField] private AvatarLook look;
        [SerializeField] private Animator animator;
        [SerializeField] private Transform player;

        private const float WaveSeconds = 2.2f;

        private Transform arm, fore, hand;
        private float wave, home;
        private bool greeted, posing;
        private Vector3 before;
        private Quaternion beforeTurn;
        private float poseYaw;

        /// <summary>이름표가 뜨는 자리</summary>
        public Vector3 SignPoint { get { return transform.position + Vector3.up * 1.0f; } }

        private void Awake()
        {
            if (animator == null || !animator.isHuman) return;
            arm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            fore = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        public void Stand(PublicLook wear, ShopCatalog catalog, Vector3 at, float yaw)
        {
            gameObject.SetActive(true);
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            home = yaw;
            wave = 0f;
            greeted = posing = false;
            look.Show(slot => Pick(wear, catalog, slot));
        }

        // 친구가 고른 것. 목록에 없으면 꼭 있어야 하는 부위만 처음 차림으로 채워요
        private static ShopItem Pick(PublicLook wear, ShopCatalog catalog, AvatarSlot slot)
        {
            if (wear != null && wear.items != null)
                foreach (PublicAppearanceEntry e in wear.items)
                {
                    if (e == null || e.slot != (int)slot) continue;
                    ShopItem item = catalog.Find(e.id);
                    if (item != null && item.kind == ShopItemKind.Avatar && item.slot == slot) return item;
                }
            if (slot != AvatarSlot.Skin && slot != AvatarSlot.Top && slot != AvatarSlot.Hair && slot != AvatarSlot.HairColor) return null;
            ShopItem first = null;
            foreach (ShopItem item in catalog.GetAvatarItems(slot))
            {
                if (item.equipAtStart) return item;
                if (first == null) first = item;
            }
            return first;
        }

        public bool Hit(Ray ray, out float distance)
        {
            return new Bounds(transform.position + Vector3.up * 0.45f, new Vector3(0.55f, 0.95f, 0.55f)).IntersectRay(ray, out distance);
        }

        public void Wave()
        {
            if (wave <= 0f) wave = WaveSeconds;
        }

        /// <summary>사진을 찍는 동안 내 옆에 서요. null이면 원래 자리로 돌아가요</summary>
        public void Pose(Vector3? at, float yaw)
        {
            poseYaw = yaw;
            if (at.HasValue == posing) return;
            if (at.HasValue)
            {
                before = transform.position;
                beforeTurn = transform.rotation;
                transform.SetPositionAndRotation(at.Value, Quaternion.Euler(0f, yaw, 0f));
            }
            else transform.SetPositionAndRotation(before, beforeTurn);
            posing = at.HasValue;
        }

        private void Update()
        {
            if (posing)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, poseYaw, 0f), 420f * Time.deltaTime);
                return;
            }
            Vector3 to = player.position - transform.position;
            to.y = 0f;
            bool close = to.magnitude < 3.2f;
            Quaternion want = close && to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to) : Quaternion.Euler(0f, home, 0f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 200f * Time.deltaTime);
            if (greeted || !close) return;
            greeted = true;
            Wave();
        }

        // 걷기 동작이 정해진 다음에 오른팔만 들어서 흔들어요
        private void LateUpdate()
        {
            if (wave <= 0f || arm == null || fore == null || hand == null) return;
            wave -= Time.deltaTime;
            float t = WaveSeconds - wave;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(t / 0.35f, wave / 0.4f)));
            float sway = Accessibility.ReduceMotion ? 0f : Mathf.Sin(t * 9f) * 0.42f;
            Vector3 right = transform.right, up = Vector3.up, ahead = transform.forward;
            Aim(arm, fore, right * 0.92f + up * 0.30f + ahead * 0.15f, w);
            Aim(fore, hand, up + right * (0.20f + sway) + ahead * 0.12f, w);
        }

        // 뼈가 끝(tip) 쪽으로 뻗은 방향을 want로 돌려요
        private static void Aim(Transform bone, Transform tip, Vector3 want, float weight)
        {
            Quaternion turn = Quaternion.FromToRotation(tip.position - bone.position, want);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
        }
    }
}
