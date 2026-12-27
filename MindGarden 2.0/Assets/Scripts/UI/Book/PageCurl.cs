using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 종이 한 장이 말려 넘어가는 모양을 계산해요. (화면 없음)
    //  - 종이를 비스듬한 원통에 감아요. 접히는 자리가 오른쪽 아래 귀퉁이에서 왼쪽 책등까지 옮겨 가요.
    //  - 자리는 모두 종이 왼쪽 아래를 (0, 0)으로 한 값이에요.
    public class PageCurl
    {
        public const float HalfPi = 1.570796f, Pi = 3.141593f;
        private const float Lift = 0.00022f;        // 들린 만큼 눈에 가까워져서 커 보이는 정도

        public readonly float Width, Height;
        public float Turned { get; private set; }   // 0: 펼쳐져 있음, 1: 다 넘어감
        public float Radius { get; private set; }

        private float fold, dx = 1f, dy;

        public PageCurl(float width, float height)
        {
            Width = width;
            Height = height;
            Set(0f);
        }

        public bool Flat { get { return Turned <= 0f; } }

        public void Set(float turned)
        {
            Turned = Mathf.Clamp01(turned);
            fold = Width - Turned * (Width + 150f);
            float tilt = 0.59f * Mathf.Pow(1f - Turned, 1.4f) * Mathf.Min(1f, Turned * 9f);       // 처음에는 귀퉁이부터, 끝에서는 책등과 나란히
            dx = Mathf.Cos(tilt);
            dy = -Mathf.Sin(tilt);
            Radius = 34f + 78f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Pi * Turned)), 0.8f);
        }

        /// <summary>접히는 선에서 얼마나 떨어졌는지 (0보다 크면 들린 쪽)</summary>
        public float Along(Vector2 p) { return (p.x - fold) * dx + p.y * dy; }

        /// <summary>펼친 종이 위의 점이 지금 화면 어디에 있는지. angle은 종이가 휜 각도 (0 앞면, 90도에서 옆, 180도 뒤집힘)</summary>
        public Vector2 Map(Vector2 p, out float angle)
        {
            angle = 0f;
            if (Flat) return p;
            float s = Along(p);
            if (s <= 0f) return p;
            float to, high;
            if (s < Pi * Radius)
            {
                angle = s / Radius;
                to = Radius * Mathf.Sin(angle);
                high = Radius * (1f - Mathf.Cos(angle));
            }
            else
            {
                angle = Pi;
                to = Pi * Radius - s;
                high = 2f * Radius;
            }
            Vector2 q = p + new Vector2(dx, dy) * (to - s), middle = new Vector2(Width * 0.5f, Height * 0.5f);
            return middle + (q - middle) * (1f + high * Lift);
        }

        /// <summary>앞면의 밝기 (휠수록 어두워져요)</summary>
        public static float FrontLight(float a)
        {
            float sin = Mathf.Sin(a);
            return 1f - 0.05f * Mathf.Sin(a * 1.6f) - 0.24f * sin * sin * sin * sin;
        }

        /// <summary>뒷면의 밝기</summary>
        public static float BackLight(float a) { return 0.99f - 0.27f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 1.5f); }

        /// <summary>종이 색에 그늘을 입혀요. 잿빛이 아니라 따뜻한 갈색으로 어두워져요</summary>
        public static Color Shade(Color c, float light)
        {
            return new Color(c.r * Mathf.Pow(light, 0.82f), c.g * Mathf.Pow(light, 1.12f), c.b * Mathf.Pow(light, 1.5f), c.a);
        }

        // ---------- 조각내기 ----------

        private readonly List<Vector2> cutA = new List<Vector2>(), cutB = new List<Vector2>();

        /// <summary>네모 조각에서 접히는 선으로부터 from~to 사이만 남겨요. 돌려주는 목록은 다음에 부를 때 바뀌어요</summary>
        public List<Vector2> Slice(float left, float right, float from, float to)
        {
            cutA.Clear();
            cutA.Add(new Vector2(left, 0f));
            cutA.Add(new Vector2(left, Height));
            cutA.Add(new Vector2(right, Height));
            cutA.Add(new Vector2(right, 0f));
            Cut(cutA, cutB, from, 1f);
            Cut(cutB, cutA, to, -1f);
            return cutA;
        }

        private void Cut(List<Vector2> source, List<Vector2> result, float edge, float side)
        {
            result.Clear();
            for (int i = 0; i < source.Count; i++)
            {
                Vector2 a = source[i], b = source[(i + 1) % source.Count];
                float sa = (Along(a) - edge) * side, sb = (Along(b) - edge) * side;
                if (sa >= 0f) result.Add(a);
                if ((sa > 0f && sb < 0f) || (sa < 0f && sb > 0f)) result.Add(Vector2.Lerp(a, b, sa / (sa - sb)));
            }
        }
    }
}
