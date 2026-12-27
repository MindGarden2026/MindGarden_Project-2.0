// =============================================================
// PublicGardenData.cs
// 친구가 놀러 왔을 때 보여 줄 "공개용 정원 정보" (2.0)
//
// ★ 원칙: 겉모습만 담아요.
//   - 옷차림, 놓은 가구, 집 자리, 옮겨 심은 나무, 반려동물의 종류와 털 색
//   - 감정 기록, 일기, 이름, 메모, 햇살, 밭의 식물은 담지 않아요.
//   - 날씨도 담지 않아요. 2.0의 정원 날씨는 오늘의 마음을 따라 바뀌어서, 친구가 기분을 짐작할 수 있어요.
//   (필드를 새로 더하기 전에 "이걸로 마음을 짐작할 수 있나?"를 꼭 확인하세요.)
// =============================================================
using System;
using System.Collections.Generic;

namespace MindGarden
{
    [Serializable]
    public class PublicAppearanceEntry
    {
        public int slot;      // AvatarSlot 번호
        public string id;     // 상점 아이템 id
    }

    /// <summary>옷차림만 따로 (친구 목록 카드에 보여요)</summary>
    [Serializable]
    public class PublicLook
    {
        public List<PublicAppearanceEntry> items = new List<PublicAppearanceEntry>();
    }

    [Serializable]
    public class PublicFurnitureEntry
    {
        public string id;
        public int gx;
        public int gy;
        public int turn;
    }

    [Serializable]
    public class PublicTreeEntry
    {
        public string id;     // 나무 종류 (PlantData.id)
        public int gx;
        public int gy;
    }

    /// <summary>반려동물. 종류와 털 색만 담아요 (이름, 호감도, 먹이 시각은 담지 않아요)</summary>
    [Serializable]
    public class PublicPetEntry
    {
        public string defId;
        public int color;
    }

    [Serializable]
    public class PublicGardenData
    {
        public const int CurrentVersion = 2;

        public int version = CurrentVersion;
        public int landLevel;                         // 정원을 넓힌 단계
        public bool hasHouse;
        public int houseGx;
        public int houseGy;
        public PublicLook look = new PublicLook();
        public List<PublicFurnitureEntry> furniture = new List<PublicFurnitureEntry>();
        public List<PublicTreeEntry> trees = new List<PublicTreeEntry>();
        public List<PublicPetEntry> pets = new List<PublicPetEntry>();
    }
}
