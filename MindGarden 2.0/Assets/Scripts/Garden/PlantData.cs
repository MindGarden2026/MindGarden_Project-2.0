// =============================================================
// PlantData.cs
// 식물 한 종류의 설정값입니다. (ScriptableObject = 설정 파일)
//
// 성장 4단계:  0 씨앗  →  1 새싹  →  2 성장  →  3 완성
//
// 디자이너가 값을 바꾸는 방법:
//   Project 창의 Assets/Data/Plants 안에서 식물을 클릭 → Inspector에서 수정
//   - 단계별 이미지(PNG)는 "Stage Sprites" 4칸에 끌어다 놓기
//   - 실제 PNG를 넣었다면 "Stage Scales"는 전부 1, "Stage Colors"는 전부 흰색으로 바꾸세요.
//     (지금 값은 동그라미 더미 이미지를 크기·색으로 흉내 내기 위한 값이에요.)
// =============================================================
using UnityEngine;

namespace MindGarden
{
    /// <summary>씨앗 가게·고르기 창·도감에서 나누는 종류 (저장 순서라 가운데에 끼워 넣지 마세요)</summary>
    public enum PlantKind { Flower, Crop, Tree }

    /// <summary>특별한 식물의 씨앗을 만날 수 있는 때 (저장 순서라 가운데에 끼워 넣지 마세요)</summary>
    public enum RareWhen { Always, Night, Dawn, Rain, Snow, Sunny }

    [CreateAssetMenu(fileName = "Plant", menuName = "MindGarden/Plant Data")]
    public class PlantData : ScriptableObject
    {
        public const int StageCount = 4;

        public string id = "dandelion";      // 저장 파일에 기록되는 이름. 한번 정하면 바꾸지 마세요!
        public string displayName = "민들레";
        [Tooltip("꽃 / 채소·열매 / 나무")]
        public PlantKind kind = PlantKind.Flower;

        [Header("도감")]
        [TextArea(2, 4), Tooltip("도감에 보이는 짧은 소개. 비워 두면 소개 없이 이름과 자라는 모습만 보여요.")]
        public string description = "";

        [Header("성장 시간 (심은 뒤 흐른 시간, 단위: 시간)")]
        public float hoursToSprout = 1f;      // 이 시간이 지나면 새싹
        public float hoursToGrowing = 4f;     // 이 시간이 지나면 성장
        public float hoursToComplete = 8f;    // 이 시간이 지나면 완성

        [Header("단계별 3D 모델 - 씨앗, 새싹, 성장, 완성 (프리팹을 여기에 드래그)")]
        public GameObject[] stageModels = new GameObject[StageCount];

        [Header("단계별 이미지 - 씨앗, 새싹, 성장, 완성 (PNG를 여기에 드래그)")]
        public Sprite[] stageSprites = new Sprite[StageCount];

        [Header("단계별 크기와 색 (더미용)")]
        public float[] stageScales = { 0.3f, 0.5f, 0.85f, 1.15f };
        public Color[] stageColors =
        {
            new Color(0.55f, 0.40f, 0.30f),
            new Color(0.65f, 0.85f, 0.50f),
            new Color(0.45f, 0.75f, 0.40f),
            new Color(1f, 0.85f, 0.30f)
        };

        [Header("씨앗")]
        public Sprite seedIcon;                  // 씨앗 아이콘 PNG (비워 두면 완성 단계 이미지를 대신 써요)
        public Sprite seedPicture;               // 봉투에 담긴 실제 씨앗 모양 PNG (도감에서 보여요)
        public int starterSeeds = 3;             // 처음 시작할 때 받는 씨앗 수
        public int seedsReturned = 1;            // 수확하면 돌려받는 씨앗 수 (씨앗이 바닥나지 않게)
        [Min(0), Tooltip("씨앗 가게에서 씨앗 1개의 햇살 값이에요. 0이면 가게에 진열하지 않아요. 출시 전에 밭 넓히기·가구 값과 함께 다시 맞춰요.")]
        public int seedPrice = 3;                // 씨앗 가게에서 1개 가격 (햇살)

        [Header("수확 (수확물 ID를 비워 두면 수확하지 않는 식물이에요 - 예: 나무)")]
        public string harvestItemId = "";        // 저장 파일에 기록되는 이름. 한번 정하면 바꾸지 마세요!
        public string harvestItemName = "";      // 화면에 보이는 이름
        public Sprite harvestIcon;               // 수확물 아이콘 PNG
        public int harvestSunshine = 0;          // 거둘 때 받는 햇살 (0이면 자라는 시간에 맞춰 저절로: 3시간에 1)
        public int harvestAmount = 1;            // 한 번 수확할 때 얻는 수

        [Header("특별한 식물 (거둘 때 드물게 나오는 씨앗. 보통 식물은 비워 두세요)")]
        [Tooltip("어떤 식물을 거둘 때 나오는지 (그 식물의 id)")]
        public string rareOf = "";
        public RareWhen rareWhen = RareWhen.Always;
        [TextArea(1, 2), Tooltip("도감에서 몽이가 해 주는 귀띔")]
        public string rareHint = "";
        [Tooltip("찾았을 때 이름 아래의 한 줄")]
        public string rareFound = "";
        [Tooltip("찾은 화면의 색: 바탕, 가운데 번짐, 빛줄기, 빛")]
        public Color rareDeep = Color.black, rareMid = Color.gray, rareRay = Color.white, rareGlow = Color.white;
        public Sprite[] rarePetals = new Sprite[0];
        public Sprite rareWreath;

        /// <summary>특별한 식물인지. 가게에서 팔지 않고, 거두다가 드물게 씨앗이 나와요</summary>
        public bool IsRare { get { return !string.IsNullOrEmpty(rareOf); } }

        [Header("온실에서 만나는 꽃 (보통 식물은 비워 두세요)")]
        [Tooltip("어떤 꽃에 새 색이 든 것인지 (그 꽃의 id)")]
        public string mixOf = "";

        /// <summary>온실에서 만나는 꽃인지. 가게에서 팔지 않고, 꽃 두 송이를 나란히 심으면 씨앗이 맺혀요</summary>
        public bool IsMix { get { return !string.IsNullOrEmpty(mixOf); } }

        /// <summary>특별한 식물이나 온실 꽃인지 (가게와 재료에서 빼요)</summary>
        public bool IsSpecial { get { return IsRare || IsMix; } }

        /// <summary>수확할 수 있는 식물인지</summary>
        public bool IsHarvestable { get { return !string.IsNullOrEmpty(harvestItemId); } }

        /// <summary>거두거나 옮겨 심을 때 받는 햇살. 오래 기다린 식물일수록 많아요</summary>
        public int HarvestSunshine { get { return harvestSunshine > 0 ? harvestSunshine : Mathf.Max(2, Mathf.RoundToInt(hoursToComplete / 3f)); } }

        /// <summary>수확물 하나를 이웃에게 나눌 때 받는 햇살</summary>
        public int ShareSunshine { get { return Mathf.Max(1, Mathf.CeilToInt(hoursToComplete / 12f)) * (IsRare ? 2 : 1); } }

        /// <summary>씨앗 아이콘 (없으면 완성 단계 이미지)</summary>
        public Sprite GetSeedSprite() { return seedIcon != null ? seedIcon : GetSprite(StageCount - 1); }

        /// <summary>씨앗 아이콘에 입힐 색 (PNG가 있으면 흰색 = 원래 색 그대로)</summary>
        public Color GetSeedTint() { return seedIcon != null ? Color.white : GetColor(StageCount - 1); }

        public Sprite GetHarvestSprite() { return harvestIcon != null ? harvestIcon : GetSprite(StageCount - 1); }

        public Color GetHarvestTint() { return harvestIcon != null ? Color.white : GetColor(StageCount - 1); }

        /// <summary>자란 시간(초)으로 현재 단계(0~3)를 알려 줍니다.</summary>
        public int GetStage(float growSeconds)
        {
            float hours = growSeconds / 3600f;
            if (hours >= hoursToComplete) return 3;
            if (hours >= hoursToGrowing) return 2;
            if (hours >= hoursToSprout) return 1;
            return 0;
        }

        /// <summary>
        /// 식물 정보 창의 진행 막대용 값(0~1). 심은 순간 0, 완성되는 순간 100%이고
        /// 그 사이를 시간에 따라 끊김 없이 천천히 올라가요. (단계가 바뀌어도 막대가 튀지 않아요)
        /// </summary>
        public float GetProgress(float growSeconds)
        {
            float total = Mathf.Max(0.0001f, hoursToComplete * 3600f);
            return Mathf.Clamp01(growSeconds / total);
        }

        /// <summary>단계에 맞는 3D 모델. 비어 있으면 null.</summary>
        public GameObject GetModel(int stage)
        {
            return stageModels != null && stage >= 0 && stage < stageModels.Length ? stageModels[stage] : null;
        }

        /// <summary>단계에 맞는 이미지. 그 단계 칸이 비었으면 다른 칸의 이미지를 대신 씁니다.</summary>
        public Sprite GetSprite(int stage)
        {
            if (stageSprites != null && stage >= 0 && stage < stageSprites.Length && stageSprites[stage] != null)
                return stageSprites[stage];

            if (stageSprites != null)
                foreach (Sprite s in stageSprites)
                    if (s != null) return s;
            return null;
        }

        public float GetScale(int stage)
        {
            if (stageScales != null && stage >= 0 && stage < stageScales.Length) return stageScales[stage];
            return 1f;
        }

        public Color GetColor(int stage)
        {
            if (stageColors != null && stage >= 0 && stage < stageColors.Length) return stageColors[stage];
            return Color.white;
        }
    }
}
