using UnityEngine;

namespace MindGarden
{
    // 게임이 켜질 때 목표 프레임을 60으로 맞춰요.
    // 안드로이드는 따로 정하지 않으면 30fps로 묶이고, 에디터는 제한 없이 수백 fps가 나와요.
    public static class FrameRateSetup
    {
        public const int TargetFps = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = TargetFps;
        }
    }
}
