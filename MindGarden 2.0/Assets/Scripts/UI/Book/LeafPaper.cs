using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 일기장 종이 그림. PageCurl의 모양대로 휘어요.
    //  - Front: 앞면과 테두리 선, 책등 쪽 그늘
    //  - Back: 말려 올라온 뒷면과, 그 아래에 지는 그림자
    //  - Under: 아래 장에 지는 그림자
    [RequireComponent(typeof(CanvasRenderer))]      // 없으면 종이가 그려지지 않아요
    public class LeafPaper : MaskableGraphic
    {
        public enum Part { Front, Back, Under }

        public Part part;
        [System.NonSerialized] public PageCurl curl;

        private static readonly Color Paper = new Color(1f, 0.965f, 0.89f), PaperBack = new Color(0.955f, 0.905f, 0.80f);
        private static readonly Color Ink = new Color(0.80f, 0.66f, 0.48f, 0.75f), Dark = new Color(0.31f, 0.20f, 0.12f);
        private const int Bends = 10;               // 90도를 이만큼 나눠 휘어요
        private const float Inset = 34f, Corner = 24f;

        private readonly List<Vector2> shape = new List<Vector2>();
        private readonly List<float> reach = new List<float>();
        private Vector2 origin;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (curl == null) return;
            origin = rectTransform.rect.min;
            if (part == Part.Front) Front(vh);
            else if (!curl.Flat && curl.Turned < 1f)
            {
                if (part == Part.Back) Back(vh); else Under(vh);
            }
        }

        // ---------- 앞면 ----------

        private void Front(VertexHelper vh)
        {
            const float far = 10000f;
            float step = PageCurl.HalfPi * curl.Radius / Bends;
            if (curl.Flat) Strip(vh, 0f, curl.Width, -far, far, false);
            else
            {
                Strip(vh, 0f, curl.Width, -far, 0f, false);
                for (int i = 0; i < Bends; i++) Strip(vh, 0f, curl.Width, i * step, (i + 1) * step, false);
            }

            // 책등 쪽 그늘
            const float wide = 90f;
            for (int i = 0; i < 5; i++)
            {
                List<Vector2> p = curl.Slice(i * wide / 5f, (i + 1) * wide / 5f, -far, curl.Flat ? far : 0f);
                Fan(vh, p, q => { float k = 1f - q.x / wide; return With(Dark, 0.2f * k * k); });
            }

            Border(vh);
        }

        // 안쪽의 가는 테두리 선
        private void Border(VertexHelper vh)
        {
            float w = curl.Width, h = curl.Height;
            shape.Clear();
            Arc(new Vector2(w - Inset - Corner, h - Inset - Corner), 0f);
            Arc(new Vector2(Inset + Corner, h - Inset - Corner), 90f);
            Arc(new Vector2(Inset + Corner, Inset + Corner), 180f);
            Arc(new Vector2(w - Inset - Corner, Inset + Corner), 270f);
            for (int i = 0; i < shape.Count; i++)
            {
                Vector2 a = shape[i], b = shape[(i + 1) % shape.Count], along = b - a;
                int parts = Mathf.Max(1, Mathf.CeilToInt(along.magnitude / 30f));
                Vector2 side = new Vector2(-along.y, along.x).normalized * 1.4f;
                for (int k = 0; k < parts; k++)
                {
                    Vector2 p = a + along * (k / (float)parts), q = a + along * ((k + 1) / (float)parts);
                    int n = vh.currentVertCount;
                    Line(vh, p - side);
                    Line(vh, p + side);
                    Line(vh, q + side);
                    Line(vh, q - side);
                    vh.AddTriangle(n, n + 1, n + 2);
                    vh.AddTriangle(n, n + 2, n + 3);
                }
            }
        }

        private void Arc(Vector2 center, float from)
        {
            for (int i = 0; i <= 5; i++)
            {
                float a = (from + i * 18f) * 0.0174533f;
                shape.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Corner);
            }
        }

        private void Line(VertexHelper vh, Vector2 p)
        {
            float a;
            Vector2 at = curl.Map(p, out a);
            Put(vh, at, a > 1.45f ? Color.clear : PageCurl.Shade(Ink, PageCurl.FrontLight(a)));
        }

        // ---------- 뒷면 ----------

        private void Back(VertexHelper vh)
        {
            const float far = 10000f;
            float quarter = PageCurl.HalfPi * curl.Radius, step = quarter / Bends;

            // 말린 종이가 아래에 지는 그림자. 가장자리로 갈수록 옅어져요
            // 접힌 자리에 가까울수록 종이가 붙어 있어서 그림자도 좁아져요
            shape.Clear();
            reach.Clear();
            foreach (Vector2 p in curl.Slice(0f, curl.Width, quarter, far))
            {
                float a;
                float k = Mathf.Clamp01((curl.Along(p) - quarter) / quarter);
                shape.Add(curl.Map(p, out a) + new Vector2(-8f, -13f) * k);
                reach.Add(k);
            }
            Soft(vh, shape, 40f, 0.26f * Mathf.Clamp01(curl.Turned * 6f));

            for (int i = 0; i < Bends; i++) Strip(vh, 0f, curl.Width, quarter + i * step, quarter + (i + 1) * step, true);
            Strip(vh, 0f, curl.Width, quarter * 2f, far, true);
        }

        // 볼록한 조각을 채우고 둘레를 width만큼 부드럽게 흐려요
        private void Soft(VertexHelper vh, List<Vector2> p, float width, float alpha)
        {
            if (p.Count < 3) return;
            float area = 0f;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                area += a.x * b.y - b.x * a.y;
            }
            if (Mathf.Abs(area) < 1f) return;
            float side = area > 0f ? 1f : -1f;
            Color full = With(Dark, alpha), none = With(Dark, 0f);
            Fan(vh, p, q => full);
            Vector2 before = Out(p[p.Count - 1], p[0], side) * width;      // 앞 변의 바깥쪽
            for (int i = 0; i < p.Count; i++)
            {
                int j = (i + 1) % p.Count;
                Vector2 a = p[i], b = p[j], o = Out(a, b, side) * width;
                int n = vh.currentVertCount;
                Put(vh, a, full);
                Put(vh, a + o * reach[i], none);
                Put(vh, b + o * reach[j], none);
                Put(vh, b, full);
                Put(vh, a + before * reach[i], none);
                vh.AddTriangle(n, n + 1, n + 2);
                vh.AddTriangle(n, n + 2, n + 3);
                vh.AddTriangle(n, n + 4, n + 1);        // 모서리
                before = o;
            }
        }

        private static Vector2 Out(Vector2 a, Vector2 b, float side)
        {
            Vector2 d = b - a;
            return d.sqrMagnitude < 0.01f ? Vector2.zero : new Vector2(d.y, -d.x).normalized * side;
        }

        // ---------- 아래 장의 그림자 ----------

        private void Under(VertexHelper vh)
        {
            float r = curl.Radius, strong = 0.42f * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(PageCurl.Pi * curl.Turned)));
            const int parts = 8;
            for (int i = 0; i < parts; i++)
            {
                List<Vector2> p = curl.Slice(0f, curl.Width, i * 3.2f * r / parts, (i + 1) * 3.2f * r / parts);
                Fan(vh, p, q =>
                {
                    float k = Mathf.Clamp01(1f - (curl.Along(q) - 0.6f * r) / (2.6f * r));
                    return With(Dark, strong * k * k);
                });
            }
        }

        // ---------- 도구 ----------

        private static Color With(Color c, float alpha) { return new Color(c.r, c.g, c.b, alpha); }

        private void Put(VertexHelper vh, Vector2 p, Color c) { vh.AddVert(origin + p, c * color, Vector2.zero); }

        private void Fan(VertexHelper vh, List<Vector2> p, System.Func<Vector2, Color> tint)
        {
            if (p.Count < 3) return;
            int n = vh.currentVertCount;
            foreach (Vector2 q in p) Put(vh, q, tint(q));
            for (int i = 2; i < p.Count; i++) vh.AddTriangle(n, n + i - 1, n + i);
        }

        private void Strip(VertexHelper vh, float left, float right, float from, float to, bool back)
        {
            List<Vector2> p = curl.Slice(left, right, from, to);
            if (p.Count < 3) return;
            int n = vh.currentVertCount;
            foreach (Vector2 q in p)
            {
                float a;
                Vector2 at = curl.Map(q, out a);
                Put(vh, at, back ? PageCurl.Shade(PaperBack, PageCurl.BackLight(a)) : PageCurl.Shade(Paper, PageCurl.FrontLight(a)));
            }
            for (int i = 2; i < p.Count; i++) vh.AddTriangle(n, n + i - 1, n + i);
        }
    }
}
