using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 도움받을 곳: 마음이 많이 힘들 때 이야기할 수 있는 상담 전화
    //  - 여는 곳: 기분 고르기 창, 일기장, [설정 > 안내]
    //  - 적은 글에 아주 힘든 말이 있으면, 저장한 뒤 이 창을 볼지 한 번 물어봐요 (HeavyWords, 휴대폰 안에서만). 설정에서 끌 수 있어요.
    //  - 단추를 누르면 전화나 문자 앱이 열려요. 바로 걸리지는 않아요.
    //  - 이 창을 연 것은 휴대폰에도 서버에도 적지 않아요.
    // 번호를 확인한 날: 2026-12-27 (129.go.kr, bokjiro.go.kr, korea.kr). 출시 전과 업데이트할 때마다 다시 확인하고 Checked를 고쳐 주세요.
    public class HelpUI : ListWindowUI
    {
        private const float Height = 1556f;
        private const string Checked = "2026년 12월";

        [Tooltip("전화번호 글꼴. 손글씨는 9와 7을 잘못 읽을 수 있어서 또렷한 글꼴을 써요. 숫자와 하이픈만 들어 있어요")]
        [SerializeField] private Font numberFont;

        [SerializeField] private ConfirmUI confirm;

        private const string AskKey = "help_ask";

        /// <summary>힘든 글을 적은 뒤에 물어볼지</summary>
        public static bool Asks
        {
            get { return PlayerPrefs.GetInt(AskKey, 1) == 1; }
            set { PlayerPrefs.SetInt(AskKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        private Window window;

        protected override int SortingOrder { get { return 19; } }

        public void Open()
        {
            Redraw();
            page.anchoredPosition = Vector2.zero;
            ShowWindow(window);
        }

        /// <summary>방금 저장한 글에 아주 힘든 말이 있으면 이 창을 볼지 물어봐요. 물었으면 true. before: 고치기 전의 글 (이미 물었던 글이면 다시 묻지 않아요)</summary>
        public bool AskAfter(string text, string before = null)
        {
            if (!Asks || !HeavyWords.In(text) || HeavyWords.In(before)) return false;
            confirm.Open("오늘 많이 힘들었나요?", "적어 줘서 고마워요. 글은 잘 저장했어요.\n이야기를 나눌 수 있는 곳을 같이 볼까요?\n지금 보지 않아도 괜찮아요.", "도움받을 곳", "괜찮아요", Open);
            return true;
        }

        private void Close() { window.root.SetActive(false); }

        protected override void Redraw()
        {
            BeginPage();
            Note("혼자 견디지 않아도 괜찮아요.\n말로 꺼내기 어려우면 문자로도 이야기할 수 있어요.", 112f);
            Place("자살예방 상담전화", "109", "24시간 · 마음이 많이 힘들 때", "109", "109");
            Place("정신건강 상담전화", "1577-0199", "24시간 · 마음 건강이 걱정될 때", "15770199", null);
            Place("청소년상담 1388", "1388", "24시간 · 9~24세와 보호자\n휴대폰으로 전화할 때는 지역번호 + 1388", null, "1388");
            Place("지금 다쳤거나 위험할 때", "119", "바로 도움이 필요하면 망설이지 마세요", "119", null);
            Note("단추를 누르면 전화나 문자 앱이 열려요. 바로 걸리지는 않아요.\n이 창을 본 것은 어디에도 적지 않아요.\n몽이네 정원은 상담이나 치료를 대신하지 않아요.\n번호를 확인한 때  " + Checked, 210f);
            EndPage();
        }

        // call, text: 전화와 문자를 보낼 번호. 없으면 단추도 없어요
        private void Place(string title, string number, string about, string call, string text)
        {
            RectTransform card = Card(216f);
            float right = call != null && text != null ? 366f : 206f;
            Line(card, title, 34, 22f, 48f, 40f, right, TextAnchor.MiddleLeft);
            Text n = Line(card, number, 50, 68f, 66f, 40f, right, TextAnchor.MiddleLeft);
            if (numberFont != null)
            {
                n.font = numberFont;
                n.fontSize = n.resizeTextMaxSize = 56;
                n.verticalOverflow = VerticalWrapMode.Overflow;
            }
            Text t = Line(card, about, 28, 134f, 64f, 40f, right, TextAnchor.UpperLeft);
            t.color = TextSoft;
            float x = -26f;
            if (call != null)
            {
                Small(card, "전화", new Vector2(150f, 104f), new Vector2(1f, 0.5f), new Vector2(x, 3f), buttonSprite).onClick.AddListener(() => Application.OpenURL("tel:" + call));
                x -= 160f;
            }
            if (text != null)
                Small(card, "문자", new Vector2(150f, 104f), new Vector2(1f, 0.5f), new Vector2(x, 3f), call == null ? buttonSprite : pillSprite).onClick.AddListener(() => Application.OpenURL("sms:" + text));
        }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "도움받을 곳", Height, Close);
            MakeScroll(window.panel, 74f, Height - PanelTop - 100f - 74f);
            window.panel.Find("Close").SetAsLastSibling();
        }
    }
}
