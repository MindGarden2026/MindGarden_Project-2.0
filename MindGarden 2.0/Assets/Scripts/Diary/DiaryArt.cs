using System;
using UnityEngine;

namespace MindGarden
{
    // 일기 꾸미기 그림을 모아 둔 곳: 종이, 테이프, 스티커, 산책에서 주운 것, 말린 꽃.
    // 그림을 더하려면 아래 목록의 맨 뒤에 이름을 더해 주세요. 저장에는 순서가 아니라 이름을 적어요.
    public class DiaryArt : MonoBehaviour
    {
        public static readonly string[] Papers = { "line", "grid", "kraft", "flower", "night", "cloud" };
        public static readonly string[] PaperNames = { "줄 공책", "모눈", "갈색 종이", "꽃밭", "별밤", "구름" };
        public static readonly string[] Tapes = { "dot", "stripe", "check", "flower", "star", "plain" };
        public static readonly string[] Stickers = { "Heart", "Star", "Sun", "Moon", "Cloud", "Rainbow", "Flower", "Clover", "Leaf", "Tea", "Umbrella", "Letter" };

        /// <summary>말린 꽃: 식물 id와 그림 파일 이름</summary>
        public static readonly string[] Flowers =
        {
            "dandelion", "tulip", "cosmos", "lavender", "hydrangea", "sunflower", "rose",
            "pink_dandelion", "sky_tulip", "star_cosmos", "white_lavender", "drop_hydrangea", "sun_sunflower", "moon_rose",
            "apricot_rose", "sunset_tulip", "lemon_cosmos", "cream_sunflower", "pink_lavender", "apple_hydrangea",
        };
        public static readonly string[] FlowerFiles =
        {
            "Dandelion", "Tulip", "Cosmos", "Lavender", "Hydrangea", "Sunflower", "Rose",
            "Dandelion_Rare", "Tulip_Rare", "Cosmos_Rare", "Lavender_Rare", "Hydrangea_Rare", "Sunflower_Rare", "Rose_Rare",
            "Rose_Mix", "Tulip_Mix", "Cosmos_Mix", "Sunflower_Mix", "Lavender_Mix", "Hydrangea_Mix",
        };
        public static readonly string[] FlowerNames =
        {
            "민들레", "튤립", "코스모스", "라벤더", "수국", "해바라기", "장미",
            "분홍 민들레", "하늘 튤립", "별빛 코스모스", "하얀 라벤더", "물방울 수국", "햇님 해바라기", "달빛 장미",
            "살구 장미", "노을 튤립", "레몬 코스모스", "크림 해바라기", "분홍 라벤더", "풋사과 수국",
        };

        [SerializeField] private Sprite[] papers = new Sprite[0], tapes = new Sprite[0], stickers = new Sprite[0], finds = new Sprite[0], flowers = new Sprite[0];
        [Tooltip("기분 그림 (EmotionType 순서)")]
        public Sprite[] moods = new Sprite[0];
        [Tooltip("몽이의 쪽지: 노랑, 하늘, 분홍")]
        [SerializeField] private Sprite[] memos = new Sprite[0];
        public static readonly string[] Memos = { "yellow", "blue", "pink" };
        public Sprite mongi, slotSprite;
        public Texture2D ink;
        public Sprite shadow, photoMark, cameraSprite, albumSprite, downSprite;

        private static Sprite At(Sprite[] from, int i) { return i >= 0 && i < from.Length ? from[i] : null; }

        public Sprite Paper(string id) { return At(papers, Mathf.Max(0, Array.IndexOf(Papers, id))); }
        public Sprite Tape(string id) { return At(tapes, Array.IndexOf(Tapes, id)); }
        public Sprite Flower(string id) { return At(flowers, Array.IndexOf(Flowers, id)); }

        /// <summary>스티커와 산책에서 주운 것</summary>
        public Sprite Sticker(string id)
        {
            int i = Array.IndexOf(Stickers, id);
            return i >= 0 ? At(stickers, i) : At(finds, Array.FindIndex(WalkFinds.Book, f => f.id == id));
        }

        public Sprite Memo(string id) { return At(memos, Mathf.Max(0, Array.IndexOf(Memos, id))); }

        public Sprite Of(DiaryItem i) { return i.kind == DiaryItem.Sticker ? Sticker(i.id) : i.kind == DiaryItem.Flower ? Flower(i.id) : i.kind == DiaryItem.Tape ? Tape(i.id) : null; }
    }
}
