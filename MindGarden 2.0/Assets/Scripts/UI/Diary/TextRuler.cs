using System.Collections.Generic;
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

        /// <summary>글의 from부터 count글자가 놓인 자리들 (칸의 왼쪽 위에서부터 x, y, 너비, 높이). 줄이 바뀌면 여러 개예요</summary>
        public static List<Rect> Boxes(Text t, int from, int count)
        {
            List<Rect> all = new List<Rect>();
            Vector2 size = t.rectTransform.rect.size;
            TextGenerationSettings s = t.GetGenerationSettings(size);
            ruler.Invalidate();
            if (!ruler.Populate(t.text, s)) return all;
            float unit = Mathf.Max(0.01f, t.pixelsPerUnit), left = -size.x * s.pivot.x, top = size.y * (1f - s.pivot.y), down = FontLook.IsHand(t.font) ? t.fontSize * FontNudge.Down : 0f;
            for (int l = 0; l < ruler.lineCount; l++)
            {
                int start = ruler.lines[l].startCharIdx, end = l + 1 < ruler.lineCount ? ruler.lines[l + 1].startCharIdx : ruler.characterCountVisible;
                int a = Mathf.Max(from, start), b = Mathf.Min(from + count, end);
                if (a >= b || b > ruler.characters.Count) continue;
                float x = ruler.characters[a].cursorPos.x / unit, w = (ruler.characters[b - 1].cursorPos.x + ruler.characters[b - 1].charWidth) / unit - x;
                all.Add(new Rect(x - left, top - ruler.lines[l].topY / unit + down, w, ruler.lines[l].height / unit));
            }
            return all;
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
