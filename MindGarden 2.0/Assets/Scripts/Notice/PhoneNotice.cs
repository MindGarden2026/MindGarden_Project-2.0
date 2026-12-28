using System;
using System.Collections;
using UnityEngine;

namespace MindGarden
{
    // 휴대폰 알림을 맡기고 거두는 창구. 안드로이드 쪽은 Assets/Plugins/Android/MgNotify.java 예요.
    //  - 알림은 휴대폰 안에서만 만들어요. 서버를 쓰지 않아요.
    //  - Unity 편집기에서는 아무 일도 하지 않아요 (허용된 것으로 봐요).
    public static class PhoneNotice
    {
        private const string Post = "android.permission.POST_NOTIFICATIONS";

        /// <summary>휴대폰이 이 게임의 알림을 허용했는지</summary>
        public static bool Allowed { get { return Call("allowed", true); } }

        /// <summary>at(이 휴대폰의 시각)에 알림이 뜨게 맡겨요. 같은 번호로 또 맡기면 바뀌어요</summary>
        public static void Schedule(int id, DateTime at, string title, string text)
        {
            long ms = new DateTimeOffset(at).ToUnixTimeMilliseconds();
            Call("schedule", id, ms, title, text);
        }

        /// <summary>맡겨 둔 알림을 모두 거두고, 떠 있는 알림도 치워요</summary>
        public static void Clear() { Call("clear"); }

        /// <summary>시험용: 몇 초 뒤에 하나 띄워요 (조용한 시간에도 떠요)</summary>
        public static void Test(int seconds, string title, string text) { Call("test", seconds, title, text); }

        /// <summary>휴대폰 설정의 이 게임 알림 화면을 열어요</summary>
        public static void OpenSettings() { Call("openSettings"); }

        /// <summary>안드로이드 13부터는 허용을 물어봐야 해요 (코루틴). 답을 받으면 done(허용했는지)을 불러요</summary>
        public static IEnumerator Ask(Action<bool> done)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Call("needsPermission", false))
            {
                // 답은 다른 스레드에서 올 수 있어서, 표시만 해 두고 여기서 이어 가요
                int answer = 0;
                UnityEngine.Android.PermissionCallbacks ask = new UnityEngine.Android.PermissionCallbacks();
                ask.PermissionGranted += p => answer = 1;
                ask.PermissionDenied += p => answer = 2;
                UnityEngine.Android.Permission.RequestUserPermission(Post, ask);
                float back = 0f;
                while (answer == 0 && back < 3f)        // 답 없이 게임으로 돌아온 지 3초가 지나면 그만 기다려요
                {
                    yield return null;
                    back = Application.isFocused ? back + Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
                }
            }
#endif
            done(Allowed);
            yield break;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool Call(string name, bool spare)
        {
            try
            {
                using (AndroidJavaClass java = new AndroidJavaClass("com.mindgarden2026.mg.MgNotify")) return java.CallStatic<bool>(name);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[몽이네 정원] 알림을 확인하지 못했어요: " + e.Message);
                return false;
            }
        }

        private static void Call(string name, params object[] args)
        {
            try
            {
                using (AndroidJavaClass java = new AndroidJavaClass("com.mindgarden2026.mg.MgNotify")) java.CallStatic(name, args);
            }
            catch (Exception e) { Debug.LogWarning("[몽이네 정원] 알림을 맡기지 못했어요: " + e.Message); }
        }
#else
        private static bool Call(string name, bool spare) { return spare; }
        private static void Call(string name, params object[] args) { }
#endif
    }
}
