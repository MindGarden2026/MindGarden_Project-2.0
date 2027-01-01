using UnityEditor;
using UnityEngine;

namespace MindGarden
{
    // 나중의 나에게 쓴 편지를 기다리지 않고 보는 메뉴 (시험용)
    public static class LetterPreview
    {
        private const string Root = "MindGarden/편지 보기/";

        private static bool Ready()
        {
            if (Application.isPlaying) return true;
            EditorUtility.DisplayDialog("편지", "▶를 눌러 게임을 켠 다음에 써 주세요.", "확인");
            return false;
        }

        [MenuItem(Root + "맡긴 편지를 지금 도착하게 하기", false, 1)]
        private static void Bring()
        {
            if (!Ready()) return;
            int n = 0;
            foreach (LetterSave l in Letters.Held()) { l.due = System.DateTime.Now.ToString("yyyy-MM-dd"); n++; }
            DiaryStore.SaveLetters();
            Letters.Tell();
            Debug.Log(n > 0 ? "[편지] 편지가 도착했어요. 정원의 우편함을 눌러 보세요." : "[편지] 맡긴 편지가 없어요. 의자에 앉아서 먼저 써 주세요.");
        }

        [MenuItem(Root + "석 달 전에 쓴 편지를 도착하게 하기", false, 2)]
        private static void Old()
        {
            if (!Ready()) return;
            string was = Letters.Draft.text;
            LetterSave l = Letters.Add("안녕, 나중의 나.\n\n지금은 바닷가 통나무에 앉아 있어.\n몽이가 옆에서 발을 흔들고 있고,\n바람은 조금 시원해.\n\n요즘은 해야 할 일이 많아서 자꾸 서두르게 돼.\n그래도 오늘은 여기 오래 앉아 있었어.\n\n너는 잘 쉬고 있으면 좋겠다.", 1, LetterWhen.Month, "바닷가 통나무에서");
            if (l == null) return;
            Letters.Draft.text = was;        // 쓰던 편지는 그대로 둬요
            l.wrote = System.DateTime.Now.AddMonths(-3).ToString("yyyy-MM-dd");
            l.due = System.DateTime.Now.ToString("yyyy-MM-dd");
            DiaryStore.SaveLetters();
            Letters.Tell();
            Debug.Log("[편지] 편지가 도착했어요. 정원의 우편함을 눌러 보세요.");
        }
    }
}
