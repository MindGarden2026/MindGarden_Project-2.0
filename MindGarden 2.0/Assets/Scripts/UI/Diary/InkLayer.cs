using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 손글씨와 그림. 선마다 띠 모양의 면을 만들어 그려요.
    //  - 그림 한 장(MG_Diary_Ink)에 펜 세 가지의 결이 위에서부터 연필, 크레용, 형광펜 순서로 들어 있어요. 옆으로는 되풀이돼요.
    //  - 자리는 종이 왼쪽 위가 (0, 0)이고 아래로 갈수록 커져요.
    [RequireComponent(typeof(CanvasRenderer))]
    public class InkLayer : MaskableGraphic
    {
        public Texture ink;
        public override Texture mainTexture { get { return ink != null ? ink : base.mainTexture; } }

        private const float Repeat = 260f;      // 결이 되풀이되는 길이
        private const int MostVerts = 60000, Round = 10;

        private List<DiaryStroke> strokes = new List<DiaryStroke>();
        private readonly List<Vector2> path = new List<Vector2>();

        public void Show(List<DiaryStroke> list)
        {
            strokes = list;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            Vector2 origin = new Vector2(r.xMin, r.yMax);
            // 형광펜은 글씨를 덮지 않게 먼저 그려요
            foreach (DiaryStroke s in strokes) if (s.pen == DiaryStroke.Marker) Draw(vh, s, origin);
            foreach (DiaryStroke s in strokes) if (s.pen != DiaryStroke.Marker) Draw(vh, s, origin);
        }

        private void Draw(VertexHelper vh, DiaryStroke s, Vector2 origin)
        {
            if (vh.currentVertCount > MostVerts) return;
            Smooth(s);
            Color c = s.Color * color;
            float half = s.width * 0.5f, top = 1f - s.pen / 3f - 0.004f, low = 1f - (s.pen + 1) / 3f + 0.004f, mid = (top + low) * 0.5f;
            if (s.pen == DiaryStroke.Marker) c.a *= 0.42f;
            else { Dot(vh, path[0], half, c, origin, mid, top); if (path.Count > 1) Dot(vh, path[path.Count - 1], half, c, origin, mid, top); }
            if (path.Count < 2)
            {
                if (s.pen == DiaryStroke.Marker) Dot(vh, path[0], half, c, origin, mid, top);
                return;
            }

            float along = 0f;
            int before = -1;
            for (int i = 0; i < path.Count; i++)
            {
                Vector2 a = path[Mathf.Max(0, i - 1)], p = path[i], b = path[Mathf.Min(path.Count - 1, i + 1)];
                Vector2 d1 = (p - a).normalized, d2 = (b - p).normalized, d = (d1 + d2).normalized;
                if (i == 0) d = d2; else if (i == path.Count - 1) d = d1;
                if (d.sqrMagnitude < 0.01f) d = d1;
                Vector2 side = new Vector2(-d.y, d.x) * half;
                if (i > 0) along += (p - a).magnitude;
                // 급하게 꺾인 곳은 둥글게 메워요
                if (i > 0 && i < path.Count - 1 && s.pen != DiaryStroke.Marker && Vector2.Dot(d1, d2) < 0.75f) Dot(vh, p, half, c, origin, mid, top);
                int n = vh.currentVertCount;
                Put(vh, p + side, c, origin, along / Repeat, top);
                Put(vh, p - side, c, origin, along / Repeat, low);
                if (before >= 0)
                {
                    vh.AddTriangle(before, before + 1, n + 1);
                    vh.AddTriangle(before, n + 1, n);
                }
                before = n;
            }
        }

        // 손가락이 지나간 점들 사이를 부드럽게 이어요
        private void Smooth(DiaryStroke s)
        {
            path.Clear();
            int count = s.points.Count / 2;
            if (count == 0) { path.Add(Vector2.zero); return; }
            path.Add(s.At(0));
            if (count == 1) return;
            for (int i = 1; i < count - 1; i++)
            {
                Vector2 a = (s.At(i - 1) + s.At(i)) * 0.5f, m = s.At(i), b = (m + s.At(i + 1)) * 0.5f;
                int parts = Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude / 9f), 1, 5);
                for (int k = i == 1 ? 0 : 1; k <= parts; k++)
                {
                    float t = k / (float)parts;
                    path.Add(Vector2.Lerp(Vector2.Lerp(a, m, t), Vector2.Lerp(m, b, t), t));
                }
            }
            path.Add(s.At(count - 1));
        }

        private static void Dot(VertexHelper vh, Vector2 p, float half, Color c, Vector2 origin, float mid, float edge)
        {
            int n = vh.currentVertCount;
            Put(vh, p, c, origin, 0.5f, mid);
            for (int i = 0; i < Round; i++)
            {
                float a = i * Mathf.PI * 2f / Round;
                Put(vh, p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * half, c, origin, 0.5f + 0.06f * Mathf.Cos(a), edge);
            }
            for (int i = 0; i < Round; i++) vh.AddTriangle(n, n + 1 + i, n + 1 + (i + 1) % Round);
        }

        private static void Put(VertexHelper vh, Vector2 p, Color c, Vector2 origin, float u, float v) { vh.AddVert(new Vector3(origin.x + p.x, origin.y - p.y), c, new Vector2(u, v)); }
    }
}
