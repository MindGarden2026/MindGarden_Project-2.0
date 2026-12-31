using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 위로 카드: 그림 한 장과 짧은 글을 보여 줘요
    //  - 오늘 고른 기분이 있으면 그 기분에 어울리는 카드가 더 자주 나와요.
    //  - 몇 장을 봐도 괜찮아요. 횟수 제한이나 보상은 없어요.
    // 글과 그림 바꾸기: Assets/Data/Cards/ComfortCards 를 눌러 인스펙터에서 고치세요.
    public class ComfortCardUI : GardenUIBase
    {
        [SerializeField] private ComfortCardLibrary library;
        [SerializeField] private float fadeSeconds = 0.25f;

        private Window window;
        private CanvasGroup content;    // 카드를 바꿀 때 흐려졌다 나타나는 부분
        private Image art;
        private Text message;
        private string lastId;

        protected override int SortingOrder { get { return 13; } }

        public void Open()
        {
            ShowWindow(window);
            Draw();
            StopAllCoroutines();
            StartCoroutine(Fade(0f, 1f));
            AudioManager.Play(SfxId.Card);
            WishNotes.Tell("card");
        }

        private void Close()
        {
            StopAllCoroutines();
            window.root.SetActive(false);
        }

        private void Next()
        {
            StopAllCoroutines();
            StartCoroutine(Swap());
            AudioManager.Play(SfxId.Card);
        }

        private IEnumerator Swap()
        {
            yield return Fade(content.alpha, 0f);
            Draw();
            yield return Fade(0f, 1f);
        }

        private IEnumerator Fade(float from, float to)
        {
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                content.alpha = Mathf.Lerp(from, to, t / fadeSeconds);
                yield return null;
            }
            content.alpha = to;
        }

        private void Draw()
        {
            EmotionEntry today = EmotionRecords.Today;
            EmotionType? emotion = today != null ? today.Emotion : (EmotionType?)null;
            ComfortCard card = library != null ? library.Pick(emotion, lastId) : null;

            message.text = card != null ? card.text : "오늘은 카드가 아직 없어요.\n잠시 쉬어 가요.";
            art.sprite = card != null ? library.PickArt(card, emotion) : null;
            art.enabled = art.sprite != null;
            if (card != null) lastId = card.id;
        }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "위로 카드", 1150f, Close);

            RectTransform c = NewRect("Content", window.panel);
            Fill(c);
            content = c.gameObject.AddComponent<CanvasGroup>();
            content.blocksRaycasts = false;

            // 그림: 모서리를 둥글게 잘라서 보여 줘요 (그림 비율 1170 x 600)
            RectTransform frame = NewRect("Frame", c);
            TopRow(frame, 212f, 451f, 70f);
            Image shape = frame.gameObject.AddComponent<Image>();
            SetSliced(shape, buttonSprite, 1.9f);
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            RectTransform pic = NewRect("Art", frame);
            Fill(pic);
            art = pic.gameObject.AddComponent<Image>();
            art.raycastTarget = false;

            message = MakeText("Message", c, 44, TextAnchor.MiddleCenter);
            TopRow(message.rectTransform, 688f, 250f, 90f);
            FontLook.Lines(message, 1.15f);
            FitText(message, 30);

            Button next = MakeButton("Next", window.panel, "다른 카드 보기", buttonSprite, disabledSprite, new Vector2(460f, 132f));
            Anchor(next.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 60f));
            next.onClick.AddListener(Next);
        }
    }
}
