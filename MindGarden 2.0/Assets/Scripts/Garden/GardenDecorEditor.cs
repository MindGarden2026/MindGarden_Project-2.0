using UnityEngine;

namespace MindGarden
{
    // [정원 가꾸기]의 [가구 놓기]: 밭 놓기와 같은 위에서 보기 화면에서 정원 가구를 놓아요 (놓기·옮기기는 DecorEditor).
    //  - [밭 놓기]를 누르면 밭 놓기로 바로 돌아가요.
    public class GardenDecorEditor : DecorEditor
    {
        [SerializeField] private GardenPlotEditor plotEditor;
        [Tooltip("아래 창이 밭 놓기보다 커서, 화면 중심을 이만큼(미터) 더 앞으로 당겨요")]
        [SerializeField] private float extraShift = -1.8f;

        public override string SwitchLabel { get { return "밭 놓기"; } }
        protected override float CellHeight { get { return 0.08f; } }

        protected override void OnBegin()
        {
            plotEditor.SetDecorating(true);
            rig.BeginOverview(extraShift);
        }

        protected override void OnEnd()
        {
            rig.EndOverview();
            plotEditor.SetDecorating(false);
        }

        public override void Switch()
        {
            Exit();
            if (TutorialState.Running) return;      // 튜토리얼에서는 다음 안내로 넘어가요
            plotEditor.Enter();
        }
    }
}
