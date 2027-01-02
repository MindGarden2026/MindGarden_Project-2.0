using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 작은 꿈이 이뤄졌을 때 화면 위에 잠깐 알려 주는 칸
    //  - 창이 열려 있거나 이야기가 나오는 동안에는 기다렸다가 보여 줘요. 누를 것은 없어요.
    public class SmallDreamUI : GardenUIBase
    {
        [Tooltip("SmallBook.All과 같은 순서의 그림")]
        [SerializeField] private Sprite[] drawings = new Sprite[0];
        [SerializeField] private Sprite cardSprite;

        private readonly Queue<SmallInfo> waiting = new Queue<SmallInfo>();
        private CanvasGroup card;
        private Image picture;
        private Text title, say;
        private float left;

        protected override int SortingOrder { get { return 14; } }
        protected override bool AlwaysShown { get { return true; } }

        public Sprite DrawingOf(SmallInfo s)
        {
            int i = SmallBook.IndexOf(s.id);
            return i >= 0 && i < drawings.Length ? drawings[i] : null;
        }

        public void Tell(SmallInfo s) { waiting.Enqueue(s); }

        protected override void Update()
        {
            base.Update();
            bool calm = !AnyWindowOpen && !DreamStory.Running && !TeaHouse.Busy && !GreenHouse.Busy && !SeaDiner.Busy && !MeadowParty.Busy && !SeaTrip.Busy && !LoadingScreen.Covering && !TitleUI.Showing;
            if (!card.gameObject.activeSelf)
            {
                if (waiting.Count == 0 || !calm) return;
                SmallInfo s = waiting.Dequeue();
                picture.sprite = DrawingOf(s);
                title.text = s.name;
                say.text = "\"" + s.say.Replace('\n', ' ') + "\"";
                left = 6.5f;
                card.alpha = 0f;
                card.gameObject.SetActive(true);
                AudioManager.Play(SfxId.Discover);
                return;
            }
            left -= Time.unscaledDeltaTime;
            card.alpha = Mathf.MoveTowards(card.alpha, left > 0f ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
            if (left <= 0f && card.alpha <= 0f) card.gameObject.SetActive(false);
        }

        protected override void Build(RectTransform canvas)
        {
            RectTransform r = NewRect("SmallDream", Safe);
            TopRow(r, 60f, 280f, 50f);
            Image back = r.gameObject.AddComponent<Image>();
            SetSliced(back, disabledSprite, 1.6f);
            back.raycastTarget = false;
            RectTransform paper = NewRect("Paper", r);
            paper.sizeDelta = new Vector2(292f, 220f);
            Anchor(paper, new Vector2(0f, 0.5f), new Vector2(30f, 4f));
            paper.localRotation = Quaternion.Euler(0f, 0f, 2f);
            Image sheet = paper.gameObject.AddComponent<Image>();
            SetSliced(sheet, cardSprite, 3f);
            sheet.raycastTarget = false;
            picture = NewRect("Picture", paper).gameObject.AddComponent<Image>();
            Fill(picture.rectTransform);
            picture.rectTransform.offsetMin = Vector2.one * 16f;
            picture.rectTransform.offsetMax = Vector2.one * -16f;
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            Text head = MakeText("Head", r, 32, TextAnchor.MiddleLeft);
            head.text = "작은 꿈이 이뤄졌어요";
            head.color = new Color(0.31f, 0.45f, 0.14f);
            title = MakeText("Title", r, 43, TextAnchor.MiddleLeft);
            say = MakeText("Say", r, 31, TextAnchor.MiddleLeft);
            say.color = TextSoft;
            Text[] lines = { head, title, say };
            float[] tops = { 42f, 94f, 170f }, tall = { 50f, 66f, 54f };
            for (int i = 0; i < lines.Length; i++)
            {
                TopRow(lines[i].rectTransform, tops[i], tall[i], 0f);
                lines[i].rectTransform.offsetMin = new Vector2(350f, lines[i].rectTransform.offsetMin.y);
                lines[i].rectTransform.offsetMax = new Vector2(-34f, lines[i].rectTransform.offsetMax.y);
                FitText(lines[i], 20);
            }
            card = r.gameObject.AddComponent<CanvasGroup>();
            card.alpha = 0f;
            card.blocksRaycasts = false;
            r.gameObject.SetActive(false);
        }
    }
}
