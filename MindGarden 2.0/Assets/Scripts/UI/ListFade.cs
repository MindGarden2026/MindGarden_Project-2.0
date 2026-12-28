using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 넘기는 목록의 끝을 부드럽게 흐려요. 넘길 것이 남은 쪽만 흐려지고, 끝에 닿으면 또렷해져요.
    //  - 목록 밖으로 나간 칸은 RectMask2D가 잘라 줘요. 여기서는 그 가장자리만 다듬어요.
    public class ListFade : MonoBehaviour
    {
        private const int Soft = 30;

        private ScrollRect scroll;
        private RectMask2D mask;
        private RectTransform view;

        public static void Add(ScrollRect scroll, RectMask2D mask)
        {
            ListFade f = mask.gameObject.AddComponent<ListFade>();
            f.scroll = scroll;
            f.mask = mask;
            f.view = (RectTransform)mask.transform;
        }

        private void LateUpdate()
        {
            RectTransform page = scroll.content;
            if (page == null) return;
            Vector2Int soft = new Vector2Int(scroll.horizontal ? Soft : 0, scroll.vertical ? Soft : 0);
            if (mask.softness != soft) mask.softness = soft;

            // 가려진 길이: 왼쪽, 아래, 오른쪽, 위. 가려진 것이 없으면 흐린 띠를 목록 바깥으로 밀어내요
            Rect v = view.rect, p = page.rect;
            Vector3 at = page.localPosition;
            Vector4 pad = new Vector4(
                Edge(scroll.horizontal, v.xMin - (at.x + p.xMin)), Edge(scroll.vertical, v.yMin - (at.y + p.yMin)),
                Edge(scroll.horizontal, at.x + p.xMax - v.xMax), Edge(scroll.vertical, at.y + p.yMax - v.yMax));
            if ((mask.padding - pad).sqrMagnitude > 0.01f) mask.padding = pad;
        }

        private static float Edge(bool on, float hidden) { return on ? Mathf.Clamp(hidden, 0f, Soft) - Soft : 0f; }
    }
}
