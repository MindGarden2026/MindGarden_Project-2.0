using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    public enum Cook { Grill, Boil, Steam, Fry }

    /// <summary>이름이 있는 요리, 또는 나머지를 담는 오늘의 요리</summary>
    public class MealInfo
    {
        public string id, name, about;
        public string[] fish;       // 이 가운데 하나 (CatchInfo.id). 비어 있으면 생선 아무거나
        public string veg;          // 밭에서 온 것 (PlantData.id). 비어 있으면 상관없어요
        public Cook how;
    }

    /// <summary>손님이 먹고 싶은 것</summary>
    public class DinerWish
    {
        public string say, glad;    // 바라는 말, 딱 맞았을 때의 말
        public int how = -1;        // Cook. -1이면 상관없어요
        public string veg;
    }

    // 식당의 요리와 손님의 말
    //  - 어떻게 골라도 실패하지 않아요. 아래 열두 가지에 맞지 않으면 재료와 요리법으로 이름을 지어요 ("삼치 옥수수찜").
    //  - id는 저장과 도감에 쓰여서 바꾸지 않아요. 모델과 그림은 Menu와 같은 순서예요 (MG_Meal_1~16).
    //  - 더할 때는 마지막 네 가지(오늘의 요리)보다 앞에 넣고, 그림 번호도 함께 맞춰 주세요. 위에 있는 것부터 맞춰 봐요.
    // ※ 글은 AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요
    public static class DinerBook
    {
        public static readonly string[] CookNames = { "굽기", "끓이기", "찌기", "튀기기" };
        /// <summary>요리에 쓰는 채소 (PlantData.id)</summary>
        public static readonly string[] Vegetables = { "carrot", "radish", "corn", "tomato", "pumpkin" };
        private static readonly string[] NotFish = { "squid", "octopus", "crab", "shrimp" };

        public static readonly MealInfo[] Menu =
        {
            new MealInfo { id = "meal_jack", name = "전갱이 구이", how = Cook.Grill, fish = new[] { "jack" }, about = "겉은 바삭, 속은 촉촉. 레몬을 한 번 짜요." },
            new MealInfo { id = "meal_mackerel", name = "고등어 무조림", how = Cook.Boil, fish = new[] { "mackerel" }, veg = "radish", about = "무가 국물을 제일 많이 먹었어요." },
            new MealInfo { id = "meal_crab", name = "꽃게탕", how = Cook.Boil, fish = new[] { "crab" }, about = "한 숟갈이면 바다가 입안에 들어와요." },
            new MealInfo { id = "meal_shrimp", name = "대하 소금구이", how = Cook.Grill, fish = new[] { "shrimp" }, about = "소금 이불 위에서 발그레해졌어요." },
            new MealInfo { id = "meal_basket", name = "바삭 튀김 바구니", how = Cook.Fry, veg = "corn", about = "바삭 소리가 파도 소리랑 잘 어울려요." },
            new MealInfo { id = "meal_soup", name = "옥수수 생선 수프", how = Cook.Boil, veg = "corn", about = "노란 알갱이가 톡톡, 뒤에는 포근해요." },
            new MealInfo { id = "meal_steam", name = "호박 생선찜", how = Cook.Steam, veg = "pumpkin", about = "뚜껑을 열면 달큰한 김이 먼저 인사해요." },
            new MealInfo { id = "meal_bowl", name = "바다 덮밥", how = Cook.Steam, fish = NotFish, veg = "radish", about = "따뜻한 밥 위에 작은 바다를 올렸어요." },
            new MealInfo { id = "meal_squid", name = "오징어 토마토 볶음", how = Cook.Grill, fish = new[] { "squid" }, veg = "tomato", about = "동글동글 말린 게 꼭 웃는 것 같아요." },
            new MealInfo { id = "meal_octopus", name = "문어 꼬치", how = Cook.Grill, fish = new[] { "octopus" }, about = "하나씩 빼 먹다 보면 어느새 막대만 남아요." },
            new MealInfo { id = "meal_burger", name = "생선 버거", how = Cook.Fry, veg = "tomato", about = "두 손으로 꼭 잡고 크게 한 입!" },
            new MealInfo { id = "meal_plate", name = "오늘의 한 접시", how = Cook.Grill, veg = "corn", about = "오늘 바다와 밭이 한 접시에 모였어요." },
            new MealInfo { id = "meal_grill", name = "오늘의 구이", how = Cook.Grill, about = "노릇노릇, 지글지글. 냄새가 먼저 도착했어요." },
            new MealInfo { id = "meal_boil", name = "오늘의 맑은탕", how = Cook.Boil, about = "천천히 식혀 마시면 속이 따뜻해져요." },
            new MealInfo { id = "meal_steamed", name = "오늘의 찜", how = Cook.Steam, about = "폭신하고 담백해서 마음이 편안해요." },
            new MealInfo { id = "meal_fry", name = "오늘의 튀김", how = Cook.Fry, about = "갓 튀긴 건 못 참죠. 호호 불어 먹어요." },
        };
        private const int Plain = 12;       // 여기부터는 오늘의 요리 (Cook과 같은 순서)

        public static MealInfo Find(string id) { return Array.Find(Menu, m => m.id == id); }
        public static int IndexOf(MealInfo m) { return Array.IndexOf(Menu, m); }

        /// <summary>고른 재료와 요리법에 맞는 요리</summary>
        public static MealInfo Make(CatchInfo fish, string veg, Cook how)
        {
            bool sea = Array.IndexOf(NotFish, fish.id) >= 0;
            for (int i = 0; i < Plain; i++)
            {
                MealInfo m = Menu[i];
                if (m.how != how || (m.veg != null && m.veg != veg)) continue;
                if (m.fish != null ? Array.IndexOf(m.fish, fish.id) >= 0 : !sea) return m;
            }
            return Menu[Plain + (int)how];
        }

        /// <summary>요리 이름. 이름이 없는 요리는 재료로 지어요</summary>
        public static string NameOf(MealInfo m, CatchInfo fish, string vegName)
        {
            if (IndexOf(m) < Plain) return m.name;
            bool veg = !string.IsNullOrEmpty(vegName);
            switch (m.how)
            {
                case Cook.Grill: return veg ? KoreanJosa.Fill("{name:을를} 곁들인 ", vegName) + fish.name + " 구이" : fish.name + " 구이";
                case Cook.Boil: return fish.name + (veg ? " " + vegName : "") + " 맑은탕";
                case Cook.Steam: return fish.name + " " + (veg ? vegName : "") + "찜";
                default: return fish.name + (veg ? " " + vegName : "") + " 튀김";
            }
        }

        // ---------- 손님 ----------

        public static readonly DinerWish[] Wishes =
        {
            new DinerWish { say = "따뜻한 국물이 생각나는 날이에요.", how = (int)Cook.Boil, glad = "속이 따뜻해졌어요. 고마워요." },
            new DinerWish { say = "바삭바삭한 소리가 듣고 싶어요.", how = (int)Cook.Fry, glad = "바삭! 이 소리예요, 이 소리." },
            new DinerWish { say = "지글지글 냄새를 따라왔어요.", how = (int)Cook.Grill, glad = "냄새보다 맛이 더 좋아요!" },
            new DinerWish { say = "폭신하고 담백한 게 좋아요.", how = (int)Cook.Steam, glad = "입안이 포근해졌어요." },
            new DinerWish { say = "아무거나 좋아요. 배고파요!", glad = "세상에서 제일 맛있어요!" },
            new DinerWish { say = "노란 알갱이가 톡톡 터지는 거요.", veg = "corn", glad = "톡톡! 바로 이거예요." },
            new DinerWish { say = "빨갛고 새콤한 게 먹고 싶어요.", veg = "tomato", glad = "새콤해서 눈이 반짝 떠졌어요." },
            new DinerWish { say = "달큰한 호박 냄새가 그리웠어요.", veg = "pumpkin", glad = "할머니 댁에 온 것 같아요." },
            new DinerWish { say = "당신이 좋아하는 걸로 주세요.", glad = "이걸 좋아하는군요. 저도 좋아졌어요." },
        };

        public static bool Fits(DinerWish w, MealSave m) { return (w.how < 0 || w.how == m.how) && (w.veg == null || w.veg == m.veg); }

        private static readonly string[] Happy = { "처음 먹어 보는데 자꾸 손이 가요.", "생각한 것과 달라서 더 좋아요.", "천천히 먹을래요. 아까우니까요.", "파도 소리가 반찬이네요." };
        private static readonly string[] MongiLines = { "\"꼭 앉아서, 천천히. 약속 지켰어요.\"", "\"한 입만 더 먹고 세상 구경할래요.\"", "\"같이 먹으니까 두 배로 맛있어요.\"", "\"볼에 묻은 건 나중에 먹을 거예요.\"" };

        private static string Pick(string[] l) { return l[UnityEngine.Random.Range(0, l.Length)]; }

        public static string GuestLine(DinerWish w, MealSave m) { return "\"" + (Fits(w, m) ? w.glad : Pick(Happy)) + "\""; }
        public static string MongiLine { get { return Pick(MongiLines); } }

        /// <summary>손님이 먹은 모습</summary>
        public static string Ate(Cook how) { return how == Cook.Boil ? " 국물까지 다 마셨어요." : how == Cook.Fry ? " 바삭바삭 먹었어요." : " 깨끗이 비웠어요."; }
    }
}
