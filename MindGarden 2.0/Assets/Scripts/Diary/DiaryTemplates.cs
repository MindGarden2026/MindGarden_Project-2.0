using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 꾸미기 본보기: 종이와 스티커, 글과 사진의 자리를 한 번에 놓아 줘요.
    //  - 갖지 못한 말린 꽃과 산책 물건은 가진 꽃이나 처음부터 있는 스티커로 바꿔 놓아요.
    //  - 이미 붙인 사진은 새 자리에 차례대로 들어가요.
    //  - 더하려면 All 목록에 하나를 더하면 돼요. 사진 자리는 세 개까지예요.
    public class DiaryTemplate
    {
        public string name, paper;
        public float textTop = DiaryPage.TextTop;
        public bool noWords;
        public DiaryItem[] items;

        // 사진 자리 (테두리를 뺀 사진의 너비와 높이)
        private static DiaryItem Slot(float x, float y, float w, float h, float angle, string tape)
        {
            return new DiaryItem { kind = DiaryItem.Slot, id = "slot", x = x, y = y, size = w + 32f, aspect = (h + 32f) / (w + 32f), angle = angle, tape = tape };
        }

        // size: 긴 쪽의 길이. 놓을 때 너비로 바꿔요
        private static DiaryItem Pic(int kind, string id, float x, float y, float size, float angle = 0f) { return new DiaryItem { kind = kind, id = id, x = x, y = y, size = size, angle = angle }; }
        private static DiaryItem S(string id, float x, float y, float size, float angle = 0f) { return Pic(DiaryItem.Sticker, id, x, y, size, angle); }
        private static DiaryItem F(string id, float x, float y, float size, float angle = 0f) { return Pic(DiaryItem.Flower, id, x, y, size, angle); }
        private static DiaryItem W(string text, float x, float y, float width, float font) { return new DiaryItem { kind = DiaryItem.Words, id = "words", text = text, x = x, y = y, size = width, font = font }; }

        public static readonly DiaryTemplate[] All =
        {
            new DiaryTemplate { name = "사진 한 장", paper = "line", textTop = 860f, items = new[]
            { Slot(460f, 480f, 620f, 460f, -2f, "dot"), F("tulip", 808f, 740f, 220f, -14f), S("Heart", 150f, 740f, 90f, 10f) } },
            new DiaryTemplate { name = "숲 산책", paper = "kraft", textTop = 862f, items = new[]
            { Slot(290f, 460f, 350f, 420f, 3f, "plain"), Slot(650f, 560f, 370f, 280f, -4f, "check"), F("dandelion", 760f, 300f, 210f, 12f), F("lavender", 790f, 1000f, 250f, -20f), S("acorn", 600f, 1085f, 100f) } },
            new DiaryTemplate { name = "하루 세 번", paper = "grid", noWords = true, items = new[]
            {
                Slot(270f, 340f, 340f, 220f, -2f, "stripe"), Slot(270f, 610f, 340f, 220f, 2f, "dot"), Slot(270f, 880f, 340f, 220f, -1f, "flower"),
                W("아침", 670f, 290f, 320f, 42f), W("낮", 670f, 560f, 320f, 42f), W("저녁", 670f, 830f, 320f, 42f),
                S("Sun", 800f, 285f, 84f), S("Cloud", 800f, 555f, 84f), S("Moon", 800f, 825f, 84f),
            } },
            new DiaryTemplate { name = "고요한 밤", paper = "night", textTop = 880f, items = new[]
            { Slot(460f, 500f, 480f, 480f, 3f, "star"), S("Moon", 150f, 800f, 110f, -10f), S("Star", 790f, 810f, 90f, 14f), F("moon_rose", 790f, 1020f, 230f, -12f) } },
            new DiaryTemplate { name = "꽃잎 모음", paper = "flower", textTop = 850f, items = new[]
            {
                F("tulip", 210f, 370f, 230f, -8f), F("cosmos", 460f, 370f, 230f, 4f), F("lavender", 710f, 370f, 230f, 10f),
                F("rose", 210f, 670f, 230f, 6f), F("sunflower", 460f, 670f, 230f, -6f), F("hydrangea", 710f, 670f, 230f, 8f),
            } },
            new DiaryTemplate { name = "구름 구경", paper = "cloud", textTop = 920f, items = new[]
            { Slot(300f, 420f, 400f, 280f, -4f, "flower"), Slot(640f, 720f, 400f, 280f, 4f, "flower"), S("feather_white", 700f, 430f, 220f, -24f), S("Rainbow", 210f, 760f, 170f, -6f) } },
            new DiaryTemplate { name = "글 많은 날", paper = "line", textTop = 208f, items = new[]
            { Slot(660f, 900f, 300f, 360f, 5f, "stripe"), F("cosmos", 250f, 930f, 290f, -8f), S("Tea", 430f, 1070f, 110f, 6f) } },
            new DiaryTemplate { name = "바다 다녀온 날", paper = "kraft", textTop = 862f, items = new[]
            {
                Slot(460f, 430f, 560f, 340f, -2f, "check"), S("shell", 180f, 750f, 110f, -10f), S("conch", 295f, 784f, 110f, 8f), S("seaglass", 410f, 750f, 110f),
                S("stone_stripe", 525f, 784f, 110f, 12f), S("feather_blue", 640f, 750f, 110f, 20f), S("bottle", 755f, 784f, 110f, -8f),
            } },
        };

        private static readonly string[] spare = { "Star", "Leaf", "Flower", "Clover", "Heart", "Sun" };

        /// <summary>이 본보기로 새 쪽을 만들어요. photos: 옮겨 붙일 사진들</summary>
        public DiaryPage Make(DiaryArt art, List<DiaryItem> photos)
        {
            DiaryPage p = new DiaryPage { paper = paper, textTop = textTop, noWords = noWords };
            List<string> flowers = new List<string>(ProgressStore.Data.pressed);
            foreach (DiaryItem i in items) flowers.Remove(i.id);        // 같은 꽃이 두 번 나오지 않게
            int extra = 0;
            foreach (DiaryItem i in items)
            {
                DiaryItem n = i.Clone();
                if (i.kind == DiaryItem.Flower && !ProgressStore.Data.pressed.Contains(i.id))
                {
                    if (flowers.Count > 0) { n.id = flowers[0]; flowers.RemoveAt(0); }
                    else { n.kind = DiaryItem.Sticker; n.id = spare[extra++ % spare.Length]; n.size *= 0.5f; }
                }
                else if (i.kind == DiaryItem.Sticker && Array.IndexOf(DiaryArt.Stickers, i.id) < 0 && !ProgressStore.Data.metFinds.Contains(i.id))
                {
                    n.id = spare[extra++ % spare.Length];
                    n.size = Mathf.Min(n.size, 110f);
                }
                if (n.kind == DiaryItem.Flower || n.kind == DiaryItem.Sticker)
                {
                    Sprite s = art.Of(n);
                    if (s != null && s.rect.height > s.rect.width) n.size *= s.rect.width / s.rect.height;
                }
                p.items.Add(n);
            }
            // 가진 사진을 자리에 넣어요. 자리가 모자라면 아래쪽에 작게 놓아요
            int at = 0;
            foreach (DiaryItem photo in photos)
            {
                int slot = p.items.FindIndex(i => i.kind == DiaryItem.Slot);
                DiaryItem n = photo.Clone();
                if (slot >= 0)
                {
                    DiaryItem s = p.items[slot];
                    n.x = s.x; n.y = s.y; n.size = s.size; n.aspect = s.aspect; n.angle = s.angle; n.tape = s.tape;
                    p.items[slot] = n;
                    continue;
                }
                n.size = 240f;
                n.angle = at % 2 == 0 ? -4f : 4f;
                n.x = 700f - at * 260f;
                n.y = 1010f;
                p.items.Add(n);
                at++;
            }
            return p;
        }
    }
}
