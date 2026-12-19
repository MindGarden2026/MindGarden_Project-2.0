// =============================================================
// ComfortCardLibrary.cs
// "위로 카드" 문구와 그림을 모아 둔 데이터 파일(ScriptableObject)입니다.
//
// 편집 방법:
//   Project 창에서 Assets/Data/Cards/ComfortCards 를 클릭 → Inspector의 Cards 목록에서
//   문구(Text)를 고치거나 카드(+)를 추가하세요.
//   카드 그림(PNG)은 각 카드의 Art 칸에 끌어다 놓으면 돼요.
//
// ※ 처음 들어 있는 문구는 AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요.
// ※ "Any Emotion"을 켜 두면 어떤 감정으로 와도 나올 수 있는 카드예요.
// =============================================================
using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace MindGarden
{
    [Serializable]
    public class ComfortCard
    {
        public string id;                        // 카드 이름표 (겹치지 않게)
        [TextArea(2, 5)] public string text;     // 카드에 적히는 문구
        public bool anyEmotion;                  // 켜면 어떤 감정에서든 나올 수 있음
        public EmotionType emotion;              // anyEmotion이 꺼져 있을 때, 이 감정에서 나옴
        public Sprite art;                       // 카드 그림 (비워 두면 기본 색 블록)
        public bool reviewed;                    // 사람이 검수를 마쳤는지 체크용
    }

    /// <summary>한 감정에 쓰는 그림 묶음 (여러 장 중 무작위로 나와요)</summary>
    [Serializable]
    public class EmotionArtSet
    {
        public EmotionType emotion;
        public Sprite[] arts;
    }

    [CreateAssetMenu(fileName = "ComfortCards", menuName = "MindGarden/Comfort Card Library")]
    public class ComfortCardLibrary : ScriptableObject
    {
        public List<ComfortCard> cards = new List<ComfortCard>();

        [Header("카드 그림 (디자이너 그림으로 바꿀 땐 여기 칸에 끌어다 놓으세요)")]
        [Tooltip("감정별 그림 묶음. 카드에 개별 그림(Art)이 없으면 여기서 무작위로 골라요.")]
        public List<EmotionArtSet> emotionArts = new List<EmotionArtSet>();
        [Tooltip("모든 감정에서 나오는 공용 카드에 쓰는 그림들")]
        public Sprite[] commonArts;

        [Tooltip("이 감정 전용 카드와 공용 카드가 섞여 있을 때, 전용 카드가 나올 확률(0~1). 클수록 지금 기분에 맞는 카드가 더 자주 나와요.")]
        [Range(0f, 1f)] public float emotionSpecificChance = 0.75f;

        // 최근에 보여 준 카드 (실행 중에만 기억해요). 같은 카드가 금방 다시 나오지 않게 해요.
        [NonSerialized] private readonly List<string> recent = new List<string>();
        private const int RecentMemory = 10;

        /// <summary>
        /// 카드 한 장을 고릅니다. emotion이 있으면 그 감정(또는 공용) 카드 중에서,
        /// 없으면 전체에서 고릅니다. avoidId와 같은 카드는 가능하면 피해요.
        /// </summary>
        public ComfortCard Pick(EmotionType? emotion, string avoidId)
        {
            List<ComfortCard> specific = new List<ComfortCard>();   // 이 감정 전용
            List<ComfortCard> common = new List<ComfortCard>();     // 어떤 감정에서나 나오는 공용
            foreach (ComfortCard c in cards)
            {
                if (c == null || string.IsNullOrEmpty(c.text)) continue;
                if (!emotion.HasValue) common.Add(c);
                else if (c.anyEmotion) common.Add(c);
                else if (c.emotion == emotion.Value) specific.Add(c);
            }

            // 감정을 고른 경우: 전용 카드가 있으면 대부분 전용에서, 가끔 공용에서 뽑아요
            List<ComfortCard> pool;
            if (specific.Count > 0 && (common.Count == 0 || Random.value < emotionSpecificChance)) pool = specific;
            else pool = common.Count > 0 ? common : specific;

            if (pool.Count == 0) return null;
            if (pool.Count == 1) return Remember(pool[0]);

            // 최근에 본 카드는 피해요. (남은 카드가 너무 적으면 기억을 줄여요)
            int avoidCount = Mathf.Min(recent.Count, pool.Count - 1);
            ComfortCard pick = null;
            for (int guard = 0; guard < 40; guard++)
            {
                ComfortCard c = pool[Random.Range(0, pool.Count)];
                if (c.id == avoidId) continue;
                bool seen = false;
                for (int k = recent.Count - avoidCount; k < recent.Count && !seen; k++)
                    if (recent[k] == c.id) seen = true;
                if (seen) continue;
                pick = c;
                break;
            }
            if (pick == null) pick = pool[Random.Range(0, pool.Count)];
            return Remember(pick);
        }

        // 최근에 보여 준 그림 (같은 그림이 연달아 나오지 않게)
        [NonSerialized] private Sprite lastArt;

        /// <summary>
        /// 카드에 쓸 그림을 고릅니다.
        /// 1) 카드 자신의 Art가 있으면 그것  2) 공용 카드면 공용 그림  3) 아니면 그 카드 감정의 그림 묶음.
        /// currentEmotion은 공용 카드일 때 지금 기분의 그림을 쓰기 위한 값이에요. 없으면 null을 돌려줘요.
        /// </summary>
        public Sprite PickArt(ComfortCard card, EmotionType? currentEmotion)
        {
            if (card == null) return null;
            if (card.art != null) return card.art;

            Sprite[] set = null;
            if (card.anyEmotion)
            {
                // 공용 카드: 지금 기분이 있으면 그 감정 그림, 없으면 공용 그림
                if (currentEmotion.HasValue && Random.value < 0.5f) set = FindSet(currentEmotion.Value);
                if (set == null || set.Length == 0) set = commonArts;
            }
            else set = FindSet(card.emotion);

            if (set == null || set.Length == 0) return null;
            Sprite pick = set[Random.Range(0, set.Length)];
            for (int guard = 0; guard < 10 && set.Length > 1 && (pick == null || pick == lastArt); guard++)
                pick = set[Random.Range(0, set.Length)];
            lastArt = pick;
            return pick;
        }

        private Sprite[] FindSet(EmotionType e)
        {
            foreach (EmotionArtSet s in emotionArts)
                if (s != null && s.emotion == e) return s.arts;
            return null;
        }

        private ComfortCard Remember(ComfortCard c)
        {
            if (c == null || string.IsNullOrEmpty(c.id)) return c;
            recent.Add(c.id);
            if (recent.Count > RecentMemory) recent.RemoveAt(0);
            return c;
        }
    }
}
