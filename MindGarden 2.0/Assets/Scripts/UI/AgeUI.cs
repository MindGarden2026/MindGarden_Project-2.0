using System;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 서버를 쓰는 기능을 켜기 전에 보여 주는 창 셋
    //  - 태어난 해와 달 고르기: 처음 한 번만. 몇 살부터인지는 미리 알려 주지 않아요 (맞춰서 고르지 않게).
    //  - 만 14세 미만일 때의 안내
    //  - 구글 계정에 연결하기 전에 무엇이 저장되는지 알려 주기
    public class AgeUI : GardenUIBase
    {
        [SerializeField] private Sprite leafSprite;

        private const string Policy = "https://mindgarden-b78ca.web.app/privacy/";
        private const int Oldest = 100, StartYear = 2000;
        private const float Step = 88f, View = 456f;

        private class Wheel
        {
            public ScrollRect scroll;
            public Image[] backs;
            public int picked = -1;
        }

        private Window ask, young, google;
        private Wheel years, months;
        private Button ok;
        private Action onPassed, onGoogle;
        private int newest;

        // 시작 화면(55)보다 위, 구글 로그인 창(58)보다 아래
        protected override int SortingOrder { get { return 57; } }

        /// <summary>개인정보 처리방침을 인터넷 창으로 열어요</summary>
        public static void OpenPolicy() { Application.OpenURL(Policy); }

        /// <summary>만 14세 이상이면 passed를 불러요. 이미 확인했으면 바로 불러요</summary>
        public void Check(Action passed)
        {
            if (AgeCheck.Passed) { passed(); return; }
            if (AgeCheck.Waiting) { ShowWindow(young); return; }
            onPassed = passed;
            years.picked = months.picked = -1;
            Paint();
            ShowWindow(ask);
            Center(years, newest - StartYear);
            Center(months, 5);
        }

        /// <summary>구글 계정에 연결하기 전에: 나이를 확인하고, 무엇이 저장되는지 알려 준 뒤 go를 불러요</summary>
        public void CheckGoogle(Action go)
        {
            Check(() =>
            {
                onGoogle = go;
                ShowWindow(google);
            });
        }

        private void Answer()
        {
            if (years.picked < 0 || months.picked < 0) return;
            bool old = AgeCheck.Answer(newest - years.picked, months.picked + 1);
            ask.root.SetActive(false);
            if (!old) { ShowWindow(young); return; }
            if (onPassed != null) onPassed();
        }

        private void Paint()
        {
            Paint(years);
            Paint(months);
            ok.interactable = years.picked >= 0 && months.picked >= 0;
        }

        private void Paint(Wheel w)
        {
            for (int i = 0; i < w.backs.Length; i++)
            {
                SetSliced(w.backs[i], buttonSprite, 2.4f);
                w.backs[i].color = i == w.picked ? Color.white : Color.clear;
            }
        }

        private static void Center(Wheel w, int index)
        {
            w.scroll.velocity = Vector2.zero;
            float most = w.scroll.content.sizeDelta.y - View;
            w.scroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(index * Step - (View - Step) * 0.5f, 0f, most));
        }

        // ---------- 화면 만들기 ----------

        private Wheel MakeWheel(RectTransform panel, float x, int count, Func<int, string> name)
        {
            RectTransform card = NewRect("Wheel", panel);
            card.sizeDelta = new Vector2(420f, 500f);
            Anchor(card, new Vector2(0.5f, 1f), new Vector2(x, -330f));
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.9f);
            Wheel w = new Wheel { backs = new Image[count] };
            w.scroll = MakeItemList(card, 24f, View);
            w.scroll.horizontal = false;
            w.scroll.vertical = true;
            w.scroll.scrollSensitivity = 40f;
            Row(w.scroll.viewport, 24f, View, 24f);
            RectTransform list = NewRect("Content", w.scroll.viewport);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = Vector2.one;
            list.pivot = new Vector2(0.5f, 1f);
            list.sizeDelta = new Vector2(0f, count * Step);
            w.scroll.content = list;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                Button b = MakeButton("Row", list, name(i), buttonSprite, null, new Vector2(100f, Step - 4f));
                b.transition = Selectable.Transition.None;
                TopRow(b.GetComponent<RectTransform>(), i * Step, Step - 4f, 0f);
                FontLook.Size(b.GetComponentInChildren<Text>(), 38);
                b.onClick.AddListener(() => { w.picked = index; Paint(); });
                w.backs[i] = b.GetComponent<Image>();
            }
            return w;
        }

        private Text Say(RectTransform panel, string text, int size, float top, float height)
        {
            Text t = MakeText("Text", panel, size, TextAnchor.MiddleCenter);
            t.text = text;
            FontLook.Lines(t, 1.2f);
            TopRow(t.rectTransform, top, height, 70f);
            FitText(t, 24);
            return t;
        }

        private Button Big(RectTransform panel, string label, float width)
        {
            Button b = MakeButton("Go", panel, label, buttonSprite, disabledSprite, new Vector2(width, 128f));
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 62f));
            return b;
        }

        private void PolicyButton(RectTransform panel, float bottom)
        {
            Button b = MakeButton("Policy", panel, "개인정보 처리방침 보기", disabledSprite, null, new Vector2(600f, 92f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2.4f);
            FontLook.Size(b.GetComponentInChildren<Text>(), 35);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, bottom));
            b.onClick.AddListener(OpenPolicy);
        }

        protected override void Build(RectTransform canvas)
        {
            newest = DateTime.Now.Year;
            ask = MakeWindow(canvas, "언제 태어났나요?", 1160f, () => ask.root.SetActive(false));
            Say(ask.panel, "친구, 날씨, 구글 계정 연결을 처음 쓸 때\n한 번만 물어봐요.", 35, 196f, 120f);
            years = MakeWheel(ask.panel, -222f, Oldest, i => newest - i + "년");
            months = MakeWheel(ask.panel, 222f, 12, i => i + 1 + "월");
            Say(ask.panel, "이 휴대폰에서만 확인하고 어디에도 보내지 않아요.", 30, 848f, 56f).color = TextSoft;
            ok = Big(ask.panel, "확인", 520f);
            ok.onClick.AddListener(Answer);

            young = MakeWindow(canvas, "조금 더 크면 만나요", 760f, () => young.root.SetActive(false));
            Image leaf = NewRect("Leaf", young.panel).gameObject.AddComponent<Image>();
            leaf.sprite = leafSprite;
            leaf.preserveAspect = true;
            leaf.raycastTarget = false;
            leaf.rectTransform.sizeDelta = new Vector2(150f, 150f);
            Anchor(leaf.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -196f));
            Say(young.panel, "이 기능은 만 " + AgeCheck.Least + "세부터 쓸 수 있어요.\n정원 가꾸기, 산책, 일기는 지금처럼\n마음껏 할 수 있어요.", 35, 356f, 190f);
            Big(young.panel, "알겠어요", 520f).onClick.AddListener(() => young.root.SetActive(false));

            google = MakeWindow(canvas, "구글 계정에 연결할까요?", 1080f, () => google.root.SetActive(false));
            Say(google.panel, "휴대폰을 바꿔도 정원을 되찾을 수 있어요.\n\n서버에 저장되고 나만 볼 수 있어요.\n· 구글 메일 주소와 이름, 프로필 사진 주소\n· 밭과 식물, 햇살, 물건, 반려동물, 지어 준 이름\n· 이룬 꿈과 낚시 수첩" + (CloudGarden.NewPolicy ? "" : " (1월 9일부터)") + "\n\n마음 기록과 일기는 올라가지 않아요.\n언제든 [설정]에서 끊거나 지울 수 있어요.", 36, 200f, 540f);
            PolicyButton(google.panel, 218f);
            Big(google.panel, "연결하기", 520f).onClick.AddListener(() =>
            {
                google.root.SetActive(false);
                if (onGoogle != null) onGoogle();
            });
        }
    }
}
