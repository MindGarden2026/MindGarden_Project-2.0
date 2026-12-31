// =============================================================
// EmotionType.cs
// 게임에서 사용하는 감정 8가지 + [기타]를 정의합니다.
//
// ※ 숫자(Calm = 0 ...)는 저장 파일에 그대로 기록됩니다.
//    나중에 순서를 바꾸거나 중간에 끼워 넣으면 예전 기록이 엉뚱한
//    감정으로 읽히니, 새 감정은 항상 맨 아래에 추가하세요.
// =============================================================
namespace MindGarden
{
    public enum EmotionType
    {
        Calm = 0,     // 평온
        Joy = 1,      // 기쁨
        Tired = 2,    // 피곤
        Sad = 3,      // 우울
        Anxious = 4,  // 불안
        Angry = 5,    // 화남
        Lonely = 6,   // 외로움
        Numb = 7,     // 무감각
        Other = 8,    // 기타 (말로 하기 어려운 기분. 한 줄 글과 함께 기록할 수 있어요)
        Note = 9      // 기분 없이 쓴 일기. 기분 고르기에는 나오지 않고, 정원의 풍경도 바꾸지 않아요
    }

    /// <summary>
    /// EmotionType에 붙여 쓰는 도우미 함수 모음입니다.
    /// 사용 예: EmotionType.Calm.ToKorean()  →  "평온"
    /// </summary>
    public static class EmotionTypeExtensions
    {
        public static string ToKorean(this EmotionType type)
        {
            switch (type)
            {
                case EmotionType.Calm:    return "평온";
                case EmotionType.Joy:     return "기쁨";
                case EmotionType.Tired:   return "피곤";
                case EmotionType.Sad:     return "우울";
                case EmotionType.Anxious: return "불안";
                case EmotionType.Angry:   return "화남";
                case EmotionType.Lonely:  return "외로움";
                case EmotionType.Numb:    return "무감각";
                case EmotionType.Other:   return "기타";
                case EmotionType.Note:    return "일기";
                default:                  return type.ToString();
            }
        }
    }
}
