using UnityEngine;

namespace MindGarden
{
    // 시험용 화면 표시 (에디터와 개발용 빌드에서만 보여요. 출시 빌드에서는 아무것도 안 나와요)
    //  - FPS(초당 화면 수), 풀 개수, 그리기 횟수(Draw / SetPass / 삼각형), CPU·GPU가 걸린 시간
    //  - 그래픽 품질 Low / Mid / High 바꾸기
    //  - 바람 세기 조절, 시각과 날씨 바꿔 보기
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
        private Unity.Profiling.ProfilerRecorder draws, setPasses, triangles;
        private readonly FrameTiming[] timing = new FrameTiming[1];
        private double cpuSum, gpuSum;
        private int timingCount;
        private float cpuMs, gpuMs;
        private long drawMax, passMax, triMax, drawShown, passShown, triShown;     // 0.5초 동안 가장 큰 값

        private void OnEnable()
        {
            draws = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
            setPasses = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
            triangles = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
        }

        private void OnDisable()
        {
            draws.Dispose();
            setPasses.Dispose();
            triangles.Dispose();
        }

        private void Update()
        {
            if (draws.Valid) drawMax = System.Math.Max(drawMax, draws.LastValue);
            if (setPasses.Valid) passMax = System.Math.Max(passMax, setPasses.LastValue);
            if (triangles.Valid) triMax = System.Math.Max(triMax, triangles.LastValue);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                cpuSum += timing[0].cpuMainThreadFrameTime;
                gpuSum += timing[0].gpuFrameTime;
                timingCount++;
            }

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
                cpuMs = timingCount > 0 ? (float)(cpuSum / timingCount) : 0f;
                gpuMs = timingCount > 0 ? (float)(gpuSum / timingCount) : 0f;
                cpuSum = gpuSum = 0;
                timingCount = 0;
                drawShown = drawMax;
                passShown = passMax;
                triShown = triMax;
                drawMax = passMax = triMax = 0;
            }

            countTimer -= Time.unscaledDeltaTime;
            if (countTimer <= 0f)
            {
                countTimer = 1f;
                grassCount = MeadowGrass.Drawn + GrassField.Drawn;      // 화면에 보낸 것만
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

            // 꽉 찬 정원 시험: 재는 동안에는 이 창이 결과를 바꾸지 않게 줄여 둬요
            GardenLoadTest test = GardenLoadTest.Instance;
            if (test != null && test.Result != null)
            {
                Rect wide = new Rect(10, top, Mathf.Min(620f, Screen.width / scale - 20f), 400);
                screenRect = new Rect(wide.x * scale, wide.y * scale, wide.width * scale, wide.height * scale);
                GUI.Box(wide, GUIContent.none);
                GUI.Box(wide, GUIContent.none);
                GUI.skin.label.fontSize = 15;
                GUI.Label(new Rect(wide.x + 12, wide.y + 8, wide.width - 24, 340), test.Result);
                if (!test.Running && GUI.Button(new Rect(wide.x + 12, wide.yMax - 48, 140, 38), "Close")) test.Clear();
                return;
            }

            Rect r = new Rect(10, top, 360, 782);
            screenRect = new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale);
            GUI.Box(r, GUIContent.none);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 8, r.width - 20, r.height - 16));

            // 어디서 돌고 있는지 (Editor면 PC 성능이라 폰 기준이 아니에요)
            string where = Application.isEditor ? "Editor(PC)" : Application.platform.ToString();
            GUILayout.Label(string.Format("{0}   Grass {1}", where, grassCount));
            // 16.6ms 이하 = 60fps, 33.3ms 이하 = 30fps. Worst는 0.5초 동안 가장 느린 한 프레임(끊김 확인용)
            GUILayout.Label(string.Format("FPS {0:0}/{3}  {1:0.0}ms  Worst {2:0.0}ms",
                fps, frameMs, worstMs, Application.targetFrameRate));
            // CPU와 GPU 가운데 큰 쪽이 화면을 늦추는 쪽이에요 (0.0이면 이 기기에서는 잴 수 없어요)
            GUILayout.Label(string.Format("CPU {0:0.0}ms   GPU {1:0.0}ms", cpuMs, gpuMs));
            GUILayout.Label(string.Format("Draw {0}   Pass {1}   Tri {2}k", drawShown, passShown, triShown / 1000));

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

            // 서버 상태 (시험용)
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(ServerConfig.UseServer ? "Server ON" : "Server OFF", GUILayout.Width(110), GUILayout.Height(34))) ServerConfig.UseServer = !ServerConfig.UseServer;
            GUILayout.Label(ServerConfig.UseServer ? ServerSession.Status + " " + GardenPublisher.Last + (FriendCodeService.Claimed != null ? "\n" + PlayerProfile.FormattedCode : "") : "");
            GUILayout.EndHorizontal();

            // 휴대폰 알림 시험: 누른 뒤 홈 화면으로 나가 있으면 10~20초 뒤에 떠요. 지금 나가면 보낼 알림은 Console에 적어요
            if (GardenNotices.Instance != null && GUILayout.Button("Notice test (10s)", GUILayout.Height(36))) GardenNotices.Instance.Test();

            // 꽉 찬 정원에서 얼마나 무거운지 재기 (40초쯤 걸려요)
            if (!MeadowController.Active && !VisitController.Active && GUILayout.Button("Full garden test (40s)", GUILayout.Height(36))) GardenLoadTest.Begin(gameObject);

            // 산책길의 작은 발견 다시 놓기 (시험용)
            if (MeadowController.Active && GUILayout.Button("New finds", GUILayout.Height(34))) MeadowController.Instance.Finds.Renew();

            // 튜토리얼을 처음부터 시험하기: 원래 정원은 따로 두고 게임을 꺼요. 다시 켜면 새 정원, 한 번 더 누르면 원래 정원이에요
            if (GUILayout.Button(ProgressStore.IsTesting ? "Tutorial test: back to my garden" : "Tutorial test: new garden", GUILayout.Height(36)))
            {
                ProgressStore.SwapTestGarden();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }

            if (GUILayout.Button("Hide", GUILayout.Height(34))) visible = false;
            GUILayout.EndArea();
        }

#endif
    }
}
