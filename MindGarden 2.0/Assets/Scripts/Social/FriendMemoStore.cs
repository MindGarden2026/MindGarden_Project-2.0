// =============================================================
// FriendMemoStore.cs
// 친구마다 "내가 알아보기 위한 메모"를 적어 두는 곳이에요. (예: "회사 동기 지수")
//  - 이 기기 안(PlayerPrefs)에만 저장돼요. 서버·친구·방문자에게는 절대 보내지 않아요.
//  - 친구 목록 저장(friends.json / 나중의 서버)과 완전히 따로 둬서, 서버가 생겨도 섞이지 않아요.
//  - 친구를 삭제하거나 차단하면 메모도 함께 지워요.
// =============================================================
using UnityEngine;

namespace MindGarden
{
    public static class FriendMemoStore
    {
        public const int MaxLength = 12;
        private const string Prefix = "fmemo_";

        public static string Get(string friendId)
        {
            if (string.IsNullOrEmpty(friendId)) return "";
            return PlayerPrefs.GetString(Prefix + friendId, "");
        }

        public static bool Has(string friendId) { return Get(friendId).Length > 0; }

        /// <summary>메모를 저장해요. 비우면 메모가 지워져요. 저장된(다듬은) 값을 돌려줘요.</summary>
        public static string Set(string friendId, string raw)
        {
            if (string.IsNullOrEmpty(friendId)) return "";
            string clean = PlayerProfile.SanitizeText(raw, MaxLength) ?? "";
            if (clean.Length == 0) PlayerPrefs.DeleteKey(Prefix + friendId);
            else PlayerPrefs.SetString(Prefix + friendId, clean);
            PlayerPrefs.Save();
            return clean;
        }

        public static void Clear(string friendId)
        {
            if (string.IsNullOrEmpty(friendId)) return;
            PlayerPrefs.DeleteKey(Prefix + friendId);
            PlayerPrefs.Save();
        }

        /// <summary>목록에 크게 보여 줄 이름: 메모가 있으면 메모, 없으면 공개 닉네임</summary>
        public static string Display(string friendId, string nickname)
        {
            string m = Get(friendId);
            return m.Length > 0 ? m : nickname;
        }
    }
}
