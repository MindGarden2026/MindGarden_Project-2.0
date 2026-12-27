using System;
using UnityEngine;

namespace MindGarden
{
    // 친구 기능(서버)을 쓸지 정하는 스위치
    //  - 처음에는 꺼져 있어요. 꺼져 있으면 아무것도 서버로 가지 않고 모든 것이 기기 안에서만 움직여요.
    //  - 켜면 공개 정보만 올려요: 닉네임 단어 번호, 친구 코드, 옷차림, 정원 모습(가구·집·나무·반려동물 종류).
    //  - 감정 기록, 일기, 부를 이름, 친구 메모, 날씨(마음을 짐작할 수 있어서), 햇살과 식물 진행은 어떤 경우에도 올리지 않아요.
    public static class ServerConfig
    {
        private const string Key = "friends_on";

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Changed = null; }

        public static bool UseServer
        {
            get { return PlayerPrefs.GetInt(Key, 0) == 1; }
            set
            {
                if (UseServer == value) return;
                PlayerPrefs.SetInt(Key, value ? 1 : 0);
                PlayerPrefs.Save();
                if (Changed != null) Changed();
            }
        }
    }
}
