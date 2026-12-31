using UnityEditor;
using UnityEngine;

namespace MindGarden
{
    // 업데이트 안내 창 미리보기 (▶ 누른 상태에서만)
    public static class UpdatePreview
    {
        private const string Soft = "MindGarden/업데이트 안내 창 보기/새 버전이 나왔을 때", Must = "MindGarden/업데이트 안내 창 보기/꼭 필요한 업데이트";

        [MenuItem(Soft)] private static void ShowSoft() { UpdateUI.Forget(); NewsBoard.Pretend(false); }
        [MenuItem(Must)] private static void ShowMust() { NewsBoard.Pretend(true); }
        [MenuItem(Soft, true)] private static bool CanSoft() { return Application.isPlaying; }
        [MenuItem(Must, true)] private static bool CanMust() { return Application.isPlaying; }
    }
}
