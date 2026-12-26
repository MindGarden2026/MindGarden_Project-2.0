namespace MindGarden
{
    // [방 꾸미기]: 방 전체가 보이게 카메라를 물리고 가구를 놓아요 (놓기·옮기기는 DecorEditor).
    public class RoomEditor : DecorEditor
    {
        protected override void OnBegin() { rig.BeginDecorate(); }
        protected override void OnEnd() { rig.EndDecorate(); }
    }
}
