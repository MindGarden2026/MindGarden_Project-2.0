// =============================================================
// HomeNames.cs
// 내가 지은 "집 이름"과 "방 이름"이에요.
//  - 이 기기 안에서만 쓰여요. 친구·방문자·서버에는 절대 보내지 않아요.
//  - 비워서 저장하면 처음 이름("우리 집" / "내 방")으로 돌아가요.
// =============================================================
using System;
using UnityEngine;

namespace MindGarden
{
    public static class HomeNames
    {
        public const string DefaultHouse = "우리 집";
        public const string DefaultRoom = "내 방";
        public const int MaxLength = 8;

        private const string HouseKey = "house_name";
        private const string RoomKey = "room_name";

        /// <summary>집 이름이나 방 이름이 바뀌면 알려 줘요</summary>
        public static event Action Changed;

        public static string House
        {
            get { string s = PlayerPrefs.GetString(HouseKey, ""); return s.Length > 0 ? s : DefaultHouse; }
        }

        public static string Room
        {
            get { string s = PlayerPrefs.GetString(RoomKey, ""); return s.Length > 0 ? s : DefaultRoom; }
        }

        /// <summary>화면에 보이는 방 이름 (적은 그대로)</summary>
        public static string RoomLabel
        {
            get { return Room; }
        }

        /// <summary>글자를 다듬어 저장해요. 비어 있으면 처음 이름으로 돌아가요.</summary>
        public static void SetHouse(string raw) { Set(HouseKey, raw); }
        public static void SetRoom(string raw) { Set(RoomKey, raw); }

        private static void Set(string key, string raw)
        {
            string clean = PlayerProfile.SanitizeText(raw, MaxLength);
            if (string.IsNullOrEmpty(clean)) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetString(key, clean);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }
    }
}
