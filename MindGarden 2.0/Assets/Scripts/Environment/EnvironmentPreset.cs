// =============================================================
// EnvironmentPreset.cs
// "환경 한 벌"의 설정값을 담는 데이터 파일(ScriptableObject)입니다.
// (하늘 색, 조명 색·밝기, 글자 색, 날씨 효과, 배경 이미지)
//
// 디자이너가 값을 바꾸는 방법:
//   Project 창에서 Assets/Data/Environment 안의 프리셋을 클릭 → Inspector에서 수정
//   배경 이미지(PNG)가 나오면 "Background Sprite" 칸에 끌어다 놓기
//
// ※ 프리셋 이름은 날씨·풍경 이름만 씁니다. ("슬픈 비" 같은 감정 이름 금지)
//   방문자에게 공개되는 것은 이 환경 정보뿐이라, 이름만 보고 감정을 짐작할 수 없어야 해요.
// =============================================================
using UnityEngine;

namespace MindGarden
{
    /// <summary>환경 종류. 숫자는 저장/동기화에 쓰일 수 있으니 순서를 바꾸지 마세요.</summary>
    public enum EnvironmentId
    {
        ClearMorning = 0,   // 맑은 아침
        FlowerDay = 1,      // 꽃잎 날리는 낮
        LightMist = 2,      // 옅은 안개
        RainyEvening = 3,   // 비 오는 저녁
        FireflyForest = 4,  // 반딧불 숲
        Shower = 5,         // 소나기
        SunsetStars = 6,    // 노을과 별
        QuietMorning = 7,   // 고요한 안개 낀 아침
        Snow = 8,           // 눈 내리는 날 (날씨 전용)
        Cloudy = 9,         // 구름 많은 날 (날씨 전용)
        Overcast = 10       // 흐린 날 (날씨 전용)
    }

    /// <summary>날씨 효과(파티클) 종류</summary>
    public enum EffectType
    {
        None = 0,
        Rain = 1,
        Shower = 2,
        Petals = 3,
        Fireflies = 4,
        Mist = 5,
        Stars = 6,
        Snow = 7
    }

    [CreateAssetMenu(fileName = "EnvironmentPreset", menuName = "MindGarden/Environment Preset")]
    public class EnvironmentPreset : ScriptableObject
    {
        public EnvironmentId id;
        public string displayName = "맑은 아침";

        [Header("하늘과 조명")]
        public Color skyColor = new Color(0.81f, 0.91f, 0.96f);   // 화면 배경색
        public Color lightColor = Color.white;                     // 전체 조명 색
        [Range(0f, 2f)] public float lightIntensity = 1f;          // 전체 조명 밝기
        public Color textColor = new Color(0.23f, 0.23f, 0.27f);   // 화면 위 글자 색 (밝은 하늘엔 어두운 글자)

        [Header("하늘 그라데이션 (위 → 아래)")]
        // 알파(A)가 0이면 위 'Sky Color' 한 가지 색만 쓰는 옛 방식으로 동작해요.
        public Color skyTopColor = new Color(0f, 0f, 0f, 0f);
        public Color skyBottomColor = new Color(0f, 0f, 0f, 0f);

        [Header("화면 덮개 (분위기)")]
        public Color tintColor = new Color(1f, 0.6f, 0.4f, 0f);    // 전체 색조 (A = 진하기, 0이면 없음)
        [Range(0f, 1f)] public float nightAmount = 0f;              // 밤 어둠 (0 = 없음)
        [Range(0f, 1f)] public float fogAmount = 0f;                // 안개 (0 = 없음)

        [Header("가로등")]
        [Range(0f, 1f)] public float lampGlow = 0f;                 // 가로등 불빛 세기 (0 = 꺼짐)

        [Header("날씨 효과")]
        public EffectType effect = EffectType.None;

        [Header("배경 이미지 (선택 - 디자이너 PNG를 여기에 드래그)")]
        public Sprite backgroundSprite;
    }
}
