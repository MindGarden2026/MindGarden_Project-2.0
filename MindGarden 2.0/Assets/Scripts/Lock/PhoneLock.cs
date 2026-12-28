using System;
using UnityEngine;

namespace MindGarden
{
    // 휴대폰의 지문·얼굴과 화면 잠금으로 확인하는 창구. 안드로이드 쪽은 Assets/Plugins/Android/MgLock.java 예요.
    //  - 지문이나 얼굴 정보는 안드로이드만 다뤄요. 게임은 맞았는지 아닌지만 들어요.
    //  - Unity 편집기에서는 지문은 없고, 화면 잠금은 언제나 맞은 것으로 해요 (잊었을 때를 시험할 수 있게).
    public static class PhoneLock
    {
        /// <summary>등록해 둔 지문이나 얼굴이 있는지</summary>
        public static bool HasBio { get { return Call("hasBio"); } }
        /// <summary>휴대폰 화면 잠금으로 확인할 수 있는지 (안드로이드 10부터)</summary>
        public static bool HasKey { get { return Application.isEditor || Call("hasKey"); } }

        /// <summary>확인 창을 띄워요. 답은 target의 method로 "bio:ok", "key:no"처럼 와요</summary>
        public static void Ask(bool key, string title, string text, string target, string method)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass java = new AndroidJavaClass("com.mindgarden2026.mg.MgLock")) java.CallStatic("ask", key, title, text, target, method);
            }
            catch (Exception e) { Debug.LogWarning("[잠금] 확인 창을 열지 못했어요: " + e.Message); }
#else
            GameObject go = GameObject.Find(target);
            if (key && go != null) go.SendMessage(method, "key:ok");
#endif
        }

        /// <summary>최근 앱 목록에서 화면을 감춰요 (안드로이드 13부터)</summary>
        public static void HideRecents(bool hide)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass java = new AndroidJavaClass("com.mindgarden2026.mg.MgLock")) java.CallStatic("hideRecents", hide);
            }
            catch (Exception e) { Debug.LogWarning("[잠금] 최근 화면을 감추지 못했어요: " + e.Message); }
#endif
        }

        private static bool Call(string name)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass java = new AndroidJavaClass("com.mindgarden2026.mg.MgLock")) return java.CallStatic<bool>(name);
            }
            catch (Exception e) { Debug.LogWarning("[잠금] 휴대폰 잠금을 확인하지 못했어요: " + e.Message); }
#endif
            return false;
        }
    }
}
