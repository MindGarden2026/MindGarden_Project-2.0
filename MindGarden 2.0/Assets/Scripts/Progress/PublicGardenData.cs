// =============================================================
// PublicGardenData.cs
// 방문자에게 보여 줄 "공개용 정원 정보"입니다.
//
// ★ 원칙: 여기에는 '겉모습'만 담습니다.
//   - 캐릭터 옷차림, 가구 배치, 정원 크기, 환경 프리셋(날씨·조명)
//   - 감정 기록, 감정 종류, 메모, 일기, 햇살 수, 식물 진행 상황은 절대 담지 않습니다.
//   (필드를 새로 추가하기 전에 "이게 감정과 연결될 수 있나?"를 꼭 확인하세요.)
//
// 나중에 서버로 올릴 때도 이 클래스 그대로 JSON으로 보냅니다.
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

    [Serializable]
    public class PublicFurnitureEntry
    {
        public string id;
        public int gx;
        public int gy;
    }

    /// <summary>방문자에게 보여 줄 반려동물. 종류 이름표만 담아요. (호감도·이름 꾸밈말·먹이 시각은 담지 않아요)</summary>
    [Serializable]
    public class PublicPetEntry
    {
        public string defId;
    }

    [Serializable]
    public class PublicGardenData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public int expansionLevel;                    // 정원 크기 단계 (0~3)
        public bool visitClosed;                      // 방문을 받지 않는 중이면 true
        public bool guestbookClosed;                  // 방명록을 받지 않는 중이면 true (방문자에게 알려 주는 용도)
        public int environmentId;                     // EnvironmentId 번호 (프리셋만, 감정 아님)
        public List<PublicAppearanceEntry> appearance = new List<PublicAppearanceEntry>();
        public List<PublicFurnitureEntry> furniture = new List<PublicFurnitureEntry>();
        public List<PublicPetEntry> pets = new List<PublicPetEntry>();   // 정원에서 지내는 반려동물 (종류만)
    }
}
