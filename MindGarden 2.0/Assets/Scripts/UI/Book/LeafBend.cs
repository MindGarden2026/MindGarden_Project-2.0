using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 일기장 종이 위의 글자와 그림이 종이를 따라 휘게 해요.
    //  - ghost: 뒷면에 희미하게 비치는 글씨. 뒤집힌 부분만 보여요.
    public class LeafBend : BaseMeshEffect
    {
        [System.NonSerialized] public PageCurl curl;
        public RectTransform paper;
        public bool ghost;

        [System.NonSerialized] public int cells = 8;        // 그림은 이만큼 나눠야 부드럽게 휘어요. 종이처럼 큰 그림은 더 잘게

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || curl == null || paper == null) return;
            if (curl.Flat)
            {
                if (ghost) vh.Clear();
                return;
            }
            if ((graphic is Image || graphic is RawImage) && vh.currentVertCount == 4) Divide(vh, cells);

            Matrix4x4 go = paper.worldToLocalMatrix * transform.localToWorldMatrix, back = go.inverse;
            Vector2 origin = paper.rect.min;
            UIVertex v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                Vector2 p = (Vector2)go.MultiplyPoint3x4(v.position) - origin;
                float a;
                Vector2 at = curl.Map(p, out a);
                if (a <= 0f && !ghost) continue;
                v.position = back.MultiplyPoint3x4(at + origin);
                Color c = v.color;
                if (ghost) c.a *= a > 1.7f ? 0.07f : 0f;
                else c = a > 1.45f ? Color.clear : PageCurl.Shade(c, PageCurl.FrontLight(a));
                v.color = c;
                vh.SetUIVertex(v, i);
            }
        }

        private static void Divide(VertexHelper vh, int Cells)
        {
            UIVertex a = new UIVertex(), b = new UIVertex(), c = new UIVertex(), d = new UIVertex();
            vh.PopulateUIVertex(ref a, 0);      // 왼쪽 아래, 왼쪽 위, 오른쪽 위, 오른쪽 아래
            vh.PopulateUIVertex(ref b, 1);
            vh.PopulateUIVertex(ref c, 2);
            vh.PopulateUIVertex(ref d, 3);
            vh.Clear();
            for (int y = 0; y <= Cells; y++)
                for (int x = 0; x <= Cells; x++)
                {
                    float u = x / (float)Cells, w = y / (float)Cells;
                    UIVertex v = a;
                    v.position = Vector3.Lerp(Vector3.Lerp(a.position, d.position, u), Vector3.Lerp(b.position, c.position, u), w);
                    v.uv0 = Vector4.Lerp(Vector4.Lerp(a.uv0, d.uv0, u), Vector4.Lerp(b.uv0, c.uv0, u), w);
                    vh.AddVert(v);
                }
            for (int y = 0; y < Cells; y++)
                for (int x = 0; x < Cells; x++)
                {
                    int n = y * (Cells + 1) + x;
                    vh.AddTriangle(n, n + Cells + 1, n + Cells + 2);
                    vh.AddTriangle(n, n + Cells + 2, n + 1);
                }
        }
    }
}
