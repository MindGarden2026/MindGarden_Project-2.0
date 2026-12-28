using UnityEngine;
using UnityEngine.EventSystems;

namespace MindGarden
{
    // 사진 화면을 손가락으로 미는 자리. 마우스 휠은 확대와 축소예요
    public class PhotoPad : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public System.Action<Vector2> Dragged;
        public System.Action<float> Scrolled;

        public void OnDrag(PointerEventData e) { if (Dragged != null) Dragged(e.delta); }
        public void OnScroll(PointerEventData e) { if (Scrolled != null) Scrolled(e.scrollDelta.y); }
    }
}
