using UnityEngine;

namespace MindGarden
{
    // 사진 찍기의 자세: 그냥 서기, 손 흔들기, 앉기. 카메라 쪽으로 돌아서는 것도 여기서 해요.
    //  - 대기 동작 위에 팔과 다리를 더 움직여서 만들어요 (PlayerActions, WalkRest와 같은 방법).
    //  - 앉으면 몽이도 옆에 같이 앉아요.
    public class PhotoPose : MonoBehaviour
    {
        public enum Kind { Stand, Wave, Sit }

        [SerializeField] private Animator animator;
        [SerializeField] private CompanionFollower mongi;

        // 캐릭터와 몽이가 땅에 앉을 때 내려가는 높이 (미터). 산책길 나무 아래 자리와 같아요
        private const float SitDrop = 0.17f, MongiDrop = 0.035f;

        private Transform legL, legR, shinL, shinR, armL, armR, foreL, foreR, handR, spine;
        private Transform body;
        private Vector3 bodyBase;
        private bool on, mongiSits, mongiHidden;
        private float wave, sit, waveTime;

        public Kind Now { get; set; }
        /// <summary>바라볼 방향 (월드, 도)</summary>
        public float Yaw { get; set; }
        /// <summary>몽이가 설 자리. null이면 몽이는 사진에 나오지 않아요</summary>
        public Vector3? MongiSpot { get; set; }
        /// <summary>앉은 정도 (0~1)</summary>
        public float Sitting { get { return Mathf.SmoothStep(0f, 1f, sit); } }

        private void Start()
        {
            body = animator.transform;
            bodyBase = body.localPosition;
            legL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            legR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            shinL = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            shinR = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            foreL = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            foreR = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            handR = animator.GetBoneTransform(HumanBodyBones.RightHand);
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
        }

        public void Begin(float yaw)
        {
            on = true;
            Yaw = yaw;
            Now = Kind.Stand;
            wave = sit = waveTime = 0f;
        }

        public void End()
        {
            if (!on) return;
            on = false;
            wave = sit = 0f;
            body.localPosition = bodyBase;
            MongiStand();
            mongi.PhotoSpot = null;
            ShowMongi(true);
        }

        private void ShowMongi(bool show)
        {
            if (mongiHidden == !show) return;
            mongiHidden = !show;
            foreach (Renderer r in mongi.GetComponentsInChildren<Renderer>(true)) r.enabled = show;
        }

        private void MongiStand()
        {
            if (!mongiSits) return;
            mongiSits = false;
            mongi.LeaveSeat(OnGround(mongi.transform.position));
        }

        private static Vector3 OnGround(Vector3 p)
        {
            p.y = WalkMap.Current != null ? WalkMap.Current.HeightAt(p) : 0f;
            return p;
        }

        private void Update()
        {
            if (!on) return;
            float dt = Time.deltaTime;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, Yaw, 0f), 420f * dt);
            wave = Mathf.MoveTowards(wave, Now == Kind.Wave ? 1f : 0f, dt / 0.3f);
            sit = Mathf.MoveTowards(sit, Now == Kind.Sit ? 1f : 0f, dt / 0.4f);
            waveTime = wave > 0f ? waveTime + dt : 0f;

            ShowMongi(MongiSpot.HasValue);
            mongi.PhotoSpot = MongiSpot;
            mongi.PhotoLook = mongi.transform.position + Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
            if (!MongiSpot.HasValue || Now != Kind.Sit) { MongiStand(); return; }
            Vector3 away = MongiSpot.Value - mongi.transform.position;
            away.y = 0f;
            if (mongiSits || away.magnitude > 0.2f) return;        // 옆자리까지 걸어온 다음에 앉아요
            mongiSits = true;
            mongi.SitAt(OnGround(mongi.transform.position) + Vector3.down * MongiDrop, Yaw, true);
        }

        private void LateUpdate()
        {
            if (!on) return;
            float k = Sitting;
            body.localPosition = bodyBase + Vector3.down * (SitDrop / Mathf.Max(0.01f, transform.lossyScale.y) * k);
            if (k > 0f)
            {
                Bend(legL, -86f * k);
                Bend(legR, -82f * k);
                Bend(shinL, 6f * k);
                Bend(shinR, 6f * k);
                Bend(spine, -7f * k);
                Bend(armL, -24f * k);
                Bend(armR, -24f * k);
                Bend(foreL, -34f * k);
                Bend(foreR, -34f * k);
            }

            float w = Mathf.SmoothStep(0f, 1f, wave);
            if (w <= 0f) return;
            // 오른팔을 옆으로 들고, 손을 좌우로 흔들어요. 움직임 줄이기를 켜면 든 채로 있어요
            float a = (44f + (Accessibility.ReduceMotion ? 0f : Mathf.Sin(waveTime * 7f) * 18f)) * Mathf.Deg2Rad;
            Aim(armR, foreR, new Vector3(0.93f, 0.34f, 0.12f), w);
            Aim(foreR, handR, new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0.12f), w);
        }

        // 뼈가 이쪽(캐릭터 기준)을 가리키게 돌려요
        private void Aim(Transform bone, Transform next, Vector3 to, float amount)
        {
            if (bone == null || next == null) return;
            Quaternion turn = Quaternion.FromToRotation(next.position - bone.position, transform.rotation * to);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, amount) * bone.rotation;
        }

        // 캐릭터의 오른쪽을 축으로 굽혀요 (- 앞으로 들기)
        private void Bend(Transform bone, float degrees)
        {
            if (bone != null) bone.Rotate(transform.right, degrees, Space.World);
        }
    }
}
