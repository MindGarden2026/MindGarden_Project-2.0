// =============================================================
// JournalSettings.cs
// 일기(감정 기록 메모) 관련 설정입니다. (기기 안에만 저장돼요)
//   - 기분을 고른 뒤 "오늘 있었던 일을 적어볼래요?" 카드를 띄울지 (기본: 켜짐)
// =============================================================
using UnityEngine;

namespace MindGarden
{
    public static class JournalSettings
    {
        private const string AskKey = "journal_ask_after_checkin";

        public static bool AskAfterCheckIn
        {
            get { return PlayerPrefs.GetInt(AskKey, 1) == 1; }
            set
            {
                PlayerPrefs.SetInt(AskKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }
    }
}
