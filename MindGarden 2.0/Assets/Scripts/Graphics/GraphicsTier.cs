using System;
using UnityEngine;

namespace MindGarden
{
    public enum GraphicsTierLevel { Low = 0, Medium = 1, High = 2 }

    // 그래픽 품질(낮음/보통/높음)을 기억하고, 바뀌면 알려 줘요.
    //  - 풀 개수, 화면 분위기(GardenPostFx), 반딧불·꽃가루(GardenAmbientFx)가 따라가요.
    //  - (1.0의 GraphicsQuality를 옮길 때 이 파일과 합칠 예정)
    public static class GraphicsTier
    {
        private const string PrefKey = "mg_graphics_tier";
        private static bool loaded;
        private static GraphicsTierLevel current = GraphicsTierLevel.Medium;

        public static event Action<GraphicsTierLevel> Changed;

        public static GraphicsTierLevel Current
        {
            get { Load(); return current; }
        }

        public static void Set(GraphicsTierLevel level)
        {
            Load();
            if (level == current) return;
            current = level;
            PlayerPrefs.SetInt(PrefKey, (int)level);
            PlayerPrefs.Save();
            if (Changed != null) Changed(level);
        }

        /// <summary>풀 개수 배율 ('높음' = 1)</summary>
        public static float GrassDensityScale
        {
            get
            {
                switch (Current)
                {
                    case GraphicsTierLevel.Low: return 0.35f;
                    case GraphicsTierLevel.High: return 1f;
                    default: return 0.65f;
                }
            }
        }

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            current = (GraphicsTierLevel)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, (int)GraphicsTierLevel.Medium), 0, 2);
        }
    }
}
