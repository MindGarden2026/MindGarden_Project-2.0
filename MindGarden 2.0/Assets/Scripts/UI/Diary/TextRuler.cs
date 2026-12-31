using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 글자의 줄 사이와 가운데를 재요. 공책의 줄 한가운데에 글이 오게 맞출 때 써요
    public static class TextRuler
    {
        private static readonly TextGenerator ruler = new TextGenerator();

        /// <summary>between: 줄과 줄 사이, center: 글 칸의 위에서 첫 줄 글자의 한가운데까지</summary>
        public static bool Measure(Text t, out float between, out float center)
        {
            const float room = 900f;
            const string sample = "가늘왜정\n가";
            between = center = 0f;
            TextGenerationSettings s = t.GetGenerationSettings(new Vector2(room, room));
            s.resizeTextForBestFit = false;
            s.fontSize = t.fontSize;
            s.textAnchor = TextAnchor.UpperLeft;
            s.horizontalOverflow = HorizontalWrapMode.Overflow;
            s.verticalOverflow = VerticalWrapMode.Overflow;
            ruler.Invalidate();
            if (!ruler.Populate(sample, s) || ruler.lineCount < 2 || ruler.vertexCount < 16) return false;
            float unit = Mathf.Max(0.01f, t.pixelsPerUnit), low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < 16; i++)
            {
                float y = ruler.verts[i].position.y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            between = (ruler.lines[0].topY - ruler.lines[1].topY) / unit;
            center = room * (1f - s.pivot.y) - (low + high) * 0.5f / unit;
            if (FontLook.IsHand(t.font)) center += t.fontSize * FontNudge.Down;
            return between > 1f;
        }

        /// <summary>줄 사이를 want로 맞춰요. center는 맞춘 뒤의 값이에요</summary>
        public static bool Fit(Text t, float want, out float center)
        {
            float between;
            if (!Measure(t, out between, out center)) return false;
            if (Mathf.Abs(between - want) < 0.05f) return true;
            t.lineSpacing *= want / between;
            return Measure(t, out between, out center);
        }

        /// <summary>이 크기로 적으면 칸에 몇 글자가 들어가는지</summary>
        public static int Room(Text t, string text, int size, float width, float height)
        {
            TextGenerationSettings s = t.GetGenerationSettings(new Vector2(width, height));
            s.resizeTextForBestFit = false;
            s.fontSize = FontLook.Scaled(t.font, size);
            s.textAnchor = TextAnchor.UpperLeft;
            s.horizontalOverflow = HorizontalWrapMode.Wrap;
            s.verticalOverflow = VerticalWrapMode.Truncate;
            ruler.Invalidate();
            return ruler.Populate(text, s) ? ruler.characterCountVisible : text.Length;
        }
    }
}
