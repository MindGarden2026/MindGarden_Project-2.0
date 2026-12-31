using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 고른 것을 둘러싸는 점선
    [RequireComponent(typeof(CanvasRenderer))]
    public class DashFrame : MaskableGraphic
    {
        private const float Dash = 16f, Gap = 11f, Thick = 5f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            Side(vh, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin));
            Side(vh, new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax));
            Side(vh, new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax));
            Side(vh, new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin));
        }

        private void Side(VertexHelper vh, Vector2 a, Vector2 b)
        {
            float length = (b - a).magnitude;
            if (length < 1f) return;
            Vector2 along = (b - a) / length, side = new Vector2(-along.y, along.x) * (Thick * 0.5f);
            int count = Mathf.Max(1, Mathf.RoundToInt(length / (Dash + Gap)));
            float step = length / count;
            for (int i = 0; i < count; i++)
            {
                Vector2 p = a + along * (i * step + step * 0.2f), q = p + along * (step * 0.6f);
                int n = vh.currentVertCount;
                vh.AddVert(p - side, color, Vector2.zero);
                vh.AddVert(p + side, color, Vector2.zero);
                vh.AddVert(q + side, color, Vector2.zero);
                vh.AddVert(q - side, color, Vector2.zero);
                vh.AddTriangle(n, n + 1, n + 2);
                vh.AddTriangle(n, n + 2, n + 3);
            }
        }
    }
}
