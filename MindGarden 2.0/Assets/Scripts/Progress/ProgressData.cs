// =============================================================
// ProgressData.cs
// "게임 진행 상황"(정원에 심은 식물 등)을 저장하는 데이터입니다.
//
// ※ 감정 기록(EmotionEntry)과 완전히 분리되어 있어요.
//   - 감정 기록: 기기 안에서만, 암호화해서 저장 (서버로 보내지 않음)
//   - 진행 상황: 지금은 기기에 저장하고, MVP 이후 서버로 옮길 수 있게 준비
// =============================================================
using System;
using System.Collections.Generic;

namespace MindGarden
{
    /// <summary>화분(밭) 한 칸의 저장 정보</summary>
    [Serializable]
    public class PlotSave
    {
        public int plotIndex;      // 몇 번째 밭인지
        public string plantId;     // 심은 식물 종류 (PlantData.id)
        public float growSeconds;  // 지금까지 자란 시간(초)
        public long nextWaterUnix; // 물주기 보너스를 다시 받을 수 있는 시각 (UTC 초, 0이면 바로 가능)
    }

    [Serializable]
    public class PlotCellSave
    {
        public int index;   // 몇 번째 밭인지
        public int gx;      // 놓인 칸
        public int gy;
    }

    /// <summary>정원으로 옮겨 심은 나무 한 그루</summary>
    [Serializable]
    public class TreeSave
    {
        public string plantId;  // 나무 종류 (PlantData.id)
        public int gx;          // 심은 칸
        public int gy;
    }

    /// <summary>오늘 산책길에 놓인 작은 발견 하나</summary>
    [Serializable]
    public class FindSave
    {
        public string id;       // 물건 종류 (WalkFinds.Book의 id)
        public float x;         // 초원 가운데에서 본 자리 (미터)
        public float z;
        public bool taken;      // 주웠는지
    }

    /// <summary>오늘 몽이의 부탁 하나</summary>
    [Serializable]
    public class WishSave
    {
        public string id;       // WishBook의 id
        public int say;         // 몽이의 말 번호 (0~2)
        public int count;       // 지금까지 한 횟수 (또는 초)
        public bool done;       // 들어주고 햇살을 받았는지
        public List<string> kinds = new List<string>();     // 서로 다른 것을 세는 부탁에서 이미 센 것
    }

    /// <summary>몽이의 큰 꿈 하나</summary>
    [Serializable]
    public class DreamSave
    {
        public string id;       // DreamBook.Big의 id
        public int stage;       // 마친 단계 수
        public int sun;         // 지금 단계에 담은 햇살
        public int flower;      // 지금 단계에 담은 꽃
        public int crop;        // 지금 단계에 담은 채소·열매
        public string day;      // 다 이룬 날 (yyyy-MM-dd)
    }

    /// <summary>온실에 나란히 심어 둔 꽃 두 송이</summary>
    [Serializable]
    public class GreenSave
    {
        public string a = "";   // 꽃의 id (PlantData.id). 비어 있으면 심지 않은 것
        public string b = "";
        public string day = ""; // 심은 날 (yyyy-MM-dd). 날짜가 바뀌면 씨앗이 맺혀요
    }

    /// <summary>온실에서 만난 꽃과 처음 만난 짝</summary>
    [Serializable]
    public class MixSave
    {
        public string id;       // GreenBook.Mixes의 id
        public string a, b;
    }

    /// <summary>이뤄진 작은 꿈 하나</summary>
    [Serializable]
    public class SmallSave
    {
        public string id;       // SmallBook의 id
        public string day;      // 이룬 날 (yyyy-MM-dd). 수첩을 찾기 전부터 해 온 일이면 비어 있어요
    }

    /// <summary>바다에서 만난 친구 한 가지 (낚시 수첩). 내가 적은 한 줄과 사진은 휴대폰에만 있어서 여기 없어요</summary>
    [Serializable]
    public class CatchSave
    {
        public string id;       // CatchBook.All의 id
        public string day;      // 처음 만난 날 (yyyy-MM-dd)
        public string scene;    // 그날의 모습 ("가을 저녁")
        public bool sea;        // 먼 바다에서 만났는지 (아니면 선착장)
        public float size;      // 가장 큰 크기 (cm)
        public bool glow;       // 노을빛 친구도 만났는지
    }

    /// <summary>식당에서 만들어 둔 요리. fish가 비어 있으면 없는 거예요</summary>
    [Serializable]
    public class MealSave
    {
        public string fish;     // CatchBook.All의 id
        public string veg;      // PlantData.id. 안 넣었으면 비어 있어요
        public int how;         // Cook
    }

    /// <summary>저장 파일 하나에 들어가는 전체 진행 상황</summary>
    [Serializable]
    public class ProgressData
    {
        public int version = 1;                  // 저장 형식 번호
        public long lastSeenUnixSeconds;         // 마지막으로 게임을 보던 시각 (UTC, 초)
        public List<PlotSave> plots = new List<PlotSave>();
        public List<TreeSave> trees = new List<TreeSave>();     // 정원으로 옮겨 심은 나무
        public InventoryData inventory = new InventoryData();   // 씨앗과 수확물
        public int sunshine;                     // 햇살 재화 (물주기·수확으로 모여요)
        public int expansionLevel;               // 땅을 넓힌 단계 (0=처음, 3=가장 넓음)
        public int expansionStep;                // 넓히기 단계 (0~9: 밭 늘리기, 밭 늘리기, 정원 넓히기 순서)
        public bool hasExpansionStep;
        public int plotBuys;                     // 밭 늘리기를 한 횟수 (새 방식)
        public int landLevel;                    // 정원 넓히기를 한 횟수 (새 방식)
        public bool hasSplitExpansion;           // 위 두 값이 저장된 파일인지 (false면 예전 단계 값을 옮겨 써요)
        public List<PlotCellSave> plotCells = new List<PlotCellSave>();   // 내가 놓은 밭의 칸 (놓지 않은 밭은 목록에 없어요)
        public bool hasPlotLayout;
        public int houseGx;                      // 내가 옮긴 집의 칸 (집 가운데 칸)
        public int houseGy;
        public bool hasHouseCell;                // 집을 옮긴 적이 있는지 (false면 기본 자리)               // plotCells가 저장된 파일인지 (false면 예전 저장: 기본 자리 그대로)            // expansionStep이 저장된 파일인지 (false면 예전 저장)
        public ShopData shop = new ShopData();   // 산 아이템과 입고 있는 것
        public List<string> metPlants = new List<string>();   // 도감: 심어 본 식물 (PlantData.id)
        public List<string> metPets = new List<string>();     // 도감: 함께 지내 본 반려동물 종류 (PetDefinition.id)
        public List<string> metFinds = new List<string>();    // 도감: 산책길에서 주워 본 물건 (WalkFinds.Book의 id)
        public int tutorialState;                             // 처음 튜토리얼: 0 아직, 1 하는 중, 2 마침 (TutorialState)
        public bool roomTutorialDone;                         // 집 안 안내를 봤는지
        public List<string> takenGifts = new List<string>();  // 받은 정원지기의 선물 번호 (GiftBox). 두 번 받지 않게 남겨 둬요
        public string mongiGiftDay;                           // 몽이가 보답으로 씨앗을 준 날 (yyyy-MM-dd). 하루에 한 번이에요
        public List<string> metRare = new List<string>();     // 만난 특별한 씨앗 (PlantData.id)
        public int rareMisses;                                // 특별한 씨앗 없이 거둔 횟수
        public string wishDay;                                // 아래 부탁을 정한 날 (yyyy-MM-dd)
        public List<WishSave> wishes = new List<WishSave>();  // 오늘 몽이의 부탁
        public List<string> wishSeen = new List<string>();    // 요즘 나온 부탁 ("yyyy-MM-dd id"). 일주일이 지나면 지워요
        public bool wishFresh;                                // 새 부탁을 아직 안 봤는지
        public int wishSets;                                  // 하루 부탁 셋을 모두 들어준 날 수
        public List<string> pressed = new List<string>();     // 말린 꽃: 거둬 본 꽃 (PlantData.id)
        public bool hasPressed;                               // 예전 정원의 꽃을 위 목록에 옮겼는지
        public string findDay;                                // 아래 물건을 놓은 날 (yyyy-MM-dd)
        public List<FindSave> finds = new List<FindSave>();   // 오늘 산책길에 놓인 물건
        public bool hasMemoryCell;                            // 추억 나무가 선 칸을 정했는지
        public int memoryGx;                                  // 추억 나무가 선 칸 (표지판은 오른쪽 칸). 쓴 날수는 여기 적지 않아요
        public int memoryGy;
        public bool memoryNarrow;                             // 빈 땅이 모자라 한 칸에 표지판까지 선 때
        public List<string> metGuests = new List<string>();   // 도감: 정원에 들른 손님 (GardenGuests.Book의 id)
        public bool dreamFound;                               // 몽이와 꿈 수첩을 찾았는지
        public List<DreamSave> dreams = new List<DreamSave>();    // 큰 꿈을 어디까지 이뤘는지
        public List<string> metFish = new List<string>();     // 도감: 연못에서 만난 물고기 (DreamBook.Fish의 id)
        public List<string> metDishes = new List<string>();   // 도감: 찻집에서 만들어 본 차와 간식 (TeaBook.Menu의 id)
        public GreenSave green = new GreenSave();             // 온실에 나란히 심어 둔 꽃
        public List<MixSave> metMix = new List<MixSave>();    // 도감: 온실에서 만난 꽃
        public List<SmallSave> smallDreams = new List<SmallSave>();    // 이뤄진 작은 꿈. 일기와 이어진 꿈은 휴대폰에만 적어서 여기 없어요 (SmallDreams)
        public bool smallSeeded;                              // 수첩을 찾기 전부터 해 온 일을 작은 꿈에 옮겼는지
        public List<CatchSave> catches = new List<CatchSave>();       // 낚시 수첩: 바다에서 만난 친구
        public MealSave meal = new MealSave();                // 식당에서 만들어 두고 아직 내지 않은 요리
        public List<string> metMeals = new List<string>();    // 도감: 식당에서 만들어 본 요리 (DinerBook.Menu의 id)
        public string dinerDay;                               // 아래 손님을 대접한 날 (yyyy-MM-dd)
        public List<string> dinerServed = new List<string>(); // 그날 식당에서 대접한 손님 (PetDefinition.id)
        public string partyDay;                               // 초원 잔치를 한 날 (yyyy-MM-dd)
    }
}
