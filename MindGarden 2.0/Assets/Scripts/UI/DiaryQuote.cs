using System;
using UnityEngine;

namespace MindGarden
{
    // 일기장 마지막 쪽에 나오는 명언 한 줄.
    // (2.0: 1.0의 DiaryBookUI.cs 안에 있던 것을 따로 떼어 냈어요. DiaryQuoteBank가 이걸 써요.)
    [Serializable]
    public class DiaryQuote
    {
        [TextArea(1, 3)] public string text;
        public string author;
        [Tooltip("이 감정일 때 어울려요. 비워 두면 어떤 날에도 나와요.")]
        public EmotionType[] emotions;
    }
}
