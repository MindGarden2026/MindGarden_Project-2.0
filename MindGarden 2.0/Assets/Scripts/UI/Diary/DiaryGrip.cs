using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MindGarden
{
    // 꾸미기 화면에서 손가락으로 잡는 자리. 누른 곳과 끄는 곳의 화면 자리를 알려 줘요
    public class DiaryGrip : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
    {
        public Action<Vector2> Pressed, Dragged, Released;
        /// <summary>조금만 움직여도 바로 따라와요 (돌리기 단추)</summary>
        public bool eager;

        private int finger = int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            finger = e.pointerId;
            if (Pressed != null) Pressed(e.position);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != finger) return;
            finger = int.MinValue;
            if (Released != null) Released(e.position);
        }

        public void OnInitializePotentialDrag(PointerEventData e) { if (eager) e.useDragThreshold = false; }
        public void OnDrag(PointerEventData e) { if (e.pointerId == finger && Dragged != null) Dragged(e.position); }
    }
}
