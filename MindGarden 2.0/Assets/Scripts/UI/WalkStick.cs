using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MindGarden
{
    // 산책용 조이스틱
    //  - 살짝 밀면 걷고, 끝까지 밀면 뛰어요. 손을 떼면 멈춰요.
    //  - 근처 아무 곳이나 누르면 그 자리로 옮겨 와서, 정확히 누르지 않아도 돼요.
    //  - 한동안 쓰지 않으면 흐려져서 풍경을 가리지 않아요.
    // 화면은 WalkUI가 만들고, 걷는 것은 PlayerMover3D가 Value를 읽어서 해요.
    public class WalkStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float Reach = 104f;           // 손잡이가 움직이는 거리 (화면 너비 1080 기준)
        private const float DeadZone = 0.16f;

        private static WalkStick held;

        private RectTransform area, ring, knob;
        private CanvasGroup fade;
        private Vector2 home, middle, value;
        private int pointer, touch;
        private float restTime;

        /// <summary>조이스틱을 누르고 있는지</summary>
        public static bool Held { get { return held != null; } }

        /// <summary>조이스틱을 누르고 있는 손가락 번호 (0이면 없음). 둘러보기와 확대·축소는 이 손가락을 빼고 세요.</summary>
        public static int TouchId { get { return held != null ? held.touch : 0; } }

        /// <summary>민 방향과 세기 (0~1). 창이 열려 있으면 0이에요.</summary>
        public static Vector2 Value { get { return held != null && !GardenUIBase.AnyWindowOpen ? held.value : Vector2.zero; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { held = null; }

        public void Setup(RectTransform ringRect, RectTransform knobRect, Vector2 at)
        {
            area = GetComponent<RectTransform>();
            ring = ringRect;
            knob = knobRect;
            home = at;
            fade = gameObject.AddComponent<CanvasGroup>();
            LetGo();
            fade.alpha = 0.7f;
        }

        private void OnDisable() { LetGo(); }

        private void OnApplicationFocus(bool focused) { if (!focused) LetGo(); }

        public void OnPointerDown(PointerEventData e)
        {
            if (held != null) return;
            held = this;
            pointer = e.pointerId;
            ExtendedPointerEventData more = e as ExtendedPointerEventData;
            touch = more != null ? more.touchId : 0;
            Vector2 p;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out p);
            // 손가락 자리로 옮겨 오되, 고리가 화면 밖으로 나가지 않게
            Vector2 half = area.rect.size * 0.5f - ring.sizeDelta * 0.5f, c = area.rect.center;
            middle = new Vector2(Mathf.Clamp(p.x, c.x - half.x, c.x + half.x), Mathf.Clamp(p.y, c.y - half.y, c.y + half.y));
            ring.anchoredPosition = middle;
            Push(p);
        }

        public void OnDrag(PointerEventData e)
        {
            if (held != this || e.pointerId != pointer) return;
            Vector2 p;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out p)) Push(p);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (held == this && e.pointerId == pointer) LetGo();
        }

        private void Push(Vector2 p)
        {
            Vector2 push = Vector2.ClampMagnitude(p - middle, Reach);
            knob.anchoredPosition = push;
            float size = push.magnitude / Reach;
            value = size < DeadZone ? Vector2.zero : push.normalized * Mathf.InverseLerp(DeadZone, 1f, size);
        }

        private void LetGo()
        {
            if (held == this) held = null;
            value = Vector2.zero;
            touch = 0;
            restTime = 0f;
            if (ring == null) return;
            ring.anchoredPosition = home;
            knob.anchoredPosition = Vector2.zero;
        }

        private void Update()
        {
            if (fade == null) return;
            restTime = held == this ? 0f : restTime + Time.unscaledDeltaTime;
            float want = held == this ? 1f : restTime < 4f ? 0.7f : 0.32f;
            fade.alpha = Mathf.MoveTowards(fade.alpha, want, Time.unscaledDeltaTime * (held == this ? 5f : 0.6f));
        }
    }
}
