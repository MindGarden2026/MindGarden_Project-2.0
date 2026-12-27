using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 글꼴마다 다른 크기와 높이를 맞춰요.
    //  - 온글잎 박다현체는 같은 크기라도 Noto Sans보다 작고 조금 위에 그려져요. 그래서 키우고 살짝 내려요.
    //  - 화면 코드에는 Noto Sans 기준 크기를 그대로 적으면 돼요. (Text.fontSize를 직접 바꾸지 말고 Size를 써 주세요)
    //  - 이 글꼴에 없는 글자는 글꼴 설정의 Fallback(Noto Sans)으로 나와요.
    public static class FontLook
    {
        private const string Hand = "Ownglyph_ParkDaHyun";
        private const float Grow = 1.24f, Lead = 1.07f;

        public static bool IsHand(Font font) { return font != null && font.name == Hand; }

        public static int Scaled(Font font, int size) { return IsHand(font) ? Mathf.RoundToInt(size * Grow) : size; }

        /// <summary>글꼴을 정해요. 크기보다 먼저 불러 주세요</summary>
        public static void Use(Text t, Font font)
        {
            t.font = font;
            if (!IsHand(font)) return;
            t.lineSpacing = Lead;
            t.gameObject.AddComponent<FontNudge>();
        }

        public static void Size(Text t, int size) { t.fontSize = Scaled(t.font, size); }

        public static void Lines(Text t, float spacing) { t.lineSpacing = IsHand(t.font) ? spacing * Lead : spacing; }
    }
}
