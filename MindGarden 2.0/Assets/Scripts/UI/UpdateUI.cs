using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 새 버전 안내 창
    //  - 관리자 페이지에서 [업데이트] 소식에 새 버전 번호를 적어 올리면, 그보다 낮은 버전에서 떠요. 바뀐 점은 소식의 처음 세 줄이에요.
    //  - [나중에]를 누르면 그 버전은 3일 동안 다시 묻지 않아요. [쉬어 가기]를 켜 두면 먼저 묻지 않아요. 언제든 설정의 [안내]에서 업데이트할 수 있어요.
    //  - "꼭 필요한 업데이트"로 올린 것은 [나중에]가 없어요. 인터넷이 안 되면 띄우지 않아서 게임이 막히지 않아요.
    public class UpdateUI : GardenUIBase
    {
        [SerializeField] private HomeController home;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private Sprite appSprite;

        public const string Store = "https://play.google.com/store/apps/details?id=com.mindgarden2026.mindgarden";
        private const string LaterKey = "update_later", UntilKey = "update_later_until";
        private const int LaterDays = 3;
        private const float Quiet = 1f, TallOptional = 860f, TallMust = 800f;

        private GameObject window, paper;
        private RectTransform panel;
        private Text title, versions, list, words;
        private Button later, go;
        private float quiet;
        private bool must;

        // 소식(57)과 구글 로그인 창(58)보다 아래, 시작 화면(55)보다 위
        protected override int SortingOrder { get { return 56; } }

        private void OnEnable() { NewsBoard.Changed += OnNews; }
        private void OnDisable() { NewsBoard.Changed -= OnNews; }

        // 잘못 올린 안내를 관리자가 내리면 창도 닫혀요
        private void OnNews()
        {
            if (window != null && window.activeSelf && (NewsBoard.Newer == null || must && !NewsBoard.MustUpdate)) Close();
        }

        protected override void Update()
        {
            base.Update();
            NewsItem n = NewsBoard.Newer;
            if (n == null || window.activeSelf) return;
            if (!NewsBoard.MustUpdate && (RestMode.On || Snoozed(n))) return;
            quiet = Calm ? quiet + Time.unscaledDeltaTime : 0f;
            if (quiet < Quiet) return;
            quiet = 0f;
            Show(n);
        }

        // 시작 화면이거나, 정원에서 아무것도 하지 않을 때
        private bool Calm
        {
            get
            {
                if (LoadingScreen.Covering || AnyWindowOpen) return false;
                if (TitleUI.Showing) return true;
                return !Hidden && !TutorialState.Running && !TutorialState.Due && !home.Inside && !home.IsMoving && !editor.IsBusy
                    && !mover.Busy && !mover.InputLocked && !VisitController.Active && !MeadowController.Active;
            }
        }

        private static bool Snoozed(NewsItem n)
        {
            long until;
            return PlayerPrefs.GetString(LaterKey, "") == n.version && long.TryParse(PlayerPrefs.GetString(UntilKey, ""), out until)
                && DateTimeOffset.UtcNow.ToUnixTimeSeconds() < until;
        }

        private static void Snooze()
        {
            NewsItem n = NewsBoard.Newer;
            if (n == null) return;
            PlayerPrefs.SetString(LaterKey, n.version);
            PlayerPrefs.SetString(UntilKey, DateTimeOffset.UtcNow.AddDays(LaterDays).ToUnixTimeSeconds().ToString());
            PlayerPrefs.Save();
        }

        /// <summary>[나중에]를 눌렀던 것을 잊어요 (미리보기용)</summary>
        public static void Forget() { PlayerPrefs.DeleteKey(LaterKey); }

        private void Show(NewsItem n)
        {
            must = NewsBoard.MustUpdate;
            title.text = must ? "업데이트가 필요해요" : "새 버전이 나왔어요!";
            versions.text = Application.version + "  →  " + n.version;
            List<string> lines = new List<string>();
            foreach (string raw in n.body.Split('\n'))
            {
                string line = raw.Trim().TrimStart('·', '-', '*', '•').Trim();
                if (line.Length > 0 && lines.Count < 3) lines.Add("· " + line);
            }
            list.text = string.Join("\n", lines);
            versions.gameObject.SetActive(!must);
            paper.SetActive(!must);
            words.gameObject.SetActive(must);
            later.gameObject.SetActive(!must);
            Row(panel, 30f, must ? TallMust : TallOptional, 30f);
            RectTransform r = go.GetComponent<RectTransform>();
            r.sizeDelta = new Vector2(must ? 560f : 440f, 132f);
            Anchor(r, new Vector2(must ? 0.5f : 1f, 0f), new Vector2(must ? 0f : -80f, 60f));
            NewsBoard.SkipPopup(n);         // 같은 소식을 창으로 또 띄우지 않아요. 우편함에는 그대로 있어요
            window.SetActive(true);
        }

        private void Go()
        {
            OpenStore();
            if (must) return;               // 업데이트하지 않고 돌아오면 그대로 보여요
            Snooze();
            Close();
        }

        private void Later()
        {
            if (must) return;
            Snooze();
            Close();
        }

        private void Close() { window.SetActive(false); }

        public static void OpenStore() { Application.OpenURL(Store); }

        protected override void Build(RectTransform canvas)
        {
            RectTransform root = NewRect("Window", canvas);
            Fill(root);
            window = root.gameObject;
            root.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.12f, 0.06f, 0.42f);      // 뒤는 누를 수 없어요
            RectTransform holder = NewRect("Holder", root);
            KeepSafe(holder);
            panel = MakePanel("Panel", TallOptional);
            panel.SetParent(holder, false);

            Image app = NewRect("App", panel).gameObject.AddComponent<Image>();
            app.sprite = appSprite;
            app.preserveAspect = true;
            app.raycastTarget = false;
            app.rectTransform.sizeDelta = new Vector2(168f, 168f);
            Anchor(app.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -96f));

            title = MakeText("Title", panel, 50, TextAnchor.MiddleCenter);
            TopRow(title.rectTransform, 284f, 72f, 60f);
            FitText(title, 32);
            versions = MakeText("Versions", panel, 32, TextAnchor.MiddleCenter);
            versions.color = TextSoft;
            TopRow(versions.rectTransform, 354f, 48f, 60f);

            RectTransform back = NewRect("Paper", panel);
            SetSliced(back.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            TopRow(back, 412f, 212f, 74f);
            paper = back.gameObject;
            list = MakeText("List", back, 34, TextAnchor.MiddleLeft);
            Fill(list.rectTransform);
            list.rectTransform.offsetMin = new Vector2(46f, 16f);
            list.rectTransform.offsetMax = new Vector2(-40f, -10f);
            list.supportRichText = false;
            FontLook.Lines(list, 1.2f);
            FitText(list, 22);

            words = MakeText("Words", panel, 36, TextAnchor.MiddleCenter);
            words.text = "지금 버전으로는 저장이나 친구 기능이\n잘 안될 수 있어요. 새 버전으로 바꿔 주세요.\n가꾸던 정원은 그대로 있어요.";
            FontLook.Lines(words, 1.2f);
            TopRow(words.rectTransform, 366f, 196f, 70f);
            FitText(words, 26);

            later = MakeButton("Later", panel, "나중에", disabledSprite, null, new Vector2(400f, 132f));
            Anchor(later.GetComponent<RectTransform>(), Vector2.zero, new Vector2(80f, 60f));
            later.onClick.AddListener(Later);
            go = MakeButton("Go", panel, "업데이트하기", buttonSprite, null, new Vector2(440f, 132f));
            FitText(go.GetComponentInChildren<Text>(), 28);
            go.onClick.AddListener(Go);

            window.SetActive(false);
            TrackWindow(window, Later);     // 뒤로 가기: [나중에]와 같아요. 꼭 필요한 업데이트면 그대로 있어요
        }
    }
}
