using UnityEngine;

namespace MindGarden
{
    // 직접 지어 준 반려동물 이름
    //  - 집 이름처럼 나만 볼 수 있어요. 친구와 방문자에게는 보내지 않고, 구글 계정을 연결했을 때만 내 정원과 함께 저장돼요.
    //  - 비워서 저장하면 "졸린 고양이" 같은 꾸밈말 이름으로 돌아가요.
    public static class PetNames
    {
        public const int MaxLength = 8;

        // 몇 번째로 데려온 어떤 친구인지로 기억해요 (데려온 친구는 떠나지 않아서 순서가 바뀌지 않아요)
        private static string Key(int index, string defId) { return "pet_name_" + index + "_" + defId; }

        /// <summary>직접 지은 이름. 없으면 빈 글자</summary>
        public static string Get(int index, string defId) { return index < 0 ? "" : PlayerPrefs.GetString(Key(index, defId), ""); }

        public static void Set(int index, string defId, string raw)
        {
            if (index < 0) return;
            string clean = Clean(raw);
            if (clean == null) PlayerPrefs.DeleteKey(Key(index, defId));
            else PlayerPrefs.SetString(Key(index, defId), clean);
            PlayerPrefs.Save();
        }

        /// <summary>쓸 수 있는 글자만 남긴 이름. 남는 글자가 없으면 null</summary>
        public static string Clean(string raw) { return PlayerProfile.SanitizeText(raw, MaxLength); }
    }
}
