// =============================================================
// EmotionEntry.cs
// 감정 기록 한 건(EmotionEntry)과 그 묶음(EmotionLog)입니다.
// 이 데이터는 기기 안에서만, 암호화되어 저장됩니다. (서버로 보내지 않음)
// =============================================================
using System;
using System.Collections.Generic;

namespace MindGarden
{
    /// <summary>감정 체크인 1회의 기록입니다.</summary>
    [Serializable]
    public class EmotionEntry
    {
        // 아래 필드는 소문자로 시작하는 public 변수여야 JsonUtility가 저장할 수 있어요.
        public long createdUnixSeconds; // 기록한 시각 (UTC, 초 단위)
        public int emotion;             // EmotionType을 숫자로 저장한 값
        public int intensity;           // 강도 1~3 (지금은 기본값 2만 사용)
        public string memo;             // 적은 글 (없으면 비어 있음)
        public string ask = "";         // 답한 질문 (질문 없이 썼으면 비어 있음)

        // 편하게 꺼내 쓰기 위한 읽기 전용 속성 (저장되지는 않아요)
        public EmotionType Emotion => (EmotionType)emotion;

        /// <summary>기록 시각을 사용자 기기의 현지 시간으로 바꿔 돌려줍니다.</summary>
        public DateTime LocalTime =>
            DateTimeOffset.FromUnixTimeSeconds(createdUnixSeconds).LocalDateTime;

        /// <summary>지금 시각으로 새 기록을 만듭니다.</summary>
        public static EmotionEntry Create(EmotionType type, int intensity = 2, string memo = "")
        {
            return new EmotionEntry
            {
                createdUnixSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                emotion = (int)type,
                intensity = Math.Max(1, Math.Min(3, intensity)),
                memo = memo ?? ""
            };
        }
    }

    /// <summary>
    /// 저장 파일 하나에 들어가는 전체 기록입니다.
    /// (JsonUtility는 List를 바로 저장하지 못해서 이렇게 감싸 줍니다.)
    /// </summary>
    [Serializable]
    public class EmotionLog
    {
        public int version = 1; // 나중에 저장 형식이 바뀔 때를 대비한 번호
        public List<EmotionEntry> entries = new List<EmotionEntry>();
    }
}
