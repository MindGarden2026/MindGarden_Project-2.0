// =============================================================
// ShopItem.cs
// 상점에서 파는 물건 하나의 "정보 파일"입니다. (ScriptableObject)
//  - 캐릭터 꾸미기 아이템(머리, 옷, 모자...)과 나중에 만들 가구가 같은 구조를 써요.
//
// ★ 디자이너 그림으로 바꾸는 방법 (코드 수정 없이)
//   1) Project 창에서 Assets/Data/Shop/Item_○○ 파일을 클릭
//   2) Inspector의 [Layer Sprite] 칸에 새 PNG를 끌어다 놓기
//        - 캐릭터 층 그림은 모두 "같은 크기의 캔버스(256x320)"에 같은 자리에 그려야 서로 딱 맞아요.
//        - 피벗(기준점)은 발 아래 가운데 (0.5, 0.125)
//   3) [Icon] 칸에 목록용 작은 그림(128x128)을 넣기 (비워 두면 층 그림을 대신 보여 줘요)
//   4) 색만 바꾸고 싶으면 [Tint] 색을 바꾸기 (머리카락은 회색 그림에 색을 입혀요)
//   5) 가격은 [Price]
// =============================================================
using UnityEngine;

namespace MindGarden
{
    public enum ShopItemKind
    {
        Avatar = 0,      // 내 캐릭터 꾸미기
        Furniture = 1,   // 정원에 놓는 가구
        RoomFurniture = 2, // 집 안(방)에 놓는 가구
        Wallpaper = 3,   // 방 벽지
        Floor = 4,       // 방 바닥
        Mongi = 5,       // 몽이 꾸미기
    }

    /// <summary>방 가구 중 반려동물이 쓰는 물건의 종류</summary>
    public enum PetUse
    {
        None = 0,   // 반려동물과 상관없는 가구
        Bed = 1,    // 침대·방석: 반려동물이 와서 잠들어요
        Toy = 2,    // 장난감: 반려동물이 와서 놀아요
    }

    /// <summary>캐릭터 꾸미기 부위. 숫자 순서가 그리는 순서예요 (작을수록 뒤, 클수록 앞).</summary>
    public enum AvatarSlot
    {
        Skin = 0,   // 피부색 (필수)
        Top = 1,    // 옷 (필수)
        Hair = 2,   // 머리 (필수)
        Face = 3,   // 얼굴 (안경 등)
        Hat = 4,    // 모자
        Hand = 5,   // 손에 든 것
        HairColor = 6,  // 머리 색 (필수, 2.0)
    }

    /// <summary>몽이 꾸미기 부위. 이름은 모델 조각의 앞부분과 같아요 ("Hat_Straw")</summary>
    public enum MongiSlot
    {
        Hat = 0,
        Face = 1,
        Neck = 2,
        Top = 3,
        Back = 4,
        Hand = 5,
    }

    [CreateAssetMenu(menuName = "MindGarden/상점 아이템", fileName = "Item_")]
    public class ShopItem : ScriptableObject
    {
        [Header("기본 정보")]
        public string id;                 // 저장에 쓰는 고유 이름 (바꾸지 마세요!)
        public string displayName;        // 화면에 보이는 이름
        public ShopItemKind kind = ShopItemKind.Avatar;
        public AvatarSlot slot;           // (캐릭터 아이템) 어느 부위인지
        public MongiSlot mongiSlot;       // (몽이 아이템) 어느 부위인지
        public int price;                 // 햇살 가격 (0이면 공짜)
        public int sortOrder;             // 목록에서의 순서 (작을수록 앞)

        [Header("이미지 (디자이너 PNG를 끌어다 놓으세요)")]
        public Sprite icon;               // 목록 칸의 작은 그림 (비워 두면 Layer Sprite 사용)
        public Sprite layerSprite;        // 캐릭터 위에 겹쳐 그리는 층 그림 / 가구는 정원에 놓일 그림
        public Color tint = Color.white;  // 그림에 곱하는 색
        [Tooltip("가구 모델 프리팹 (2.0). 앞쪽이 -Z, 바닥 가운데가 원점이에요.")]
        public GameObject model;

        [Header("캐릭터 꾸미기 전용 (2.0)")]
        [Tooltip("캐릭터 모델 안의 조각 이름. 예: Top_Coat, Hair_Bob, Hat_Straw")]
        public string modelPart;
        [Tooltip("피부색·머리 색이면 여기에 그 색의 머티리얼을 넣어요")]
        public Material colorMaterial;
        [Tooltip("켜면 머리 모양이 모자 안에 맞게 정리돼요 (밀짚모자, 털모자 같은 큰 모자)")]
        public bool coversHair;

        [Header("처음 지급")]
        public bool freeAtStart;          // 처음부터 가지고 있는 아이템
        public bool equipAtStart;         // 처음에 입고 시작 (부위별로 하나만 켜세요)

        [Header("가구 전용")]
        [Tooltip("차지하는 칸 수 (가로 x 세로). 그림 크기는 (가로+세로)x128+16 px, 피벗은 바닥 마름모의 가운데예요.")]
        public Vector2Int footprint = Vector2Int.one;

        [Tooltip("걸을 때 실제로 부딪히는 크기 (미터, 가로 x 세로). 0이면 차지하는 칸 크기로 봐요.")]
        public Vector2 solid;

        [Tooltip("켜면 밤에 이 가구에서 따뜻한 불빛이 나와요. (가로등 같은 물건)")]
        public bool glowsAtNight;

        [Tooltip("불빛의 높이와 닿는 거리 (미터). 0이면 키에 맞춰 저절로 정해요. (가로등, 석등)")]
        public float lampHeight, lampRange;

        [Tooltip("불빛이 가구 가운데에서 옆(X)과 뒤(Y)로 벗어난 거리 (미터). 책상 위의 등처럼 한쪽에 있을 때 써요.")]
        public Vector2 lampSide;

        [Tooltip("불빛 둘레가 번져 보이는 크기. 높이를 직접 정했을 때만 쓰고, 0이면 번지지 않아요.")]
        public float haloSize;

        [Tooltip("켜면 양쪽 기둥만 막고 가운데로 지나갈 수 있어요. (꽃 아치)")]
        public bool passUnder;

        [Tooltip("켜면 캐릭터가 밟고 지나갈 수 있는 바닥 가구예요. (돌길) 길을 막지 않고, 풀·꽃 장식은 그 칸에서 사라져요.")]
        public bool walkable;

        [Tooltip("켜면 사지 않아도 개수 제한 없이 계속 놓을 수 있어요. (돌길)")]
        public bool unlimited;

        [Header("방 가구 전용 (종류가 '방 가구'일 때만 써요)")]
        [Tooltip("러그처럼 바닥에 깔리는 물건. 켜면 다른 가구를 그 위에 놓을 수 있어요.")]
        public bool flat;
        [Tooltip("켜면 벽 선반 아래에는 놓을 수 없어요. (키가 큰 가구)")]
        public bool tall;
        [Tooltip("'처음 지급'이 켜져 있으면, 처음 방에 들어갔을 때 이 칸(가장 뒤쪽 칸)에 놓여 있어요. 방은 8x8칸이에요.")]
        public Vector2Int roomStartCell;
        [Tooltip("반려동물이 쓰는 물건이면 종류를 고르세요. 침대는 잠자러, 장난감은 놀러 와요. 2.0에서는 내 캐릭터는 돌아가고 반려동물만 올라가요.")]
        public PetUse petUse = PetUse.None;
        [Tooltip("침대·방석: 반려동물이 올라가 눕는 높이 (미터)")]
        public float petHeight;

        [Header("벽지·바닥 전용")]
        [Tooltip("벽지나 바닥의 무늬. 비워 두면 처음 벽(마루) 그대로예요. 벽지는 이어지는 무늬, 바닥은 방 전체 그림이에요.")]
        public Texture2D surface;
        [Tooltip("벽지: 벽 아래 나무판의 색")]
        public Color trim = Color.white;

        public Sprite IconOrLayer { get { return icon != null ? icon : layerSprite; } }
    }
}
