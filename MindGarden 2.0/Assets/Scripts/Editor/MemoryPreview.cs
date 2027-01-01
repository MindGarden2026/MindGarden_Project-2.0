using UnityEditor;
using UnityEngine;

namespace MindGarden
{
    // 추억 나무가 자란 모습과 정원 손님을 PC에서 바로 봐요 (▶ 누른 상태에서만). 일기나 저장은 바뀌지 않아요
    public static class MemoryPreview
    {
        private const string Root = "MindGarden/추억 나무 보기/", Guest = "MindGarden/정원 손님 부르기/";

        [MenuItem(Root + "1 새싹 (0일)", false, 1)] private static void Tree1() { Grow(0); }
        [MenuItem(Root + "2 어린 줄기 (3일)", false, 2)] private static void Tree2() { Grow(3); }
        [MenuItem(Root + "3 묘목 (7일)", false, 3)] private static void Tree3() { Grow(7); }
        [MenuItem(Root + "4 어린나무 (15일)", false, 4)] private static void Tree4() { Grow(15); }
        [MenuItem(Root + "5 자라는 나무 (40일)", false, 5)] private static void Tree5() { Grow(40); }
        [MenuItem(Root + "6 푸른 나무 (90일)", false, 6)] private static void Tree6() { Grow(90); }
        [MenuItem(Root + "7 큰 나무 (180일)", false, 7)] private static void Tree7() { Grow(180); }
        [MenuItem(Root + "8 아름드리나무 (365일)", false, 8)] private static void Tree8() { Grow(365); }
        [MenuItem(Root + "내 일기대로 되돌리기", false, 30)] private static void Back() { Grow(-1); }
        [MenuItem(Root + "첫 안내를 다시 나오게", false, 31)]
        private static void Again()
        {
            MemoryTreeGuide.Forget();
            Debug.Log("[추억 나무] 이제 나무를 누르면 첫 안내가 다시 나와요.");
        }

        [MenuItem(Guest + "고슴도치", false, 1)] private static void Guest1() { Call("hedgehog"); }
        [MenuItem(Guest + "다람쥐", false, 2)] private static void Guest2() { Call("squirrel"); }
        [MenuItem(Guest + "파랑새", false, 3)] private static void Guest3() { Call("bluebird"); }
        [MenuItem(Guest + "개구리", false, 4)] private static void Guest4() { Call("frog"); }
        [MenuItem(Guest + "여우", false, 5)] private static void Guest5() { Call("fox"); }
        [MenuItem(Guest + "손님 보내기", false, 30)] private static void Bye() { Call(null); }

        private static void Grow(int days)
        {
            MemoryTree tree = Object.FindAnyObjectByType<MemoryTree>();
            if (!Application.isPlaying || tree == null) { Debug.Log("[추억 나무] 장면을 새로 만들고 ▶를 누른 뒤에 골라 주세요."); return; }
            tree.Preview(days);
        }

        private static void Call(string id)
        {
            GardenGuests guests = Object.FindAnyObjectByType<GardenGuests>();
            if (!Application.isPlaying || guests == null) { Debug.Log("[정원 손님] 장면을 새로 만들고 ▶를 누른 뒤에 골라 주세요."); return; }
            guests.Preview(id);
        }
    }
}
