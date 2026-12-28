using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MindGarden
{
    // 화면 전체의 분위기 (1.0과 같은 규칙)
    //  - 보통: 화면 가장자리를 아주 살짝 어둡게. 밤에는 조금 더요.
    //  - 높음: 밤에 밝은 불빛이 은은하게 번져요.
    //  - 낮음: 모두 꺼서 휴대폰이 가볍게 돌아가요.
    // 낮의 색은 그대로 두려고, 색 보정은 밤에만 조금 해요.
    public class GardenPostFx : MonoBehaviour
    {
        [SerializeField] private Camera cam;

        private VolumeProfile profile;
        private Bloom bloom;
        private ColorAdjustments color;
        private Vignette vignette;
        private float shown = -1f;

        private void Awake()
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            // 기본 프로필에 들어 있는 색 바꾸기(톤 매핑)는 끄고 우리 색을 그대로 보여 줘요
            Tonemapping tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.None);
            bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.scatter.Override(0.55f);
            bloom.tint.Override(new Color(1f, 0.96f, 0.88f));
            bloom.highQualityFiltering.Override(false);
            color = profile.Add<ColorAdjustments>(true);
            vignette = profile.Add<Vignette>(true);
            vignette.color.Override(new Color(0.12f, 0.09f, 0.16f));
            vignette.smoothness.Override(0.9f);
            vignette.rounded.Override(false);

            Volume volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        private void OnEnable()
        {
            GraphicsTier.Changed += OnTier;
            OnTier(GraphicsTier.Current);
        }

        private void OnDisable() { GraphicsTier.Changed -= OnTier; }

        private void OnDestroy()
        {
            if (profile != null) Destroy(profile);
        }

        private void OnTier(GraphicsTierLevel tier)
        {
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = tier != GraphicsTierLevel.Low;
            shown = -1f;
        }

        private void LateUpdate()
        {
            RenderWeight.Check();
            float night = DayLight.Night;
            if (Mathf.Abs(night - shown) < 0.004f) return;
            shown = night;
            bloom.active = GraphicsTier.Current == GraphicsTierLevel.High;
            bloom.intensity.Override(0.3f * night);
            color.saturation.Override(4f * night);
            color.contrast.Override(6f * night);
            vignette.intensity.Override(Mathf.Lerp(0.12f, 0.2f, night));
        }
    }
}
