using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MindGarden
{
    // 휴대폰이 덜 힘들게 그리는 무게 조절. 그래픽 품질(낮음/보통/높음)을 따라가요.
    //  - 구멍이 없는 재질은 투명한 자리를 찾지 않아요.
    //  - 화면이 아주 촘촘한 휴대폰은 3D 그림만 조금 작게 그려서 키워요. 글자와 단추는 늘 또렷해요.
    //  - 에디터에서는 화면 크기를 바꾸지 않아요 (설정 파일이 바뀌지 않게).
    public static class RenderWeight
    {
        private static int seenShort;
        private static bool sharp;
        private static float startScale = 1f;

        /// <summary>시험용: 가볍게 그리기를 모두 끄기</summary>
        public static bool Off { get; private set; }
        private static float tryScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            seenShort = 0;
            sharp = Off = false;
            tryScale = 0f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Begin()
        {
            UniversalRenderPipelineAsset urp = Pipeline;
            if (urp != null) startScale = urp.renderScale;
            GraphicsTier.Changed -= OnTier;
            GraphicsTier.Changed += OnTier;
            Apply();
        }

        private static UniversalRenderPipelineAsset Pipeline { get { return GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; } }

        private static void OnTier(GraphicsTierLevel tier) { Apply(); }

        /// <summary>화면 크기가 바뀌었는지 봐요 (접는 휴대폰을 펼쳤을 때)</summary>
        public static void Check()
        {
            if (Mathf.Min(Screen.width, Screen.height) != seenShort) Apply();
        }

        /// <summary>사진을 찍는 동안은 줄이지 않고 그려요</summary>
        public static void Sharp(bool on)
        {
            sharp = on;
            Apply();
        }

        /// <summary>시험용: 예전처럼 그려 보기, 3D를 더 작게 그려 보기 (0이면 품질에 맞게)</summary>
        public static void Try(bool off, float scale = 0f)
        {
            Off = off;
            tryScale = scale;
            Apply();
        }

        private static void Apply()
        {
            seenShort = Mathf.Min(Screen.width, Screen.height);
#if !UNITY_EDITOR
            UniversalRenderPipelineAsset urp = Pipeline;
            if (urp == null || seenShort <= 0) return;
            GraphicsTierLevel tier = GraphicsTier.Current;
            // 화면의 짧은 쪽을 이만큼까지만 그려요
            float most = tier == GraphicsTierLevel.Low ? Mathf.Min(seenShort * 0.8f, 864f) : tier == GraphicsTierLevel.High ? 1440f : 1080f;
            float scale = Off || sharp ? startScale : Mathf.Min(startScale, most / seenShort);
            if (tryScale > 0f) scale = tryScale;
            if (Mathf.Abs(urp.renderScale - scale) > 0.004f) urp.renderScale = scale;
#endif
        }

        /// <summary>지금 3D 그림을 그리는 크기 (1 = 화면 그대로)</summary>
        public static float Scale { get { return Pipeline != null ? Pipeline.renderScale : 1f; } }

        // ---------- MindGarden/Plant 재질 ----------

        /// <summary>구멍이 없는 재질의 표시. 켜져 있으면 셰이더가 투명한 자리를 찾지 않아서 가벼워요</summary>
        public const string Solid = "_MG_SOLID";
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        /// <summary>집을 비쳐 보이게 하기 (1 = 그대로). 비칠 때만 점무늬로 솎아 내요</summary>
        public static void Fade(Material m, float alpha)
        {
            m.SetFloat(FadeId, alpha);
            if (alpha < 1f || Off) m.DisableKeyword(Solid); else m.EnableKeyword(Solid);
        }
    }
}
