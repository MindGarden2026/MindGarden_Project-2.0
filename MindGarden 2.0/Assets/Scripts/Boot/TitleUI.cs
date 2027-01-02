using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 시작 화면: 내 정원을 카메라가 천천히 비추고, 그 위에 나무 간판 로고가 보여요. 화면을 누르면 시작해요.
    //  - 지금 시각과 날씨의 정원이 그대로 보여서 켤 때마다 달라요.
    //  - 정원 소식이 있으면 오른쪽 위에 [소식]이 보여요.
    //  - 처음이면 이어서 튜토리얼이 시작돼요.
    //  - 켜자마자 창을 띄우고 싶은 화면은 TitleUI.WhenDone으로 부탁해 주세요. 시작 화면이 끝난 뒤에 불러 줘요.
    public class TitleUI : GardenUIBase
    {
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Sprite logo;
        [SerializeField] private AccountUI account;
        [SerializeField] private NewsUI news;
        [SerializeField] private Sprite newsSprite;

        private static bool showing;
        private static readonly List<Action> waiting = new List<Action>();

        private CanvasGroup fade;
        private RectTransform sign;
        private Graphic[] hint;
        private GameObject resume, newsButton, newsDot;
        private float clock;
        private bool pressed;

        protected override int SortingOrder { get { return 55; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            showing = false;
            waiting.Clear();
        }

        public static bool Showing { get { return showing; } }

        /// <summary>시작 화면이 끝나면 불러요. 시작 화면이 없으면 바로 불러요.</summary>
        public static void WhenDone(Action act)
        {
            if (showing) waiting.Add(act);
            else act();
        }

        protected override void Awake()
        {
            base.Awake();
            waiting.Clear();
            showing = true;
        }

        private void OnEnable() { NewsBoard.Changed += ShowNews; }
        private void OnDisable() { NewsBoard.Changed -= ShowNews; }
        private void OnDestroy() { showing = false; }

        // 보여 줄 소식이 있을 때만 [소식] 버튼이 나와요
        private void ShowNews()
        {
            newsButton.SetActive(NewsBoard.Items.Count > 0);
            newsDot.SetActive(NewsBoard.HasNew);
        }

        private IEnumerator Start()
        {
            ShowOthersIf(u => u is AccountUI || u is NewsUI || u is AgeUI || u is UpdateUI);
            ShowNews();
            resume.SetActive(TutorialState.Due && account != null);      // 처음 켠 휴대폰에서만
            Film();
            while (!pressed)
            {
                Film();
                if (!LoadingScreen.Covering) clock += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                Animate();
                yield return null;
            }
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
            {
                Film();
                fade.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }

            showing = false;
            ShowOthersIf(u => true);
            if (!TutorialState.Due) rig.EndFilm();      // 처음이면 이야기 장면이 카메라를 이어받아요
            Action[] acts = waiting.ToArray();
            waiting.Clear();
            foreach (Action a in acts) if (a != null) a();
            Destroy(gameObject);
        }

        // 하늘이 로고 뒤로 보이게, 정원을 화면 아래쪽에 두고 천천히 좌우로 둘러봐요
        private void Film()
        {
            float turn = Accessibility.ReduceMotion ? 0f : Mathf.Sin(clock * 0.09f) * 13f;
            rig.Film(new Vector3(0f, 0.6f, 1.2f), turn, 21f, 21f, -0.1f);
        }

        private void Animate()
        {
            float show = Mathf.Clamp01((clock - 0.2f) / 0.7f);
            float ease = 1f - Mathf.Pow(1f - show, 3f);
            sign.anchoredPosition = new Vector2(0f, -120f + (Accessibility.ReduceMotion ? 0f : 60f * (1f - ease) + 6f * Mathf.Sin(clock * 1.1f)));
            float beat = Accessibility.ReduceMotion ? 1f : 0.72f + 0.28f * Mathf.Sin(clock * 2.6f);
            float on = Mathf.Clamp01((clock - 1f) / 0.5f) * beat;
            foreach (Graphic g in hint)
            {
                Color c = g.color;
                c.a = on;
                g.color = c;
            }
        }

        private void OnPress()
        {
            if (pressed || clock < 0.4f) return;        // 로딩 화면이 걷히기 전에 누른 것은 넘겨요
            pressed = true;
            AudioManager.Tap();
        }

        protected override void Build(RectTransform canvas)
        {
            fade = canvas.gameObject.AddComponent<CanvasGroup>();
            RectTransform cover = NewRect("Cover", canvas);
            cover.SetAsFirstSibling();
            Fill(cover);
            cover.gameObject.AddComponent<Image>().color = Color.clear;
            Button b = cover.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(OnPress);

            sign = NewRect("Logo", Safe);
            sign.sizeDelta = new Vector2(940f, logo != null ? 940f * logo.rect.height / logo.rect.width : 520f);
            Anchor(sign, new Vector2(0.5f, 1f), new Vector2(0f, -120f));
            Image picture = sign.gameObject.AddComponent<Image>();
            picture.sprite = logo;
            picture.raycastTarget = false;

            RectTransform plate = NewRect("Hint", Safe);
            plate.sizeDelta = new Vector2(620f, 116f);
            Anchor(plate, new Vector2(0.5f, 0f), new Vector2(0f, 230f));
            Image wood = plate.gameObject.AddComponent<Image>();
            SetSliced(wood, pillSprite, 1.8f);
            wood.raycastTarget = false;
            Text t = MakeText("Text", plate, 42, TextAnchor.MiddleCenter);
            t.text = "화면을 눌러 시작하기";
            Fill(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(0f, 8f);
            hint = new Graphic[] { wood, t };

            Button old = MakeButton("Resume", Safe, "구글 계정으로 이어하기", disabledSprite, null, new Vector2(620f, 104f));
            SetSliced(old.GetComponent<Image>(), disabledSprite, 2f);
            FontLook.Size(old.GetComponentInChildren<Text>(), 36);
            Anchor(old.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 104f));
            old.onClick.AddListener(() => { if (!pressed) account.Continue(() => pressed = true); });
            resume = old.gameObject;

            Button paper = MakeButton("News", Safe, "소식", disabledSprite, null, new Vector2(236f, 92f));
            SetSliced(paper.GetComponent<Image>(), disabledSprite, 2.4f);
            RectTransform spot = paper.GetComponent<RectTransform>();
            Anchor(spot, Vector2.one, new Vector2(-Edge, -52f));
            Text word = paper.GetComponentInChildren<Text>();
            FontLook.Size(word, 36);
            word.alignment = TextAnchor.MiddleLeft;
            word.rectTransform.offsetMin = new Vector2(88f, 8f);
            Image letter = NewRect("Letter", spot).gameObject.AddComponent<Image>();
            letter.sprite = newsSprite;
            letter.preserveAspect = true;
            letter.raycastTarget = false;
            letter.rectTransform.sizeDelta = new Vector2(64f, 64f);
            Anchor(letter.rectTransform, new Vector2(0f, 0.5f), new Vector2(20f, 4f));
            newsDot = NewsUI.Dot(spot, new Vector2(-24f, -31f));
            paper.onClick.AddListener(() => { if (!pressed) news.OpenList(); });
            newsButton = paper.gameObject;
            newsButton.SetActive(false);

            Text version = MakeText("Version", Safe, 26, TextAnchor.MiddleCenter);
            version.text = "버전 " + Application.version;
            version.color = new Color(1f, 1f, 1f, 0.85f);
            Row(version.rectTransform, 40f, 40f, 40f);
            Animate();
        }
    }
}
