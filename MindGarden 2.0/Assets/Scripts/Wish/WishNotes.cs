using System;
using UnityEngine;

namespace MindGarden
{
    // 게임 곳곳에서 "이런 일을 했어요"라고 알려 주는 곳. 몽이의 부탁(MongiWishes)이 들어요.
    // 이름은 WishBook의 watch와 같아야 해요.
    public static class WishNotes
    {
        public static event Action<string> Told;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Told = null; }

        public static void Tell(string what) { if (Told != null) Told(what); }
    }
}
