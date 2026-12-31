using UnityEngine;

namespace MindGarden
{
    // 휴대폰이 손끝에서 짧게 톡 울려요.
    //  - 휴대폰 설정의 [터치 진동]을 그대로 따라요. 꺼 두었으면 울리지 않아요. 진동 권한도 쓰지 않아요.
    public static class PhoneBuzz
    {
        public static void Soft()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                AndroidJavaObject activity;
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    using (activity)
                    using (AndroidJavaObject window = activity.Call<AndroidJavaObject>("getWindow"))
                    using (AndroidJavaObject view = window.Call<AndroidJavaObject>("getDecorView"))
                        view.Call<bool>("performHapticFeedback", 0);        // HapticFeedbackConstants.LONG_PRESS
                }));
            }
            catch (System.Exception e) { Debug.LogWarning("[몽이네 정원] 진동을 울리지 못했어요: " + e.Message); }
#endif
        }
    }
}
