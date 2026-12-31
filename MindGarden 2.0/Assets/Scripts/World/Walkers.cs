using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 정원을 걸어 다니는 친구들(내 캐릭터, 몽이, 반려동물)의 자리. 밭의 식물이 이것을 보고 옆으로 비켜요.
    public static class Walkers
    {
        private static readonly List<Transform> all = new List<Transform>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { all.Clear(); }

        public static void Add(Transform t) { if (!all.Contains(t)) all.Add(t); }
        public static void Remove(Transform t) { all.Remove(t); }

        /// <summary>이 자리에 선 것이 밀려나는 쪽과 세기 (0~1). 가까이 아무도 없으면 0</summary>
        public static Vector2 PushAt(Vector3 at, float reach)
        {
            Vector2 push = Vector2.zero;
            foreach (Transform t in all)
            {
                if (t == null) continue;
                Vector3 p = t.position;
                if (Mathf.Abs(p.y - at.y) > 0.8f) continue;
                Vector2 away = new Vector2(at.x - p.x, at.z - p.z);
                float d = away.magnitude;
                if (d >= reach) continue;
                if (d < 0.01f) away = new Vector2(t.right.x, t.right.z);        // 바로 위에 섰으면 걷는 쪽의 옆으로
                push += away.normalized * Mathf.SmoothStep(0f, 1f, (1f - d / reach) * 1.6f);
            }
            return Vector2.ClampMagnitude(push, 1f);
        }
    }
}
