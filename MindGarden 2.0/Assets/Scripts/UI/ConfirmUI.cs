using System;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 제목·설명·버튼 두 개짜리 안내 창. 창 바깥을 누르면 [나중에]와 같아요.
    public class ConfirmUI : GardenUIBase
    {
        private GameObject window;
        private RectTransform holder;
        private Text title, body, yesText, noText;
        private Action onYes, onNo;

        protected override int SortingOrder { get { return 20; } }

        public bool IsOpen { get { return window.activeSelf; } }

        /// <summary>refused: 왼쪽 버튼을 눌렀을 때만 불려요 (창 바깥을 누르면 그냥 닫혀요)</summary>
        public void Open(string titleText, string bodyText, string yes, string no, Action accepted, Action refused = null)
        {
            title.text = titleText;
            body.text = bodyText;
            yesText.text = yes;
            noText.text = no;
            onYes = accepted;
            onNo = refused;
            holder.anchorMin = Safe.anchorMin;
            holder.anchorMax = Safe.anchorMax;
            window.SetActive(true);
        }

        private void Close(Action act)
        {
            onYes = onNo = null;
            window.SetActive(false);
            if (act != null) act();
        }

        protected override void Build(RectTransform canvas)
        {
            RectTransform root = NewRect("Window", canvas);
            Fill(root);
            window = root.gameObject;
            RectTransform shade = NewRect("Outside", root);
            Fill(shade);
            shade.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.2f, 0.1f, 0.18f);
            Button outside = shade.gameObject.AddComponent<Button>();
            outside.transition = Selectable.Transition.None;
            outside.onClick.AddListener(() => Close(null));

            holder = NewRect("Safe", root);
            Fill(holder);
            RectTransform panel = MakePanel("Panel", 560f);
            panel.SetParent(holder, false);

            title = MakeText("Title", panel, 48, TextAnchor.MiddleCenter);
            TopRow(title.rectTransform, PanelTop + 4f, 72f, 120f);
            FitText(title, 32);
            body = MakeText("Body", panel, 36, TextAnchor.MiddleCenter);
            TopRow(body.rectTransform, PanelTop + 84f, 168f, 80f);
            FitText(body, 26);

            Button no = MakeButton("No", panel, " ", disabledSprite, null, new Vector2(400f, 132f));
            Anchor(no.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(80f, 60f));
            no.onClick.AddListener(() => Close(onNo));
            noText = no.GetComponentInChildren<Text>();
            Button yes = MakeButton("Yes", panel, " ", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(yes.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-80f, 60f));
            yes.onClick.AddListener(() => Close(onYes));
            yesText = yes.GetComponentInChildren<Text>();

            window.SetActive(false);
            TrackWindow(window);
        }
    }
}
