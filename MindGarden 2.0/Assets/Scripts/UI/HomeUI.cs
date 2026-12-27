using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 집 화면
    //  - 정원: 집 위에 작은 이름표. 누르면 집 이름을 바꿀 수 있어요.
    //  - 집 안: 왼쪽 아래 방 이름(누르면 바꾸기), 오른쪽 아래 [방 꾸미기]와 [정원으로]
    //  - 드나들 때 화면이 부드럽게 가려졌다 나타나요.
    //  - 집과 방 이름은 이 기기에만 저장돼요.
    public class HomeUI : GardenUIBase
    {
        [SerializeField] private HomeController home;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private NoteUI note;

        private RectTransform canvasRect, sign;
        private GameObject roomPill, leaveButton, decorButton;
        private Text signText, roomText;
        private CanvasGroup curtain;
        private Camera cam;

        // 정원 버튼들보다 아래에 그려서, 이름표가 다른 버튼을 가리지 않아요
        protected override int SortingOrder { get { return -1; } }

        private void OnEnable()
        {
            HomeNames.Changed += Refresh;
            if (home != null) home.InsideChanged += Refresh;
            if (home != null && home.Decor != null) home.Decor.StateChanged += Refresh;
        }

        private void OnDisable()
        {
            HomeNames.Changed -= Refresh;
            if (home != null) home.InsideChanged -= Refresh;
            if (home != null && home.Decor != null) home.Decor.StateChanged -= Refresh;
        }

        private void Start()
        {
            cam = Camera.main;
            Refresh();
        }

        private void Refresh()
        {
            if (sign == null) return;
            signText.text = HomeNames.House;
            sign.sizeDelta = new Vector2(Mathf.Max(170f, signText.preferredWidth + 84f), 78f);
            roomText.text = HomeNames.Room;
            bool show = home.Inside && !home.Decorating;
            roomPill.SetActive(show);
            leaveButton.SetActive(show);
            decorButton.SetActive(show);
        }

        private void LateUpdate()
        {
            bool show = cam != null && !MeadowController.Active && !VisitController.Active && !home.Inside && home.House.Placed && !editor.IsBusy;
            Vector3 s = show ? cam.WorldToScreenPoint(home.House.SignPoint) : Vector3.zero;
            Vector2 local = Vector2.zero;
            show = show && s.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, s, null, out local);
            if (show) sign.anchoredPosition = local;
            if (sign.gameObject.activeSelf != show) sign.gameObject.SetActive(show);
        }

        /// <summary>화면 가리개를 goal(0~1)까지 바꿔요</summary>
        public IEnumerator Fade(float goal, float seconds)
        {
            curtain.blocksRaycasts = true;
            float from = curtain.alpha;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / seconds)
            {
                curtain.alpha = Mathf.Lerp(from, goal, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            curtain.alpha = goal;
            curtain.blocksRaycasts = goal > 0f;
        }

        // ---------- 이름 짓기 ----------

        private void RenameHouse()
        {
            Rename("집 이름을 지어 볼까요?", HomeNames.DefaultHouse, HomeNames.House, HomeNames.SetHouse);
        }

        private void RenameRoom()
        {
            Rename("방 이름을 지어 볼까요?", HomeNames.DefaultRoom, HomeNames.Room, HomeNames.SetRoom);
        }

        private void Rename(string title, string first, string now, System.Action<string> save)
        {
            note.Open(new NoteUI.Request
            {
                title = title,
                note = "이름은 이 기기에만 저장돼요.",
                placeholder = first,
                text = now,
                maxLength = HomeNames.MaxLength,
                singleLine = true,
                left = "처음 이름으로",
                onLeft = () => save(""),
                onSave = save
            });
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            canvasRect = canvas;
            Button b = MakeButton("HouseSign", canvas, HomeNames.DefaultHouse, disabledSprite, null, new Vector2(200f, 78f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2.6f);
            sign = b.GetComponent<RectTransform>();
            sign.anchorMin = sign.anchorMax = new Vector2(0.5f, 0.5f);
            sign.pivot = new Vector2(0.5f, 0f);
            signText = b.GetComponentInChildren<Text>();
            signText.fontSize = 32;
            signText.horizontalOverflow = HorizontalWrapMode.Overflow;
            b.onClick.AddListener(RenameHouse);

            Button r = MakeButton("RoomName", Safe, HomeNames.DefaultRoom, disabledSprite, null, new Vector2(300f, 132f));
            Anchor(r.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(40f, 60f));
            roomText = r.GetComponentInChildren<Text>();
            roomText.rectTransform.offsetMin = new Vector2(30f, 8f);
            roomText.rectTransform.offsetMax = new Vector2(-30f, 0f);
            FitText(roomText, 26);
            r.onClick.AddListener(RenameRoom);
            roomPill = r.gameObject;

            Button leave = MakeButton("Leave", Safe, "정원으로", pillSprite, null, new Vector2(340f, 132f));
            Anchor(leave.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-40f, 60f));
            leave.onClick.AddListener(() => home.AskLeave());
            leaveButton = leave.gameObject;

            Button decorate = MakeButton("Decorate", Safe, "방 꾸미기", pillSprite, null, new Vector2(340f, 132f));
            Anchor(decorate.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-40f, 208f));
            decorate.onClick.AddListener(() => { if (!home.IsMoving) home.Decor.Enter(); });
            decorButton = decorate.gameObject;

            // 드나들 때 모든 화면 위를 덮는 가리개
            GameObject top = new GameObject("Curtain", typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup));
            top.transform.SetParent(transform, false);
            Canvas c = top.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 60;
            curtain = top.GetComponent<CanvasGroup>();
            curtain.alpha = 0f;
            curtain.blocksRaycasts = false;
            RectTransform fill = NewRect("Fill", top.transform);
            Fill(fill);
            fill.gameObject.AddComponent<Image>().color = new Color(0.98f, 0.96f, 0.89f);
        }
    }
}
