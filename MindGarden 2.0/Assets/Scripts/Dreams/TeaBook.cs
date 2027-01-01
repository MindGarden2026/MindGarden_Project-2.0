using System;

namespace MindGarden
{
    /// <summary>찻집의 차나 간식 한 가지</summary>
    public class Dish
    {
        public string id, name, about;
        public string a, b;         // 들어가는 식물 두 가지 (PlantData.id)
        public bool snack;          // 먹는 것 (아니면 마시는 것)
    }

    // 찻집의 차와 간식
    //  - 두 가지를 어떻게 골라도 실패하지 않아요. 아래에 없는 조합은 오늘의 꽃차나 오늘의 따뜻한 차가 돼요.
    //  - 튤립과 수국은 실제로 먹으면 안 되는 꽃이라 재료로 쓰지 않아요.
    //  - id는 저장과 선물에 쓰여서 바꾸지 않아요. 그림은 장면 만들기에서 Menu와 같은 순서로 넣어요 (MG_Dish_1~14).
    // ※ 글은 AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요
    public static class TeaBook
    {
        public const string FlowerTea = "dish_flower", WarmTea = "dish_warm";

        public static readonly Dish[] Menu =
        {
            new Dish { id = "dish_lavender_blueberry", a = "lavender", b = "blueberry", name = "라벤더 블루베리차", about = "보랏빛이 마음까지 천천히 물들여요." },
            new Dish { id = "dish_rose_strawberry", a = "rose", b = "strawberry", name = "장미 딸기차", about = "한 모금 마시면 볼이 살짝 따뜻해져요." },
            new Dish { id = "dish_dandelion_corn", a = "dandelion", b = "corn", name = "민들레 옥수수차", about = "햇볕에 잘 말린 오후 같은 맛이에요." },
            new Dish { id = "dish_pumpkin_lavender", a = "pumpkin", b = "lavender", name = "호박 라벤더 라떼", about = "폭신한 거품이 이불처럼 덮여 있어요." },
            new Dish { id = "dish_carrot_radish", a = "carrot", b = "radish", name = "당근 무차", about = "맑고 따뜻해서 속이 편안해요." },
            new Dish { id = "dish_strawberry_blueberry", a = "strawberry", b = "blueberry", name = "딸기 블루베리 에이드", about = "톡톡 터지는 소리까지 시원해요." },
            new Dish { id = "dish_carrot_sunflower", a = "carrot", b = "sunflower", name = "당근 해바라기씨 머핀", about = "작은 당근이 모자를 쓰고 있어요.", snack = true },
            new Dish { id = "dish_pumpkin_sunflower", a = "pumpkin", b = "sunflower", name = "호박 해바라기씨 쿠키", about = "웃는 얼굴이라 먹기 전에 한 번 더 봐요.", snack = true },
            new Dish { id = "dish_corn_pumpkin", a = "corn", b = "pumpkin", name = "옥수수 호박 수프", about = "숟가락으로 천천히 저어 먹어요.", snack = true },
            new Dish { id = "dish_tomato_carrot", a = "tomato", b = "carrot", name = "토마토 당근 샌드위치", about = "소풍 온 기분이 나는 세모예요.", snack = true },
            new Dish { id = "dish_blueberry_rose", a = "blueberry", b = "rose", name = "블루베리 장미 타르트", about = "가운데 핀 장미 한 송이는 마지막에 먹어요.", snack = true },
            new Dish { id = "dish_strawberry_corn", a = "strawberry", b = "corn", name = "딸기 옥수수 팬케이크", about = "한 장씩 쌓은 느긋한 아침이에요.", snack = true },
            new Dish { id = FlowerTea, name = "오늘의 꽃차", about = "오늘 정원에 핀 꽃 그대로의 향이에요." },
            new Dish { id = WarmTea, name = "오늘의 따뜻한 차", about = "이름은 없어도 손이 따뜻해지는 차예요." },
        };

        public static int IndexOf(string id) { return Array.FindIndex(Menu, d => d.id == id); }

        public static Dish Find(string id) { return Array.Find(Menu, d => d.id == id); }

        /// <summary>찻집 재료로 쓸 수 있는지</summary>
        public static bool CanUse(PlantData p)
        {
            return p != null && p.IsHarvestable && !p.IsSpecial && p.id != "tulip" && p.id != "hydrangea";
        }

        public static Dish Brew(PlantData x, PlantData y)
        {
            Dish d = Array.Find(Menu, m => (m.a == x.id && m.b == y.id) || (m.a == y.id && m.b == x.id));
            return d ?? Find(x.kind == PlantKind.Flower || y.kind == PlantKind.Flower ? FlowerTea : WarmTea);
        }

        // ---------- 건넸을 때 ----------

        private static readonly string[] MongiLines = { "두 손으로 잔을 꼭 감싸 쥐었어요.", "\"천천히 먹을래요. 아까우니까요.\"", "콧잔등까지 따뜻해진 것 같아요.", "\"같이 있으니까 더 맛있어요.\"" };
        private static readonly string[] MyLines = { "따뜻한 기운이 손끝까지 퍼져요.", "지금은 아무것도 서두르지 않아도 돼요.", "잔을 비울 때까지는 쉬는 시간이에요.", "바람이 테이블 위를 살짝 지나가요." };

        private static string[] GuestLines(string id)
        {
            switch (id)
            {
                case "hedgehog": return new[] { "가시를 폭 눕히고 편하게 앉았어요.", "코끝에 묻은 줄도 모르고 웃어요." };
                case "squirrel": return new[] { "볼을 오물오물 바쁘게 움직여요.", "두 손으로 꼭 쥐고 놓지 않아요." };
                case "bluebird": return new[] { "고마운 마음을 짧은 노래로 불러 줘요.", "날개를 작게 파닥였어요." };
                case "frog": return new[] { "눈을 끔뻑이며 느긋하게 웃어요.", "잎 모자를 살짝 들어 인사했어요." };
                case "fox": return new[] { "꼬리가 살랑살랑 흔들려요.", "눈을 가늘게 뜨고 향기를 맡아요." };
                default: return new[] { "기분이 좋아 보여요." };
            }
        }

        private static string Pick(string[] l) { return l[UnityEngine.Random.Range(0, l.Length)]; }

        public static string MongiLine { get { return Pick(MongiLines); } }
        public static string MyLine { get { return Pick(MyLines); } }

        /// <summary>손님의 반응. 좋아하는 식물이 들어갔으면 그 이야기를 해요</summary>
        public static string GuestLine(GuestInfo g, Dish d)
        {
            if (d.a != null && (Array.IndexOf(g.plants, d.a) >= 0 || Array.IndexOf(g.plants, d.b) >= 0) && UnityEngine.Random.value < 0.7f) return "제일 좋아하는 향이 난대요!";
            return Pick(GuestLines(g.id));
        }
    }
}
