using UnityEngine;

namespace MindGarden
{
    // 방 가구의 움직이는 조각: 시계추, 음반, 물고기
    //  - 설정의 [움직임 줄이기]를 켜면 그 자리에 멈춰 있어요.
    public class FurnitureMotion : MonoBehaviour
    {
        public enum Kind { Swing = 0, Spin = 1, Swim = 2 }

        [SerializeField] private Kind kind;
        [Tooltip("시계추: 한 번 오가는 시간(초) / 음반: 1초에 도는 각도 / 물고기: 한 바퀴 도는 시간(초, 음수면 반대로)")]
        [SerializeField] private float pace = 2f;
        [Tooltip("시계추: 기울어지는 각도")]
        [SerializeField] private float angle = 6f;
        [Tooltip("물고기: 헤엄치는 타원의 크기와 위아래로 움직이는 폭 (미터)")]
        [SerializeField] private Vector3 swim = new Vector3(0.11f, 0.012f, 0.05f);
        [Tooltip("시작하는 자리 (0~1)")]
        [SerializeField] private float start;

        private Vector3 home;
        private float time;

        /// <summary>장면을 만들 때 한 번 정해요</summary>
        public void Set(Kind kind, float pace, float angle, Vector3 swim, float start)
        {
            this.kind = kind;
            this.pace = pace;
            this.angle = angle;
            this.swim = swim;
            this.start = start;
        }

        private void Awake()
        {
            home = transform.localPosition;
            Pose();
        }

        private void Update()
        {
            if (Accessibility.ReduceMotion) return;
            time += Time.deltaTime;
            Pose();
        }

        private void Pose()
        {
            if (kind == Kind.Swing)
            {
                float a = Mathf.Sin((time / pace + start) * Mathf.PI * 2f) * angle;
                transform.localRotation = Quaternion.Euler(0f, 0f, a);
            }
            else if (kind == Kind.Spin) transform.localRotation = Quaternion.Euler(0f, Mathf.Repeat(time * pace, 360f), 0f);
            else
            {
                // 타원을 따라 돌면서 가는 쪽을 봐요. 모델의 머리는 -X 쪽이에요
                float t = (time / pace + start) * Mathf.PI * 2f, way = pace < 0f ? -1f : 1f;
                Vector3 go = new Vector3(-Mathf.Sin(t) * swim.x, 0f, Mathf.Cos(t) * swim.z) * way;
                transform.localPosition = home + new Vector3(Mathf.Cos(t) * swim.x, Mathf.Sin(t * 1.7f + start * 9f) * swim.y, Mathf.Sin(t) * swim.z);
                float wiggle = Mathf.Sin(time * 7f + start * 20f) * 7f;
                transform.localRotation = Quaternion.LookRotation(go) * Quaternion.Euler(0f, 90f + wiggle, 0f);
            }
        }
    }
}
