using System;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 위에서 아래로 칸이 이어지는 창의 공통 도구 (친구 창, 설정 창)
    //  - BeginPage()로 새 쪽을 시작하고, Header·Card·Toggle을 차례로 부르고, EndPage()로 마쳐요.
    //  - 무언가 바뀌면 Redraw()로 쪽을 통째로 다시 그려요. 보던 자리는 그대로예요.
    public abstract class ListWindowUI : GardenUIBase
    {
        protected const float Gap = 14f;

        protected ScrollRect scroll;
        protected RectTransform page;
        protected float y;
        private Vector2 at;

        protected abstract void Redraw();

        protected void MakeScroll(RectTransform panel, float bottom, float height)
        {
            scroll = MakeItemList(panel, bottom, height);
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 40f;
        }

        protected void BeginPage()
        {
            at = page != null ? page.anchoredPosition : Vector2.zero;
            if (page != null)
            {
                page.gameObject.SetActive(false);
                Destroy(page.gameObject);
            }
            page = NewRect("Content", scroll.viewport);
            page.anchorMin = new Vector2(0f, 1f);
            page.anchorMax = Vector2.one;
            page.pivot = new Vector2(0.5f, 1f);
            y = 0f;
        }

        protected void EndPage()
        {
            page.sizeDelta = new Vector2(0f, y);
            page.anchoredPosition = at;
            scroll.content = page;
        }

        protected RectTransform Card(float height)
        {
            RectTransform card = NewRect("Card", page);
            TopRow(card, y, height, 0f);
            y += height + Gap;
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            return card;
        }

        protected void Header(string text)
        {
            Text t = MakeText("Header", page, 34, TextAnchor.MiddleLeft);
            t.text = text;
            TopRow(t.rectTransform, y + 6f, 56f, 10f);
            y += 66f;
        }

        protected void Message(string text)
        {
            Text t = MakeText("Message", page, 36, TextAnchor.MiddleCenter);
            t.text = text;
            TopRow(t.rectTransform, y + 60f, 200f, 20f);
            y += 280f;
        }

        /// <summary>칸 없이 적는 안내 글. 글이 height보다 길면 아래 칸과 겹치지 않게 자리를 늘려요</summary>
        protected void Note(string text, float height)
        {
            Text t = MakeText("Note", page, 32, TextAnchor.UpperLeft);
            t.text = text;
            FontLook.Lines(t, 1.15f);
            TopRow(t.rectTransform, y + 6f, height, 24f);
            if (t.rectTransform.rect.width > 100f && t.preferredHeight + 8f > height)       // 폭이 정해진 뒤에만 잴 수 있어요
            {
                height = Mathf.Ceil(t.preferredHeight + 8f);
                TopRow(t.rectTransform, y + 6f, height, 24f);
            }
            y += height + 20f;
        }

        protected Text Line(RectTransform card, string text, int size, float top, float height, float left, float right, TextAnchor align)
        {
            Text t = MakeText("Line", card, size, align);
            t.text = text;
            TopRow(t.rectTransform, top, height, 0f);
            t.rectTransform.offsetMin = new Vector2(left, t.rectTransform.offsetMin.y);
            t.rectTransform.offsetMax = new Vector2(-right, t.rectTransform.offsetMax.y);
            FitText(t, 22);
            return t;
        }

        protected Button Small(RectTransform card, string label, Vector2 size, Vector2 corner, Vector2 offset, Sprite sprite = null)
        {
            Button b = MakeButton("Button", card, label, sprite != null ? sprite : pillSprite, null, size);
            SetSliced(b.GetComponent<Image>(), sprite != null ? sprite : pillSprite, 2.4f);
            Text t = b.GetComponentInChildren<Text>();
            FontLook.Size(t, 34);
            FitText(t, 24);
            Anchor(b.GetComponent<RectTransform>(), corner, offset);
            return b;
        }

        /// <summary>켜고 끄는 칸. more는 이름 아래의 작은 설명이에요 (없어도 돼요).</summary>
        protected void Toggle(string text, bool on, Action flip, string more = null)
        {
            bool two = !string.IsNullOrEmpty(more);
            RectTransform row = Card(two ? 156f : 112f);
            Line(row, text, 36, two ? 22f : 26f, 60f, 40f, 240f, TextAnchor.MiddleLeft);
            if (two) Line(row, more, 30, 84f, 48f, 40f, 220f, TextAnchor.MiddleLeft).color = TextSoft;
            Small(row, on ? "켜짐" : "꺼짐", new Vector2(168f, 80f), new Vector2(1f, 0.5f), new Vector2(-24f, 3f), on ? buttonSprite : disabledSprite).onClick.AddListener(() => { flip(); Redraw(); });
        }
    }
}
