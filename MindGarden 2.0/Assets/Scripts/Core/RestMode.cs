// =============================================================
// RestMode.cs
// "쉬어 가기" 설정입니다. (기기 안에만 저장돼요. 다른 사람에게는 보이지 않아요)
//
//  켜면 "먼저 다가오는 것"이 조용해져요.
//   - 몽이가 먼저 인사하거나, 할 일을 슬쩍 알려 주는 말을 하지 않아요. (눌렀을 때 하는 말은 그대로예요)
//   - 반려동물 머리 위에 먹이 알림 그림이 뜨지 않아요.
//   - 기분을 고른 뒤 "일기를 써볼래요?" 카드가 뜨지 않아요.
//   - 휴대폰 알림을 보내지 않아요. (GardenNotices)
//
//  ※ 정원, 식물, 반려동물은 그대로예요. 쉬는 동안 아무것도 시들거나 사라지지 않아요.
//  ※ 쉬어 가기를 켜고 끄는 건 언제든, 몇 번이든 괜찮아요. 기록이나 횟수는 남기지 않아요.
// =============================================================
using System;
using UnityEngine;

namespace MindGarden
{
    public static class RestMode
    {
        private const string Key = "rest_mode";

        /// <summary>켜고 끌 때 알려 줘요. 이미 보이는 알림 그림 같은 것을 바로 바꾸는 데 써요.</summary>
        public static event Action Changed;

        public static bool On
        {
            get { return PlayerPrefs.GetInt(Key, 0) == 1; }
            set
            {
                if (On == value) return;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
    }
}
