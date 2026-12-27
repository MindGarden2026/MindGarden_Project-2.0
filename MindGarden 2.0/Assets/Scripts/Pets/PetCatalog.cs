// =============================================================
// PetCatalog.cs
// 반려동물 종류 목록과 "이름 꾸밈말" 목록입니다. (Assets/Data/Pets/PetCatalog 파일 하나)
//  - Pets 목록에 PetDefinition 파일을 넣으면 입양 창에 나와요.
//  - Adjectives 의 꾸밈말을 골라 "졸린 고양이"처럼 이름을 만들어요.
//  - 직접 지은 이름은 여기 없어요. PetNames가 이 기기에만 따로 저장해요. (저장 파일이나 방문자에게 보내지 않아요)
// ※ 꾸밈말과 가격은 출시 전에 한 번 더 봐 주세요.
// =============================================================
using System;
using UnityEngine;

namespace MindGarden
{
    /// <summary>저장 파일에 들어가는 내 반려동물 한 마리 (종류 이름표 + 이름 꾸밈말 번호)</summary>
    [Serializable]
    public class PetEntry
    {
        public string defId;
        public int nameIndex;
        public int color;          // 털 색 번호 (PetDefinition의 Coats 순서, 2.0)
        public int affinity;       // 호감도 (줄어들지 않아요)
        public bool rewarded;      // 호감도가 가득 찼을 때의 선물을 이미 받았는지
        public string treatDay;    // 수확물을 간식으로 준 날 (yyyy-MM-dd). 하루에 한 번이에요
        public long lastFedTicks;  // 마지막으로 먹이를 준 시각 (UTC, 0이면 아직 한 번도 안 줬어요)
    }

    [CreateAssetMenu(fileName = "PetCatalog", menuName = "MindGarden/반려동물 목록")]
    public class PetCatalog : ScriptableObject
    {
        public PetDefinition[] pets;

        [Tooltip("이름 앞에 붙는 꾸밈말 (임시 문구)")]
        public string[] adjectives = { "졸린", "포근한", "느긋한", "말랑한", "조용한", "다정한" };

        [Tooltip("함께 지낼 수 있는 최대 마릿수")]
        public int maxPets = 3;
        [Tooltip("처음 몇 마리까지 무료로 데려올 수 있는지")]
        public int freeAdoptions = 1;

        [Tooltip("눌렀을 때 떠오르는 하트 그림")]
        public Sprite heartSprite;

        [Header("호감도 (먹이 주기) — 숫자를 바꿔서 느낌을 조절하세요")]
        [Tooltip("호감도의 최댓값")]
        public int affinityMax = 100;
        [Tooltip("먹이를 한 번 줄 때 오르는 호감도")]
        public int feedGain = 5;
        [Tooltip("수확물 간식을 줄 때 오르는 호감도 / 아주 좋아하는 간식일 때")]
        public int treatGain = 3, favoriteGain = 6;
        [Tooltip("먹이를 준 뒤, 다시 줄 수 있을 때까지 걸리는 시간(시간 단위). 시험할 때는 0.01처럼 작게 바꿔 보세요. 출시 전에는 5로 되돌려 주세요.")]
        public float feedCooldownHours = 5f;
        [Tooltip("먹이를 줄 수 있을 때 반려동물 머리 위에 뜨는 작은 그림")]
        public Sprite feedIcon;
        [Tooltip("호감도가 가득 찼을 때 받는 햇살 선물 (친구마다 딱 한 번)")]
        public int affinityReward = 30;
        [Tooltip("호감도 단계별 문구 (임시 문구). 앞에서부터 0~19%, 20~39%, 40~59%, 60~79%, 80% 이상이에요.")]
        public string[] affinityStages =
        {
            "아직 조금 낯설어해요",
            "곁에 와서 앉기 시작했어요",
            "꽤 편안해 보여요",
            "많이 좋아하고 있어요",
            "가장 좋은 친구가 됐어요",
        };

        /// <summary>지금 이 친구에게 먹이를 줄 수 있는지 (마지막으로 준 뒤 정해진 시간이 지났는지)</summary>
        public bool IsFeedReady(PetEntry e)
        {
            if (e == null) return false;
            if (e.lastFedTicks <= 0) return true;
            long now = DateTime.UtcNow.Ticks;
            if (now < e.lastFedTicks) return true;   // 기기 시계를 뒤로 돌렸어도 영영 못 주는 일은 없게
            return now - e.lastFedTicks >= FeedCooldownTicks;
        }

        public long FeedCooldownTicks
        {
            get { return (long)(Mathf.Max(0f, feedCooldownHours) * TimeSpan.TicksPerHour); }
        }

        /// <summary>호감도에 맞는 단계 문구</summary>
        public string StageText(int affinity)
        {
            if (affinityStages == null || affinityStages.Length == 0) return "";
            float t = affinityMax > 0 ? Mathf.Clamp01((float)affinity / affinityMax) : 0f;
            int i = Mathf.Min(affinityStages.Length - 1, Mathf.FloorToInt(t * affinityStages.Length));
            return affinityStages[i];
        }

        public PetDefinition Find(string id)
        {
            if (pets == null) return null;
            foreach (PetDefinition p in pets)
                if (p != null && p.id == id) return p;
            return null;
        }

        public string AdjectiveAt(int index)
        {
            if (adjectives == null || adjectives.Length == 0) return "";
            int i = ((index % adjectives.Length) + adjectives.Length) % adjectives.Length;
            return adjectives[i];
        }

        /// <summary>"졸린 고양이" 같은 이름</summary>
        public string DisplayName(PetDefinition def, int nameIndex)
        {
            string adj = AdjectiveAt(nameIndex);
            string name = def != null ? def.displayName : "";
            return string.IsNullOrEmpty(adj) ? name : adj + " " + name;
        }

        public string DisplayName(PetEntry e)
        {
            return e == null ? "" : DisplayName(Find(e.defId), e.nameIndex);
        }

        /// <summary>지금 petCount마리와 지낼 때 이 종류를 더 데려오는 데 드는 햇살 (처음 몇 마리는 0)</summary>
        public int CostFor(PetDefinition def, int petCount)
        {
            if (petCount < freeAdoptions) return 0;
            return def != null ? Mathf.Max(0, def.adoptPrice) : 0;
        }
    }
}
