using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 산책길에서 주운 물건을 보여 주는 작은 창. 처음 주운 것이면 도감에 담겼다고 알려 줘요.
    public class FindUI : GardenUIBase
    {
        private Window window;
        private Image picture;
        private Text about, note;

        protected override int SortingOrder { get { return 9; } }

        public void Show(Sprite icon, string title, string text, bool first)
        {
            window.title.text = title;
            picture.sprite = icon;
            about.text = text;
            note.text = first ? "도감의 [발견]에 담았어요" : "";
            ShowWindow(window);
        }

        private void Close() { window.root.SetActive(false); }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "", 960f, Close);
            RectTransform p = window.panel;
            picture = NewRect("Picture", p).gameObject.AddComponent<Image>();
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            TopRow(picture.rectTransform, 190f, 300f, 62f);
            about = MakeText("About", p, 38, TextAnchor.MiddleCenter);
            TopRow(about.rectTransform, 510f, 150f, 70f);
            FitText(about, 28);
            note = MakeText("Note", p, 30, TextAnchor.MiddleCenter);
            note.color = new Color(0.45f, 0.40f, 0.22f);
            TopRow(note.rectTransform, 668f, 48f, 70f);
            Button ok = MakeButton("Ok", p, "좋아요", buttonSprite, null, new Vector2(420f, 128f));
            Anchor(ok.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 62f));
            ok.onClick.AddListener(Close);
        }
    }
}
