using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 글자를 크기에 맞춰 조금 아래로 내려요. 칸의 가운데에 보이게 하려고 FontLook이 붙여요
    public class FontNudge : BaseMeshEffect
    {
        internal const float Down = 0.075f;

        public override void ModifyMesh(VertexHelper vh)
        {
            Text t = graphic as Text;
            if (!IsActive() || t == null) return;
            float size = t.resizeTextForBestFit ? t.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.01f, t.pixelsPerUnit) : t.fontSize;
            UIVertex v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                v.position.y -= size * Down;
                vh.SetUIVertex(v, i);
            }
        }
    }
}
