// =============================================================
// ShopData.cs
// 저장 파일에 들어가는 "산 것 / 입고 있는 것" 정보입니다.
// 아이템의 id(이름)만 저장해요. 그림이 바뀌어도 저장은 그대로 유효합니다.
// =============================================================
using System;
using System.Collections.Generic;

namespace MindGarden
{
    [Serializable]
    public class EquippedEntry
    {
        public int slot;      // AvatarSlot 번호
        public string id;     // 입고 있는 아이템 id
    }

    /// <summary>가구를 몇 개 가지고 있는지 (같은 가구를 여러 개 살 수 있어요)</summary>
    [Serializable]
    public class FurnitureCount
    {
        public string id;
        public int count;
    }

    /// <summary>정원에 놓여 있는 가구 하나 (차지하는 칸 중 가장 뒤쪽 칸 번호)</summary>
    [Serializable]
    public class PlacedFurniture
    {
        public string id;
        public int gx;
        public int gy;
        public int turn;      // 90도씩 돌린 횟수 (0~3, 방 가구만 써요)
    }

    /// <summary>꾸미기에서 담아 둔 모습 하나. 아직 사지 않은 것도 들어 있을 수 있어요</summary>
    [Serializable]
    public class SavedLook
    {
        public int who;       // 0 나, 1 몽이
        public int place;     // 몇 번째 칸인지 (0~3)
        public List<EquippedEntry> wear = new List<EquippedEntry>();
    }

    [Serializable]
    public class ShopData
    {
        public bool starterGranted;                                  // 처음 지급을 마쳤는지
        public List<string> owned = new List<string>();              // 가진 아이템 id
        public List<EquippedEntry> equipped = new List<EquippedEntry>();   // 입고 있는 것
        public List<EquippedEntry> mongiWear = new List<EquippedEntry>();  // 몽이가 입고 있는 것 (slot은 MongiSlot 번호)
        public List<SavedLook> looks = new List<SavedLook>();              // 담아 둔 모습
        public bool mongiStarterGranted;                             // 몽이의 처음 스카프를 둘러 줬는지
        public bool furnitureStarterGranted;                         // (옛 저장) 처음 지급 가구를 받았는지
        public List<string> furnitureStarterIds = new List<string>(); // 처음 지급으로 이미 받은 가구 id (새 가구가 생겨도 한 번씩 받아요)
        public List<FurnitureCount> furniture = new List<FurnitureCount>();   // 가진 가구 개수
        public List<PlacedFurniture> placed = new List<PlacedFurniture>();    // 정원에 놓은 가구
        public List<PlacedFurniture> roomPlaced = new List<PlacedFurniture>(); // 집 안(방)에 놓은 가구
        public bool roomStarterDone;                                          // 방 기본 가구를 받고 놓았는지
        public string roomWall, roomFloor;                                    // 고른 벽지와 바닥 id (비어 있으면 처음 모습)
        public List<PetEntry> pets = new List<PetEntry>();                    // 함께 지내는 반려동물
    }
}
