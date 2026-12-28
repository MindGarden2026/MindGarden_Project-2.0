using UnityEngine;

namespace MindGarden
{
    // 작은 풍차의 날개. 바람이 셀수록 빨리 돌아요.
    //  - 설정의 [움직임 줄이기]를 켜면 멈춰 있어요.
    public class WindmillBlades : MonoBehaviour
    {
        [Tooltip("바람이 거의 없을 때와 가장 셀 때의 빠르기 (1초에 도는 각도)")]
        [SerializeField] private float calm = 14f, strong = 110f;

        private float speed, angle;

        private void OnEnable()
        {
            speed = calm;
            // 풍차마다 날개가 멈춘 자리가 조금씩 달라요
            Vector3 p = transform.position;
            angle = Mathf.Repeat(p.x * 37f + p.z * 53f, 90f);
            Turn();
        }

        private void Update()
        {
            if (Accessibility.ReduceMotion) return;
            WindController wind = WindController.Instance;
            float power = wind != null ? Mathf.Clamp01(wind.Strength + wind.Gust * 0.5f) : 0.2f;
            speed = Mathf.Lerp(speed, Mathf.Lerp(calm, strong, power), 1f - Mathf.Exp(-0.8f * Time.deltaTime));    // 무거운 날개라 천천히 빨라져요
            angle = Mathf.Repeat(angle + speed * Time.deltaTime, 360f);
            Turn();
        }

        private void Turn() { transform.localRotation = Quaternion.Euler(0f, 0f, -angle); }
    }
}
