using UnityEngine;

namespace MindGarden
{
    // 시험용 화면 표시 (에디터와 개발용 빌드에서만 보여요. 출시 빌드에서는 아무것도 안 나와요)
    //  - FPS(초당 화면 수), 풀 개수
    //  - 그래픽 품질 Low / Mid / High 바꾸기
    //  - 바람 세기 조절
    // 실기기에서 풀밭이 끊기지 않는지 확인할 때 써요.
    public class DevOverlay : MonoBehaviour
    {
        private static Rect screenRect;     // 화면 픽셀 기준 (왼쪽 위가 0)
        private static bool visible = true;

        private float fpsTimer, fps;
        private int frames;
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
            frames++;
            fpsTimer += Time.unscaledDeltaTime;
            if (fpsTimer >= 0.5f)
            {
                fps = frames / fpsTimer;
                frames = 0;
                fpsTimer = 0f;
            }

            countTimer -= Time.unscaledDeltaTime;
            if (countTimer <= 0f)
            {
                countTimer = 1f;
                grassCount = 0;
                foreach (GrassField g in FindObjectsByType<GrassField>(FindObjectsSortMode.None)) grassCount += g.InstanceCount;
            }
        }

        private void OnGUI()
        {
            float scale = Mathf.Max(1f, Screen.height / 1280f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.skin.label.fontSize = 18;
            GUI.skin.button.fontSize = 18;

            if (!visible)
            {
                Rect small = new Rect(10, 10, 70, 40);
                screenRect = new Rect(small.x * scale, small.y * scale, small.width * scale, small.height * scale);
                if (GUI.Button(small, "DEV")) visible = true;
                return;
            }

            Rect r = new Rect(10, 10, 330, 200);
            screenRect = new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale);
            GUI.Box(r, GUIContent.none);
            GUILayout.BeginArea(new Rect(r.x + 10, r.y + 8, r.width - 20, r.height - 16));

            GUILayout.Label(string.Format("FPS {0:0}   Grass {1}", fps, grassCount));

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

            if (GUILayout.Button("Hide", GUILayout.Height(34))) visible = false;
            GUILayout.EndArea();
        }
#endif
    }
}
