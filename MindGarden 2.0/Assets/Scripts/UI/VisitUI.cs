using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 친구 정원 화면: 위에 누구의 정원인지, 친구 머리 위에 이름, 오른쪽 아래에 [사진 찍기], [선물하기], [인사 남기기], [내 정원으로]
    public class VisitUI : GardenUIBase
    {
        [SerializeField] private VisitController visit;
        [SerializeField] private GuestbookUI book;
        [SerializeField] private PhotoUI photo;
        [SerializeField] private GiftUI gift;

        private RectTransform canvasRect, title, sign;
        private Text titleText, signText;
        private GameObject leave, greet, give, shoot;
        private Camera cam;

        protected override int SortingOrder { get { return 3; } }

        private void OnEnable() { VisitController.Changed += Refresh; }
        private void OnDisable() { VisitController.Changed -= Refresh; }

        private void Start()
        {
            cam = Camera.main;
            Refresh();
        }

        private void Refresh()
        {
            bool on = VisitController.Active;
            title.gameObject.SetActive(on);
            leave.SetActive(on);
            greet.SetActive(on);
            give.SetActive(on);
            shoot.SetActive(on);
            sign.gameObject.SetActive(false);
            if (!on) return;
            titleText.text = visit.FriendName + "의 정원";
            title.sizeDelta = new Vector2(Mathf.Clamp(titleText.preferredWidth + 130f, 420f, 860f), 112f);
            signText.text = visit.FriendName;
            sign.sizeDelta = new Vector2(Mathf.Max(170f, signText.preferredWidth + 84f), 74f);
        }

        private void LateUpdate()
        {
            bool show = VisitController.Active && cam != null;
            Vector3 s = show ? cam.WorldToScreenPoint(visit.Friend.SignPoint) : Vector3.zero;
            Vector2 local = Vector2.zero;
            show = show && s.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, s, null, out local);
            if (show) sign.anchoredPosition = local;
            if (sign.gameObject.activeSelf != show) sign.gameObject.SetActive(show);
        }

        private RectTransform Plate(string name, Transform parent, Sprite sprite, float corner, int size, out Text text)
        {
            RectTransform r = NewRect(name, parent);
            Image img = r.gameObject.AddComponent<Image>();
            SetSliced(img, sprite, corner);
            img.raycastTarget = false;
            text = MakeText("Label", r, size, TextAnchor.MiddleCenter);
            Fill(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(24f, 6f);
            text.rectTransform.offsetMax = new Vector2(-24f, 0f);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return r;
        }

        protected override void Build(RectTransform canvas)
        {
            canvasRect = canvas;
            sign = Plate("FriendSign", canvas, disabledSprite, 2.6f, 32, out signText);
            sign.anchorMin = sign.anchorMax = new Vector2(0.5f, 0.5f);
            sign.pivot = new Vector2(0.5f, 0f);

            title = Plate("Title", Safe, pillSprite, 1.9f, 42, out titleText);
            Anchor(title, new Vector2(0.5f, 1f), new Vector2(0f, -40f));

            Button back = MakeButton("Leave", Safe, "내 정원으로", pillSprite, null, new Vector2(340f, 132f));
            Anchor(back.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 60f));
            back.onClick.AddListener(() => visit.AskLeave());
            leave = back.gameObject;

            Button hello = MakeButton("Greet", Safe, "인사 남기기", buttonSprite, null, new Vector2(340f, 132f));
            Anchor(hello.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 208f));
            hello.onClick.AddListener(() => book.OpenWrite());
            greet = hello.gameObject;

            Button present = MakeButton("Gift", Safe, "선물하기", buttonSprite, null, new Vector2(340f, 132f));
            Anchor(present.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 356f));
            present.onClick.AddListener(() => gift.Open());
            give = present.gameObject;

            Button take = MakeButton("Photo", Safe, "사진 찍기", pillSprite, null, new Vector2(340f, 132f));
            Anchor(take.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 504f));
            take.onClick.AddListener(() => photo.Open());
            shoot = take.gameObject;
        }
    }
}
