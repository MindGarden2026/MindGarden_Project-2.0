// =============================================================
// GuestbookSettings.cs
// 방명록 관련 내 설정과 내 이름입니다. (기기 안에만 저장돼요)
//  - Closed: 켜면 "방명록 받기"를 멈춰요. 방문자는 이 정원에 인사를 남길 수 없어요.
//  - DisplayName: 인사에 붙는 내 이름. PlayerProfile의 닉네임(분위기+동물)을 그대로 써요.
// =============================================================
using System;
using UnityEngine;

namespace MindGarden
{
    public static class GuestbookSettings
    {
        private const string ClosedKey = "guestbook_closed";

        /// <summary>설정이 바뀌면 알려 줘요. (공개 정보를 다시 내보내는 데 써요)</summary>
        public static event Action Changed;

        public static bool Closed
        {
            get { return PlayerPrefs.GetInt(ClosedKey, 0) == 1; }
            set
            {
                PlayerPrefs.SetInt(ClosedKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>인사에 붙는 내 이름 (닉네임 조합. 친구 화면에서 바꿔요)</summary>
        public static string DisplayName
        {
            get { return PlayerProfile.DisplayName; }
        }
    }
}
