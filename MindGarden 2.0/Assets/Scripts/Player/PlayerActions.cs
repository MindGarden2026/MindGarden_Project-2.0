using System;
using UnityEngine;

namespace MindGarden
{
    // 내 캐릭터의 물주기·수확 동작.
    //  - 대기 동작 위에 허리와 팔을 더 움직여서 만들어요 (따로 만든 애니메이션이 없어도 돼요).
    //  - 물을 줄 때만 오른손에 물뿌리개가 나타나요.
    public class PlayerActions : MonoBehaviour
    {
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private Animator animator;
        [SerializeField] private GameObject canPrefab;
        [SerializeField] private GardenFx fx;
        [SerializeField] private AvatarLook look;
        [Tooltip("물뿌리개 크기 (캐릭터 키에 맞춰요)")]
        [SerializeField] private float canScale = 1f;
        [SerializeField] private float waterSeconds = 1.5f;
        [SerializeField] private float harvestSeconds = 1.0f;

        private static readonly Vector3 SpoutLocal = new Vector3(0f, -0.02f, 0.25f);    // 물뿌리개에서 물이 나오는 자리

        private Transform spine, chest, armR, foreR, handR, armL, foreL;
        private GameObject can;
        private bool playing, watering, hitDone;
        private float time, length, dropTimer;
        private Vector3 target;
        private Action onHit;

        public bool IsPlaying { get { return playing; } }

        private void Start()
        {
            if (animator != null && animator.isHuman)
            {
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                foreR = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
                armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                foreL = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            }
            if (canPrefab != null)
            {
                can = Instantiate(canPrefab, transform);
                can.transform.localScale *= canScale;
                can.SetActive(false);
            }
        }

        private void OnDisable()
        {
            if (playing) Finish();
        }

        /// <summary>물주기 동작. 물이 닿을 때 hit을 불러요.</summary>
        public void Water(Vector3 at, Action hit) { Begin(true, waterSeconds, at, hit); }

        /// <summary>수확 동작. 손이 닿을 때 hit을 불러요.</summary>
        public void Harvest(Vector3 at, Action hit) { Begin(false, harvestSeconds, at, hit); }

        private void Begin(bool water, float seconds, Vector3 at, Action hit)
        {
            if (playing) return;
            playing = true;
            watering = water;
            length = seconds;
            target = at;
            onHit = hit;
            hitDone = false;
            time = 0f;
            dropTimer = 0f;
            mover.Busy = true;
            if (can != null) can.SetActive(water);
            if (look != null) look.HandHidden = true;       // 손에 든 꽃이나 바구니는 잠깐 치워요
        }

        private void Finish()
        {
            playing = false;
            onHit = null;
            if (mover != null) mover.Busy = false;
            if (can != null) can.SetActive(false);
            if (look != null) look.HandHidden = false;
        }

        private void LateUpdate()
        {
            if (!playing) return;
            time += Time.deltaTime;
            float k = Mathf.Clamp01(time / length);

            Vector3 look = target - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look, Vector3.up), 540f * Time.deltaTime);

            // 0 → 1 → 0 으로 부드럽게 (앞 25%에 들고, 뒤 25%에 내려요)
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Min(k, 1f - k) * 4f);
            if (watering)
            {
                Bend(spine, 9f * w);
                Bend(armR, -66f * w);
                Bend(foreR, -10f * w);
                HoldCan(w);
            }
            else
            {
                Bend(spine, 30f * w);
                Bend(chest, 14f * w);
                Bend(armR, -52f * w);
                Bend(armL, -52f * w);
                Bend(foreR, -14f * w);
                Bend(foreL, -14f * w);
            }

            if (!hitDone && k >= (watering ? 0.6f : 0.5f))
            {
                hitDone = true;
                if (onHit != null) onHit();
            }
            if (k >= 1f) Finish();
        }

        // 캐릭터의 오른쪽을 축으로 앞뒤로 굽혀요 (+ 앞으로 숙이기, - 팔 들기)
        private void Bend(Transform bone, float degrees)
        {
            if (bone != null) bone.Rotate(transform.right, degrees, Space.World);
        }

        private void HoldCan(float w)
        {
            if (can == null) return;
            Vector3 hand = handR != null ? handR.position : transform.position + Vector3.up * 0.9f + transform.forward * 0.3f;
            float tilt = 42f * Mathf.SmoothStep(0f, 1f, (w - 0.5f) * 2f);     // 팔을 든 다음 기울여요
            can.transform.SetPositionAndRotation(hand, transform.rotation * Quaternion.Euler(tilt, 0f, 0f));

            if (fx == null || tilt < 25f) return;
            dropTimer += Time.deltaTime;
            while (dropTimer > 0.035f)
            {
                dropTimer -= 0.035f;
                Vector2 spread = UnityEngine.Random.insideUnitCircle * 0.16f;
                fx.Water(can.transform.TransformPoint(SpoutLocal), target + new Vector3(spread.x, 0.1f, spread.y), 2);
            }
        }
    }
}
