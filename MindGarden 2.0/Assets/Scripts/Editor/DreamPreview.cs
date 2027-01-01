using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MindGarden
{
    // 몽이의 꿈을 PC에서 바로 시험해요 (▶ 누른 상태에서만)
    public static class DreamPreview
    {
        private const string Root = "MindGarden/몽이의 꿈 보기/", Pond = Root + "연못 모습만 보기 (저장은 그대로)/", Fish = Root + "물고기 부르기 (데크에 앉은 뒤)/";

        [MenuItem(Root + "수첩을 찾은 날 장면", false, 1)]
        private static void Story()
        {
            DreamStory s = Object.FindAnyObjectByType<DreamStory>();
            if (Ready(s)) s.PlayFound();
        }

        [MenuItem(Root + "꿈 수첩 펼치기", false, 2)]
        private static void Open()
        {
            DreamUI ui = Object.FindAnyObjectByType<DreamUI>();
            if (Ready(ui)) ui.Open();
        }

        [MenuItem(Root + "지금 단계 재료 모두 채우기", false, 3)]
        private static void Fill()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            DreamInfo i = DreamBook.Find(DreamBook.Pond);
            DreamStep p = MongiDreams.Step(i);
            if (p == null) { Debug.Log("[몽이의 꿈] 연못은 이미 다 되살렸어요."); return; }
            DreamSave s = MongiDreams.Of(i.id);
            s.sun = p.sun;
            s.flower = p.flower;
            s.crop = p.crop;
            ProgressStore.Data.dreamFound = true;
            ProgressStore.Save();
            MongiDreams.Tell();
            Debug.Log("[몽이의 꿈] 재료를 채웠어요. 초원의 연못에서 [꿈 수첩]을 열고 [함께 돌보기]를 눌러 보세요.");
        }

        [MenuItem(Root + "처음부터 다시 (꿈 기록을 지워요)", false, 40)]
        private static void Clear()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            if (!EditorUtility.DisplayDialog("몽이의 꿈", "수첩과 연못, 만난 물고기 기록을 처음으로 되돌려요.\n담은 재료는 돌아오지 않아요.", "되돌리기", "취소")) return;
            ProgressData d = ProgressStore.Data;
            d.dreamFound = false;
            d.dreams = new List<DreamSave>();
            d.metFish = new List<string>();
            if (System.IO.File.Exists(MongiDreams.PhotoPath(DreamBook.Pond))) System.IO.File.Delete(MongiDreams.PhotoPath(DreamBook.Pond));
            ProgressStore.Save();
            MongiDreams.Tell();
            if (PondDream.Instance != null) PondDream.Instance.Preview(-1);
        }

        [MenuItem(Pond + "풀이 우거진 물가", false, 1)] private static void Stage0() { Stage(0); }
        [MenuItem(Pond + "1단계 물가 치우기", false, 2)] private static void Stage1() { Stage(1); }
        [MenuItem(Pond + "2단계 나무 데크", false, 3)] private static void Stage2() { Stage(2); }
        [MenuItem(Pond + "3단계 연꽃과 등불", false, 4)] private static void Stage3() { Stage(3); }
        [MenuItem(Pond + "내 연못으로 되돌리기", false, 30)] private static void Mine() { Stage(-1); }

        [MenuItem(Fish + "금붕어", false, 1)] private static void F0() { Call(0); }
        [MenuItem(Fish + "비단잉어", false, 2)] private static void F1() { Call(1); }
        [MenuItem(Fish + "송사리", false, 3)] private static void F2() { Call(2); }
        [MenuItem(Fish + "각시붕어", false, 4)] private static void F3() { Call(3); }
        [MenuItem(Fish + "버들붕어", false, 5)] private static void F4() { Call(4); }
        [MenuItem(Fish + "미꾸라지", false, 6)] private static void F5() { Call(5); }
        [MenuItem(Fish + "아기 메기", false, 7)] private static void F6() { Call(6); }
        [MenuItem(Fish + "달빛 물고기", false, 8)] private static void F7() { Call(7); }

        private static void Stage(int s)
        {
            if (!Application.isPlaying || PondDream.Instance == null) { Debug.Log("[몽이의 꿈] ▶를 누르고 초원으로 산책을 나간 뒤에 골라 주세요."); return; }
            PondDream.Instance.Preview(s);
        }

        private static void Call(int kind)
        {
            if (!Application.isPlaying || PondDream.Instance == null || !PondDream.Seated) { Debug.Log("[몽이의 꿈] 초원 연못의 데크에 앉은 뒤에 골라 주세요."); return; }
            PondDream.Instance.Fish.Call(kind);
        }

        private static bool Ready(Object found)
        {
            if (Application.isPlaying && found != null) return true;
            Debug.Log("[몽이의 꿈] 장면을 새로 만들고 ▶를 누른 뒤에 골라 주세요.");
            return false;
        }
    }
}
