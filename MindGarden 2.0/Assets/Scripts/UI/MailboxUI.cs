using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 우편함 위에 떠오르는 하트 말풍선: 읽지 않은 인사나 정원 소식이 있을 때 보여요.
    //  - 누르면 바로 우편함이 열려요.
    //  - 우편함이 화면 밖에 있으면 그쪽 가장자리에 머물러서 놓치지 않아요.
    //  - 양옆 단추와 아래 나무판에 가려질 자리면 그 위로 올라가요.
    //  - 친구 정원에서는 내가 인사를 남긴 뒤에 우편함 위에만 떠요.
    public class MailboxUI : GardenUIBase
    {
        [SerializeField] private Mailbox mailbox;
        [SerializeField] private GuestbookUI book;
        [SerializeField] private HomeController home;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private Sprite bubbleSprite;

        private const float Size = 176f, SideMargin = 132f, Gap = 24f;

        private RectTransform canvasRect, bubble, picture;
        private Camera cam;
        private float shown;        // 떠오른 정도 (0~1)
        private bool told;          // 이번 인사에 소리로 알렸는지 (창을 닫을 때마다 다시 울리지 않게)

        // 정원 버튼들보다 아래에 그려요
        protected override int SortingOrder { get { return -1; } }

        private void Start() { cam = Camera.main; }

        private void LateUpdate()
        {
            bool visiting = VisitController.Active;
            if (!mailbox.Raised) told = false;
            bool want = mailbox.Raised && cam != null && !MeadowController.Active && !home.Inside && !home.IsMoving && !editor.IsBusy && !AnyWindowOpen;
            Vector2 at = Vector2.zero;
            if (want) want = Find(!visiting, out at);
            if (!want)
            {
                shown = 0f;
                if (bubble.gameObject.activeSelf) bubble.gameObject.SetActive(false);
                return;
            }
            if (!bubble.gameObject.activeSelf)
            {
                bubble.gameObject.SetActive(true);
                if (!told) AudioManager.Play(SfxId.Discover);
                told = true;
            }
            shown = Mathf.MoveTowards(shown, 1f, Time.unscaledDeltaTime * 3f);
            bubble.anchoredPosition = at;

            // 뿅 떠올라서, 살랑살랑 오르내리고 가끔 두근거려요
            float grow = Mathf.SmoothStep(0f, 1f, shown) + Mathf.Sin(shown * Mathf.PI) * 0.14f;
            float bob = 0f, beat = 0f;
            if (!Accessibility.ReduceMotion)
            {
                float t = Time.unscaledTime;
                bob = Mathf.Sin(t * 2.4f) * 9f;
                float k = Mathf.Repeat(t, 2.6f);
                if (k < 0.6f) beat = Mathf.Abs(Mathf.Sin(k / 0.6f * Mathf.PI * 2f)) * 0.10f;
            }
            picture.anchoredPosition = new Vector2(0f, bob);
            float s = grow * (1f + beat);
            picture.localScale = new Vector3(s, s, 1f);
        }

        // 말풍선이 뜰 화면 자리. edge면 화면 밖일 때 가장자리로 데려오고, 정원 단추들을 피해요
        private bool Find(bool edge, out Vector2 at)
        {
            at = Vector2.zero;
            Vector3 s = cam.WorldToScreenPoint(mailbox.BubblePoint);
            bool behind = s.z <= 0f;
            if (behind) { s.x = Screen.width - s.x; s.y = Screen.height - s.y; }
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, s, null, out at)) return false;
            Rect r = canvasRect.rect;
            bool inside = !behind && at.x > r.xMin + 60f && at.x < r.xMax - 60f && at.y > r.yMin + 40f && at.y < r.yMax - Size;
            if (!edge) return inside;       // 친구 정원에는 이 단추들이 없어요
            if (!inside)
            {
                at.x = Mathf.Clamp(at.x, r.xMin + SideMargin, r.xMax - SideMargin);
                at.y = Mathf.Clamp(at.y, r.yMin, r.yMax - 500f);
            }
            at.y = Mathf.Max(at.y, Above("menu", at.y));
            Avoid("side_Journal", at.x - r.xMin, ref at.y);
            Avoid("side_Photo", r.xMax - at.x, ref at.y);
            return true;
        }

        // 옆 단추 줄에 가까워질수록 줄 맨 위 단추 위로 올라가요 (away: 그쪽 화면 끝에서 떨어진 거리)
        private void Avoid(string top, float away, ref float y)
        {
            float above = Above(top, y);
            if (y < above) y = Mathf.Lerp(y, above, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(428f, 308f, away)));
        }

        // 그 단추 바로 위의 높이. 단추가 없으면 other
        private float Above(string spot, float other)
        {
            RectTransform b;
            if (!Spots.TryGetValue(spot, out b) || b == null || !b.gameObject.activeInHierarchy) return other;
            return canvasRect.InverseTransformPoint(b.TransformPoint(new Vector3(0f, b.rect.yMax, 0f))).y + Gap;
        }

        protected override void Build(RectTransform canvas)
        {
            canvasRect = canvas;
            Button b = MakeButton("MailBubble", canvas, null, null, null, new Vector2(Size, Size));
            b.GetComponent<Image>().color = Color.clear;        // 누르는 자리만. 그림은 따로 움직여요
            b.transition = Selectable.Transition.None;
            bubble = b.GetComponent<RectTransform>();
            bubble.anchorMin = bubble.anchorMax = new Vector2(0.5f, 0.5f);
            bubble.pivot = new Vector2(0.5f, 0f);
            b.onClick.AddListener(() => { if (!VisitController.Active) book.OpenRead(); });

            picture = NewRect("Picture", bubble);
            picture.anchorMin = picture.anchorMax = picture.pivot = new Vector2(0.5f, 0f);
            picture.sizeDelta = new Vector2(Size, Size);
            Image img = picture.gameObject.AddComponent<Image>();
            img.sprite = bubbleSprite;
            img.raycastTarget = false;
            bubble.gameObject.SetActive(false);
        }
    }
}
