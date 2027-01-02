using UnityEngine;
using UnityEngine.InputSystem;

namespace MindGarden
{
    // 휴대폰의 뒤로 가기 (PC에서는 Esc).
    //  - 열린 창이 있으면 맨 위의 창을 닫아요.
    //  - 가꾸는 중이면 마치고, 산책·친구 정원·집 안이면 돌아갈지 물어봐요.
    //  - 정원에서 누르면 게임을 쉴지 물어봐요. 게임을 끄지는 않고 홈 화면으로 보내서, 정원이 바로 저장돼요.
    // 안드로이드 13부터는 뒤로 가기가 Esc로 오지 않는 휴대폰이 있어서 MgBack.java가 따로 알려 줘요.
    public class BackKey : MonoBehaviour
    {
        [SerializeField] private HomeController home;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private GardenDecorEditor decor;
        [SerializeField] private BreatheUI breathe;
        [SerializeField] private ConfirmUI confirm;

        private float last = -1f;

        private void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass back = new AndroidJavaClass("com.mindgarden2026.mg.MgBack")) back.CallStatic("listen", gameObject.name, "OnAndroidBack");
            }
            catch (System.Exception e) { Debug.LogWarning("[몽이네 정원] 뒤로 가기를 연결하지 못했어요: " + e.Message); }
#endif
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Press();
        }

        // MgBack.java가 불러요
        private void OnAndroidBack(string nothing) { Press(); }

        private void Press()
        {
            if (last >= 0f && Time.unscaledTime - last < 0.3f) return;      // 두 길로 함께 와도 한 번만
            last = Time.unscaledTime;
            if (LoadingScreen.Covering) return;
            if (TeaHouse.Busy || GreenHouse.Busy || SeaDiner.Busy || MeadowParty.Busy || SeaTrip.Busy) return;
            if (GardenUIBase.CloseTopWindow()) return;
            if (TitleUI.Showing) { Leave(); return; }
            if (TutorialState.Running || DreamStory.Running) return;
            if (breathe.Running) { breathe.Stop(); return; }

            MeadowController walk = MeadowController.Instance;
            VisitController visit = VisitController.Instance;
            if (home.IsMoving || (walk != null && walk.IsMoving) || (visit != null && visit.IsMoving)) return;
            if (editor.IsActive) { editor.Exit(); return; }
            if (decor.IsActive) { decor.Exit(); return; }
            if (home.Decorating) { home.Decor.Exit(); return; }
            if (VisitController.Active) { visit.AskLeave(); return; }
            if (Fishing.On) { if (Fishing.Instance != null) Fishing.Instance.End(); return; }
            if (WalkRest.Resting) { if (WalkRest.Current != null) WalkRest.Current.Rise(); return; }
            if (MeadowController.Active) { walk.AskLeave(); return; }
            if (home.Inside) { home.AskLeave(); return; }
            confirm.Open("오늘은 여기까지 쉴까요?", "정원은 자동으로 저장돼요.\n언제든 다시 만나요.", "쉬러 가기", "더 있기", Leave);
        }

        /// <summary>게임을 끄지 않고 홈 화면으로 나가요</summary>
        public static void Leave()
        {
            ProgressStore.Save();
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass back = new AndroidJavaClass("com.mindgarden2026.mg.MgBack")) back.CallStatic("leave");
                return;
            }
            catch (System.Exception e) { Debug.LogWarning("[몽이네 정원] 홈 화면으로 가지 못해서 게임을 꺼요: " + e.Message); }
#endif
#if UNITY_EDITOR
            Debug.Log("[몽이네 정원] 휴대폰에서는 여기서 홈 화면으로 나가요.");
#else
            Application.Quit();
#endif
        }
    }
}
