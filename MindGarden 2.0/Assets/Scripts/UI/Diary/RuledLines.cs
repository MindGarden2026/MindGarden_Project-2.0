using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 공책의 줄. 첫 줄의 자리와 줄 사이를 글에 맞춰 정해 줘요 (DiaryWriteUI)
    [RequireComponent(typeof(CanvasRenderer))]
    public class RuledLines : MaskableGraphic
    {
        private float first = 60f, step = 60f;

        public void Set(float firstLine, float between)
        {
            if (Mathf.Abs(first - firstLine) < 0.1f && Mathf.Abs(step - between) < 0.1f) return;
            first = firstLine;
            step = Mathf.Max(10f, between);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            for (float y = r.yMax - first; y > r.yMin; y -= step)
            {
                int n = vh.currentVertCount;
                vh.AddVert(new Vector2(r.xMin, y - 1f), color, Vector2.zero);
                vh.AddVert(new Vector2(r.xMin, y + 1f), color, Vector2.zero);
                vh.AddVert(new Vector2(r.xMax, y + 1f), color, Vector2.zero);
                vh.AddVert(new Vector2(r.xMax, y - 1f), color, Vector2.zero);
                vh.AddTriangle(n, n + 1, n + 2);
                vh.AddTriangle(n, n + 2, n + 3);
            }
        }
    }
}
