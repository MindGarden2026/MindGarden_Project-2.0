using UnityEngine;

namespace MindGarden
{
    // 시험용 화면 표시 (에디터와 개발용 빌드에서만 보여요. 출시 빌드에서는 아무것도 안 나와요)
    //  - FPS(초당 화면 수), 풀 개수
    //  - 그래픽 품질 Low / Mid / High 바꾸기
    //  - 바람 세기 조절, 시각과 날씨 바꿔 보기, 소리 크기
    // 실기기에서 풀밭이 끊기지 않는지 확인할 때 써요.
    public class DevOverlay : MonoBehaviour
    {
        private static Rect screenRect;     // 화면 픽셀 기준 (왼쪽 위가 0)
        private static bool visible = true;

        private float fpsTimer, fps;
        private int frames;
        private float frameMs, worstMs, worstInWindow;   // 평균 프레임 시간, 가장 느린 프레임(ms)
        private int grassCount;
        private float countTimer;

        /// <summary>이 화면 위치를 누르면 시험 표시가 받아요 (캐릭터가 움직이지 않게)</summary>
        public static bool BlocksPointer(Vector2 inputPos)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Vector2 gui = new Vector2(inputPos.x, Screen.height - inputPos.y);
            return screenRect.Contains(gui);
#else
            return false;
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            frames++;
            fpsTimer += dt;
            worstInWindow = Mathf.Max(worstInWindow, dt * 1000f);
            if (fpsTimer >= 0.5f)
            {
                fps = frames / fpsTimer;
                frameMs = fpsTimer * 1000f / frames;
                worstMs = worstInWindow;
                frames = 0;
                fpsTimer = 0f;
                worstInWindow = 0f;
            }

            countTimer -= Time.unscaledDeltaTime;
            if (countTimer <= 0f)
            {
                countTimer = 1f;
                grassCount = 0;
                if (MeadowController.Active) grassCount = MeadowGrass.Drawn;
                else foreach (GrassField g in FindObjectsByType<GrassField>(FindObjectsSortMode.None)) grassCount += g.InstanceCount;
            }
        }

        private void OnGUI()
        {
            float scale = Mathf.Max(1f, Screen.height / 1280f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.skin.label.fontSize = 18;
            GUI.skin.button.fontSize = 18;

            // 왼쪽 위 [오늘의 마음]과 동네 날씨 아래에 보여요
            float top = (Screen.height - Screen.safeArea.yMax) / scale + 138f;

            if (!visible)
            {
                Rect small = new Rect(10, top, 70, 40);
                screenRect = new Rect(small.x * scale, small.y * scale, small.width * scale, small.height * scale);
                if (GUI.Button(small, "DEV")) visible = true;
                return;
            }

            Rect r = new Rect(10, top, 360, 600);
            screenRect = new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale);
            GUI.Box(r, GUIContent.none);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 8, r.width - 20, r.height - 16));

            // 어디서 돌고 있는지 (Editor면 PC 성능이라 폰 기준이 아니에요)
            string where = Application.isEditor ? "Editor(PC)" : Application.platform.ToString();
            GUILayout.Label(string.Format("{0}   Grass {1}", where, grassCount));
            // 16.6ms 이하 = 60fps, 33.3ms 이하 = 30fps. Worst는 0.5초 동안 가장 느린 한 프레임(끊김 확인용)
            GUILayout.Label(string.Format("FPS {0:0}   {1:0.0}ms   Worst {2:0.0}ms   (cap {3})",
                fps, frameMs, worstMs, Application.targetFrameRate));

            int tier = (int)GraphicsTier.Current;
            int picked = GUILayout.Toolbar(tier, new[] { "Low", "Mid", "High" }, GUILayout.Height(40));
            if (picked != tier) GraphicsTier.Set((GraphicsTierLevel)picked);

            WindController wind = WindController.Instance;
            if (wind != null)
            {
                GUILayout.Label(string.Format("Wind {0:0.00}", wind.Strength));
                float s = GUILayout.HorizontalSlider(wind.Strength, 0f, 1f, GUILayout.Height(30));
                if (Mathf.Abs(s - wind.Strength) > 0.001f) wind.SetWind(s, wind.Gust, 0f);
            }

            // 시각 바꿔 보기 (시험용. Now를 누르면 진짜 시각으로)
            GUILayout.BeginHorizontal();
            GUILayout.Label(string.Format("Time {0:0.0}{1}", TimeOfDay.Hour, TimeOfDay.DebugHour < 0f ? " (now)" : ""), GUILayout.Width(130));
            float hour = GUILayout.HorizontalSlider(TimeOfDay.Hour, 0f, 23.9f, GUILayout.Height(30));
            if (Mathf.Abs(hour - TimeOfDay.Hour) > 0.02f) TimeOfDay.DebugHour = hour;
            if (GUILayout.Button("Now", GUILayout.Width(60), GUILayout.Height(34))) TimeOfDay.DebugHour = -1f;
            GUILayout.EndHorizontal();

            // 날씨 바꿔 보기 (시험용. 기록에는 남지 않아요)
            if (GardenWeather.Instance != null)
            {
                const int count = 11;
                int id = (int)GardenWeather.Id;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("<", GUILayout.Width(50), GUILayout.Height(36))) GardenWeather.Instance.Apply((EnvironmentId)((id + count - 1) % count), false);
                GUILayout.Label(GardenWeather.Id.ToString());
                if (GUILayout.Button(">", GUILayout.Width(50), GUILayout.Height(36))) GardenWeather.Instance.Apply((EnvironmentId)((id + 1) % count), false);
                GUILayout.EndHorizontal();
            }

            // 소리 크기 (설정 화면이 생기기 전까지 여기서 바꿔요)
            AudioManager.MusicVolume = Volume("Music", AudioManager.MusicVolume);
            AudioManager.SfxVolume = Volume("Sfx", AudioManager.SfxVolume);

            // 식물 빨리 감기 (시험용)
            GardenPlants plants = GardenPlants.Instance;
            if (plants != null)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("+1h", GUILayout.Height(40))) plants.FastForward(1f);
                if (GUILayout.Button("+8h", GUILayout.Height(40))) plants.FastForward(8f);
                if (GUILayout.Button("+24h", GUILayout.Height(40))) plants.FastForward(24f);
                if (GUILayout.Button("Seed+3", GUILayout.Height(40))) plants.GiveSeeds(3);
                if (GUILayout.Button("Sun+50", GUILayout.Height(40))) { Sunshine.Add(50); ProgressStore.Save(); }
                GUILayout.EndHorizontal();
            }

            // 서버 켜고 끄기 (친구 화면이 생기기 전까지 여기서 시험해요)
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(ServerConfig.UseServer ? "Server ON" : "Server OFF", GUILayout.Width(110), GUILayout.Height(34))) ServerConfig.UseServer = !ServerConfig.UseServer;
            GUILayout.Label(ServerConfig.UseServer ? ServerSession.Status + " " + GardenPublisher.Last + (FriendCodeService.Claimed != null ? "\n" + PlayerProfile.FormattedCode : "") : "");
            GUILayout.EndHorizontal();

            // 산책길의 작은 발견 다시 놓기 (시험용)
            if (MeadowController.Active && GUILayout.Button("New finds", GUILayout.Height(34))) MeadowController.Instance.Finds.Renew();

            if (GUILayout.Button("Hide", GUILayout.Height(34))) visible = false;
            GUILayout.EndArea();
        }

        private static float Volume(string name, float now)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(string.Format("{0} {1:0.00}", name, now), GUILayout.Width(130));
            float v = GUILayout.HorizontalSlider(now, 0f, 1f, GUILayout.Height(30));
            GUILayout.EndHorizontal();
            return v;
        }
#endif
    }
}
