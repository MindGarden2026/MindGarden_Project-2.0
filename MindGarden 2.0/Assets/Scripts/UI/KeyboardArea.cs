using UnityEngine;

namespace MindGarden
{
    // 휴대폰 자판이 화면 아래를 얼마나 가리는지 알려 줘요. (안드로이드 쪽은 Assets/Plugins/Android/MgKeyboard.java)
    public static class KeyboardArea
    {
        private const float Guess = 0.46f;      // 높이를 알 수 없는 휴대폰에서 쓰는 어림값

        private static float share, nextAsk, unknownSince = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            share = nextAsk = 0f;
            unknownSince = -1f;
        }

        /// <summary>자판이 가린 높이 (화면 높이의 0~1). 자판이 없으면 0. 글을 적는 창이 열려 있는 동안 불러 주세요.</summary>
        public static float Share
        {
            get
            {
                if (!TouchScreenKeyboard.isSupported) return 0f;
                if (Time.unscaledTime < nextAsk) return share;
                nextAsk = Time.unscaledTime + 0.05f;

                float h = Mathf.Max(FromAndroid(), Screen.height > 0 ? TouchScreenKeyboard.area.height / Screen.height : 0f);
                if (h > 0.05f || !TouchScreenKeyboard.visible) unknownSince = -1f;
                else
                {
                    if (unknownSince < 0f) unknownSince = Time.unscaledTime;
                    if (Time.unscaledTime - unknownSince > 0.5f) h = Guess;
                }
                share = Mathf.Clamp(h, 0f, 0.75f);
                return share;
            }
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaClass java;
        private static bool broken;

        private static float FromAndroid()
        {
            if (broken) return 0f;
            try
            {
                if (java == null) java = new AndroidJavaClass("com.mindgarden2026.mg.MgKeyboard");
                return java.CallStatic<float>("share");
            }
            catch (System.Exception e)
            {
                broken = true;
                Debug.LogWarning("[몽이네 정원] 자판 높이를 알 수 없어요: " + e.Message);
                return 0f;
            }
        }
#else
        private static float FromAndroid() { return 0f; }
#endif
    }
}
