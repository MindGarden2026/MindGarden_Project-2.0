using System;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 사진 틀 한 벌 (1200 x 1600). 찍는 화면의 미리보기와 진짜 사진을 똑같은 것으로 만들어요.
    // 틀 그림을 바꾸면 Hole(사진이 보이는 자리)도 같이 맞춰 주세요.
    public class PhotoFrame
    {
        public const int Width = 1200, Height = 1600;
        public static readonly string[] Names = { "그냥", "즉석사진", "꽃", "몽이" };

        // 틀마다 사진이 보이는 자리 (왼쪽 위에서부터 x, y, 너비, 높이). 틀 그림의 구멍보다 아주 조금 커요
        private static readonly Rect[] Holes =
        {
            new Rect(0f, 0f, 1200f, 1600f), new Rect(52f, 52f, 1096f, 1280f), new Rect(36f, 36f, 1128f, 1528f), new Rect(40f, 40f, 1120f, 1414f),
        };

        public static Rect Hole(int kind) { return Holes[Mathf.Clamp(kind, 0, Holes.Length - 1)]; }

        private readonly RectTransform root;
        private readonly Image frame;
        private readonly Text date, sign, mongi;
        private readonly Sprite[] sprites;

        public PhotoFrame(RectTransform paper, Sprite[] sprites, Func<string, Transform, int, Text> text)
        {
            root = paper;
            this.sprites = sprites;
            frame = new GameObject("Frame", typeof(RectTransform)).AddComponent<Image>();
            frame.transform.SetParent(paper, false);
            frame.raycastTarget = false;
            Put(frame.rectTransform, new Rect(0f, 0f, Width, Height));
            date = Line(text, "Date", 68, new Rect(80f, 1342f, 1040f, 116f), new Color(0.25f, 0.14f, 0.07f));
            sign = Line(text, "Sign", 36, new Rect(80f, 1454f, 1040f, 76f), new Color(0.67f, 0.55f, 0.43f));
            mongi = Line(text, "Mongi", 50, new Rect(480f, 1474f, 360f, 104f), new Color(1f, 0.94f, 0.80f));
            sign.text = "몽이네 정원";
            mongi.text = "몽이랑 찰칵";
        }

        private Text Line(Func<string, Transform, int, Text> text, string name, int size, Rect at, Color color)
        {
            Text t = text(name, root, size);
            t.color = color;
            Put(t.rectTransform, at);
            return t;
        }

        /// <summary>1200 x 1600 종이 위에 놓기 (왼쪽 위에서부터)</summary>
        public static void Put(RectTransform r, Rect at)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = new Vector2(at.x, -at.y);
            r.sizeDelta = at.size;
        }

        /// <summary>틀 고르기. where: 찍은 곳 ("몽이네 정원에서")</summary>
        public void Show(int kind, string where)
        {
            Sprite s = kind > 0 && kind <= sprites.Length ? sprites[kind - 1] : null;
            frame.sprite = s;
            frame.enabled = s != null;
            date.gameObject.SetActive(kind == 1);
            sign.gameObject.SetActive(kind == 1);
            mongi.gameObject.SetActive(kind == 3);
            DateTime now = DateTime.Now;
            date.text = now.Month + "월 " + now.Day + "일, " + where;
        }
    }
}
