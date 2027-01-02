using System;

namespace MindGarden
{
    public enum WishGroup { Give, Garden, Walk, Deco, Photo, Time, Pet, Rest, Friend }

    /// <summary>부탁 칸의 초록 단추가 하는 일</summary>
    public enum WishAct { None, Give, Walk, Dress, Photo, Breathe, Card, Friends, Shop }

    /// <summary>몽이의 부탁 한 가지</summary>
    public class WishInfo
    {
        public string id;           // 저장에 남는 이름. 바꾸지 마세요
        public WishGroup group;
        public string watch;        // 무엇을 세는지 (WishNotes.Tell에 넘기는 이름)
        public int count;           // 몇 번 (이름이 _time, _night처럼 머무는 부탁은 초)
        public int sun;             // 받는 햇살
        public WishAct act;
        public string need;         // 이 부탁을 할 수 있는 조건 (MongiWishes.Can)
        public string icon;         // "item:수확물 id" 또는 WishUI의 그림 이름
        public string title, state;
        public string[] says;       // 몽이의 말 세 가지 가운데 하나가 나와요
        /// <summary>몇 번이 아니라 얼마 동안인지 (남은 숫자를 보여 주지 않아요)</summary>
        public bool IsTime { get { return count >= 30; } }
        public string Item { get { return icon.Substring(5); } }
    }

    // 몽이의 부탁 70가지 (부탁마다 몽이의 말이 세 가지예요)
    //  - 일기 쓰기와 기분 고르기는 넣지 않아요. 햇살 때문에 마음을 적게 되면 안 되니까요.
    //  - 새 부탁은 아무 데나 더해도 돼요. id만 겹치지 않으면 돼요.
    public static class WishBook
    {
        private static WishInfo W(string id, WishGroup group, string watch, int count, int sun, WishAct act, string need, string icon, string title, string state, params string[] says)
        {
            return new WishInfo { id = id, group = group, watch = watch, count = count, sun = sun, act = act, need = need, icon = icon, title = title, state = state, says = says };
        }

        /// <summary>처음 만나는 날의 부탁 (무엇을 할 수 있는지 알려 줘요)</summary>
        public static readonly string[] First = { "water_3", "walk_go", "breathe" };

        public static readonly WishInfo[] All =
        {
            W("give_carrot", WishGroup.Give, "", 2, 7, WishAct.Give, "Met:carrot", "item:carrot", "당근 두 개만 나눠 줄래요?", "당근",
              "수프를 끓이려면 당근이 있어야 해요.", "아삭아삭한 게 먹고 싶어졌어요.", "토끼가 놀러 오면 주려고요."),
            W("give_radish", WishGroup.Give, "", 2, 7, WishAct.Give, "Met:radish", "item:radish", "무 두 개만 나눠 줄래요?", "무",
              "시원한 국물이 생각나는 날이에요.", "깍두기라는 걸 담가 볼까 해요.", "하얀 무를 보면 기분이 말끔해져요."),
            W("give_tomato", WishGroup.Give, "", 1, 8, WishAct.Give, "Met:tomato", "item:tomato", "토마토 하나만 나눠 줄래요?", "토마토",
              "새콤한 샐러드를 만들고 싶어요.", "말려 두면 겨울까지 먹을 수 있대요.", "빨간 걸 보면 힘이 나요."),
            W("give_strawberry", WishGroup.Give, "", 1, 7, WishAct.Give, "Met:strawberry", "item:strawberry", "딸기 하나만 나눠 줄래요?", "딸기",
              "딸기잼을 졸여 볼 거예요.", "케이크 위에 하나 올리고 싶어요.", "달콤한 냄새가 벌써 나는 것 같아요."),
            W("give_corn", WishGroup.Give, "", 1, 8, WishAct.Give, "Met:corn", "item:corn", "옥수수 하나만 나눠 줄래요?", "옥수수",
              "모닥불에 구워 먹으면 최고예요.", "팡팡 튀겨서 나눠 먹어요.", "알이 몇 개인지 세어 보려고요."),
            W("give_blueberry", WishGroup.Give, "", 1, 9, WishAct.Give, "Met:blueberry", "item:blueberry", "블루베리 하나만 나눠 줄래요?", "블루베리",
              "파이를 구워 보려고 해요.", "요거트에 넣으면 보라색이 돼요.", "한 알씩 아껴 먹을게요."),
            W("give_pumpkin", WishGroup.Give, "", 1, 9, WishAct.Give, "Met:pumpkin", "item:pumpkin", "호박 하나만 나눠 줄래요?", "호박",
              "포근한 호박죽을 끓일 거예요.", "속을 파서 등불을 만들어 볼래요.", "꼭 안고 있으면 든든해요."),
            W("give_dandelion", WishGroup.Give, "", 2, 7, WishAct.Give, "Met:dandelion", "item:dandelion_flower", "민들레 꽃 두 개만 나눠 줄래요?", "민들레 꽃",
              "꽃반지를 만들어 볼게요.", "차로 우리면 향긋하대요.", "노란색이 보고 싶은 날이에요."),
            W("give_tulip", WishGroup.Give, "", 2, 7, WishAct.Give, "Met:tulip", "item:tulip_flower", "튤립 꽃 두 개만 나눠 줄래요?", "튤립 꽃",
              "창가에 두면 방이 환해져요.", "한 송이씩 색을 맞춰 보고 싶어요.", "오늘 누군가에게 선물하고 싶어요."),
            W("give_cosmos", WishGroup.Give, "", 2, 7, WishAct.Give, "Met:cosmos", "item:cosmos_flower", "코스모스 꽃 두 개만 나눠 줄래요?", "코스모스 꽃",
              "책갈피로 눌러 말릴 거예요.", "바람 냄새가 나는 꽃이에요.", "목도리에 하나 꽂아 볼래요."),
            W("give_lavender", WishGroup.Give, "", 1, 7, WishAct.Give, "Met:lavender", "item:lavender_flower", "라벤더 다발 하나만 나눠 줄래요?", "라벤더 다발",
              "베개 옆에 두면 잠이 잘 온대요.", "주머니에 넣어 향기를 가지고 다닐래요.", "오늘은 푹 자고 싶어요."),
            W("give_hydrangea", WishGroup.Give, "", 1, 7, WishAct.Give, "Met:hydrangea", "item:hydrangea_flower", "수국 꽃 하나만 나눠 줄래요?", "수국 꽃",
              "동그란 꽃을 식탁에 놓고 싶어요.", "비 냄새가 나는 것 같아서 좋아해요.", "한참 보고 있어도 안 질려요."),
            W("give_sunflower", WishGroup.Give, "", 1, 8, WishAct.Give, "Met:sunflower", "item:sunflower_flower", "해바라기 꽃 하나만 나눠 줄래요?", "해바라기 꽃",
              "방 안에도 해를 하나 두고 싶어요.", "씨앗은 작은 새들에게 나눠 줄게요.", "얼굴만 한 꽃이라 신기해요."),
            W("give_rose", WishGroup.Give, "", 1, 8, WishAct.Give, "Met:rose", "item:rose_flower", "장미 꽃 하나만 나눠 줄래요?", "장미 꽃",
              "꽃잎을 띄워 발을 담가 볼래요.", "고맙다는 말 대신 건네고 싶어요.", "향기를 병에 담아 둘 거예요."),
            W("plant_3", WishGroup.Garden, "plant", 3, 7, WishAct.None, "", "Hud_Garden", "씨앗 세 개를 심어 주세요", "빈 밭에 심어요",
              "땅이 심심하다고 하네요.", "어떤 싹이 올라올지 두근두근해요.", "오늘 심으면 내일이 기다려져요."),
            W("plant_flower", WishGroup.Garden, "plant_Flower", 2, 7, WishAct.Shop, "", "Flower", "꽃씨 두 개를 심어 볼까요?", "꽃을 심어요",
              "나비가 찾아오면 좋겠어요.", "정원에 색이 하나 더 필요해요.", "꽃 피는 걸 같이 보고 싶어요."),
            W("plant_crop", WishGroup.Garden, "plant_Crop", 2, 7, WishAct.Shop, "", "item:carrot", "채소나 열매를 두 개 심어요", "채소·열매를 심어요",
              "수확하는 날을 상상하면 즐거워요.", "바구니가 비어 있으면 허전해요.", "흙냄새를 맡고 싶어요."),
            W("plant_tree", WishGroup.Garden, "plant_Tree", 1, 9, WishAct.Shop, "", "Leaf", "어린 나무를 한 그루 심어요", "나무를 심어요",
              "천천히 자라는 친구가 좋아요.", "언젠가 그늘에서 같이 쉬어요.", "나무는 오래오래 곁에 있어 줘요."),
            W("plant_new", WishGroup.Garden, "plant_new", 1, 10, WishAct.Shop, "Fresh", "Star", "아직 안 심어 본 식물을 심어요", "도감에 없는 식물이에요",
              "도감에 새 얼굴이 생기겠네요!", "처음은 늘 조금 떨려요.", "어떤 모습일지 궁금해요."),
            W("harvest_flower", WishGroup.Garden, "harvest_Flower", 3, 9, WishAct.None, "", "item:tulip_flower", "꽃 세 송이를 거둬 주세요", "다 핀 꽃을 거둬요",
              "방에 꽃 냄새가 나면 좋겠어요.", "꽃다발을 만들어 볼까 해요.", "예쁠 때 담아 두고 싶어요."),
            W("harvest_crop", WishGroup.Garden, "harvest_Crop", 3, 9, WishAct.None, "", "Hud_Basket", "채소나 열매를 세 번 거둬요", "다 익은 것을 거둬요",
              "배가 조금 고픈 것 같아요.", "바구니 채우는 소리가 좋아요.", "오늘 저녁은 뭘 먹을까요?"),
            W("harvest_5", WishGroup.Garden, "harvest", 5, 10, WishAct.None, "", "Hud_Basket", "다섯 번 거둬 주세요", "다 자란 식물을 거둬요",
              "밭이 와글와글해졌어요.", "하나씩 거두다 보면 마음도 가벼워져요.", "저는 옆에서 바구니를 들게요."),
            W("harvest_2", WishGroup.Garden, "harvest", 2, 6, WishAct.None, "", "Hud_Basket", "다 자란 식물을 두 번 거둬요", "다 자란 식물을 거둬요",
              "기다려 준 식물에게 인사해요.", "딱 알맞게 자란 것 같아요.", "조심조심, 천천히요."),
            W("harvest_kinds", WishGroup.Garden, "harvest_kinds", 2, 8, WishAct.None, "", "Rainbow", "서로 다른 식물을 두 가지 거둬요", "다른 식물을 거둬요",
              "색이 섞이면 더 예뻐요.", "이것도 좋고 저것도 좋아요.", "바구니가 알록달록해지겠어요."),
            W("harvest_long", WishGroup.Garden, "harvest_long", 1, 8, WishAct.None, "", "Sun", "오래 키운 식물을 하나 거둬요", "16시간 넘게 자라는 식물이에요",
              "오래 기다린 만큼 반가워요.", "서두르지 않은 게 참 잘한 일이에요.", "기다림도 맛이 되나 봐요."),
            W("water_3", WishGroup.Garden, "water", 3, 6, WishAct.None, "", "Hud_Drop", "밭에 물을 세 번 줘요", "목마른 밭에 물을 줘요",
              "잎이 목마르다고 속삭여요.", "물소리를 들으면 시원해져요.", "흙이 촉촉해지는 게 좋아요."),
            W("water_5", WishGroup.Garden, "water", 5, 8, WishAct.None, "", "Hud_Drop", "밭에 물을 다섯 번 줘요", "목마른 밭에 물을 줘요",
              "오늘은 모두 시원하게 해 줘요.", "반짝이는 물방울이 보고 싶어요.", "저도 물장구를 치고 싶네요."),
            W("water_8", WishGroup.Garden, "water", 8, 10, WishAct.None, "", "Hud_Drop", "밭에 물을 여덟 번 줘요", "목마른 밭에 물을 줘요",
              "정원이 활짝 기지개를 켤 거예요.", "천천히 한 바퀴 돌아봐요.", "다 주고 나면 같이 쉬어요."),
            W("walk_go", WishGroup.Walk, "walk", 1, 6, WishAct.Walk, "", "Hud_Walk", "같이 산책 나가요", "산책길로 나가요",
              "바람 쐬러 가고 싶어요.", "멀리 안 가도 괜찮아요.", "발이 근질근질해요."),
            W("walk_stay", WishGroup.Walk, "walk_time", 120, 8, WishAct.Walk, "", "Hud_Walk", "이 분 동안 천천히 걸어요", "산책길을 걸어요",
              "빨리 안 가도 돼요.", "걷다 보면 생각이 가라앉아요.", "풀 소리를 들어 봐요."),
            W("walk_sea", WishGroup.Walk, "sea", 1, 8, WishAct.Walk, "", "Cloud", "바닷가에 같이 가요", "산책길에서 바다까지 걸어가요",
              "파도 소리가 듣고 싶어요.", "모래에 발자국을 찍어 봐요.", "바다는 언제 봐도 넓어요."),
            W("sit_bench", WishGroup.Walk, "sit_Bench", 1, 7, WishAct.Walk, "", "Tea", "산책길 벤치에 앉아요", "산책길 벤치에 앉아요",
              "쉬어 가는 자리가 있어요.", "앉으면 하늘이 더 잘 보여요.", "다리가 조금 아파요."),
            W("sit_tree", WishGroup.Walk, "sit_Tree", 1, 7, WishAct.Walk, "", "Leaf", "큰 나무 아래에서 쉬어요", "산책길 큰 나무 아래에 앉아요",
              "나뭇잎 사이로 빛이 들어와요.", "큰 나무 곁은 마음이 놓여요.", "그늘이 아주 포근해요."),
            W("sit_log", WishGroup.Walk, "sit_Log", 1, 7, WishAct.Walk, "", "Tea", "통나무에 걸터앉아 봐요", "산책길 통나무에 앉아요",
              "나무 냄새가 솔솔 나요.", "작은 벌레들도 여기서 쉬어 가요.", "둘이 앉기에 딱 좋아요."),
            W("rest_long", WishGroup.Walk, "rest_time", 40, 8, WishAct.Walk, "", "Moon", "앉아서 가만히 있어 봐요", "사십 초쯤 앉아 있어요",
              "아무것도 안 하는 것도 일이에요.", "눈을 감아도 좋아요.", "조용한 시간이 필요해요."),
            W("find_1", WishGroup.Walk, "find", 1, 7, WishAct.Walk, "", "Clover", "산책길에서 하나 주워 와요", "반짝이는 것을 주워요",
              "무언가 반짝였던 것 같아요.", "작은 보물을 찾아봐요.", "주머니를 비워 왔어요."),
            W("find_3", WishGroup.Walk, "find", 3, 10, WishAct.Walk, "", "Clover", "산책길에서 세 개를 주워요", "반짝이는 것을 주워요",
              "오늘은 눈이 밝은 날이에요!", "누가 먼저 찾나 볼까요?", "발밑을 잘 보며 걸어요."),
            W("find_beach", WishGroup.Walk, "find_beach", 1, 8, WishAct.Walk, "", "Star", "바닷가에서 하나 주워 와요", "모래사장에서 주워요",
              "파도가 뭘 두고 갔을까요?", "조개를 귀에 대 보고 싶어요.", "모래 속에 뭔가 숨어 있어요."),
            W("walk_night", WishGroup.Walk, "walk_night", 1, 8, WishAct.Walk, "", "Moon", "밤 산책을 나가요", "저녁 여덟 시가 지나면 나가요",
              "밤길은 별이 비춰 줘요.", "밤에만 들리는 소리가 있어요.", "자기 전에 한 바퀴 돌아요."),
            W("walk_pet", WishGroup.Walk, "walk_pet", 1, 8, WishAct.Walk, "Pet", "Hud_Pets", "반려동물과 함께 산책해요", "산책에 반려동물을 데려가요",
              "꼬리가 벌써 흔들리는데요?", "같이 가자고 눈으로 말해요.", "셋이 걸으면 더 즐거워요."),
            W("room", WishGroup.Deco, "room", 1, 7, WishAct.None, "", "Hud_Decor", "방을 조금 바꿔 볼까요?", "집에서 [방 꾸미기]를 해요",
              "가구 하나만 옮겨도 새 방 같아요.", "오늘은 다른 자리에 눕고 싶어요.", "기분을 바꾸기에 딱 좋아요."),
            W("room_add", WishGroup.Deco, "room_add", 1, 8, WishAct.None, "SpareRoom", "Hud_Decor", "방에 가구를 하나 더 놓아요", "집에서 [방 꾸미기]를 해요",
              "저기 빈자리가 보여요.", "창고에 있는 가구가 심심하대요.", "방이 더 아늑해질 거예요."),
            W("wall", WishGroup.Deco, "wall", 1, 8, WishAct.None, "Walls", "Hud_Decor", "벽지를 바꿔 볼까요?", "집에서 [방 꾸미기]의 벽지예요",
              "벽이 바뀌면 마음도 바뀌어요.", "다른 색을 보고 싶어요.", "어떤 무늬가 어울릴까요?"),
            W("floor", WishGroup.Deco, "floor", 1, 8, WishAct.None, "Floors", "Hud_Decor", "방바닥을 바꿔 볼까요?", "집에서 [방 꾸미기]의 바닥이에요",
              "바닥이 바뀌면 발소리도 달라져요.", "뒹굴기 좋은 바닥이면 좋겠어요.", "폭신해 보이는 걸로요."),
            W("garden", WishGroup.Deco, "garden", 1, 7, WishAct.None, "", "Hud_Garden", "정원 가구를 옮겨 볼까요?", "[정원 가꾸기]에서 옮겨요",
              "해가 잘 드는 자리를 찾았어요.", "조금만 옆으로 가면 딱이에요.", "정원도 가끔 새 단장이 필요해요."),
            W("garden_add", WishGroup.Deco, "garden_add", 1, 8, WishAct.None, "SpareGarden", "Hud_Garden", "정원에 가구를 하나 더 놓아요", "[정원 가꾸기]에서 놓아요",
              "손님이 오면 자랑하고 싶어요.", "빈자리가 기다리고 있어요.", "무엇을 놓을지 같이 골라요."),
            W("dress", WishGroup.Deco, "dress", 1, 6, WishAct.Dress, "", "Hud_Avatar", "오늘은 다른 옷 어때요?", "[꾸미기]에서 갈아입어요",
              "새 옷을 입으면 걸음이 가벼워져요.", "저는 스카프만 있어서 부러워요.", "거울 앞에 서 볼까요?"),
            W("dress_head", WishGroup.Deco, "dress_head", 1, 7, WishAct.Dress, "", "Hud_Avatar", "머리 모양이나 모자를 바꿔요", "[꾸미기]에서 바꿔요",
              "바람에 어울리는 머리로요!", "모자를 쓰면 다른 사람 같아요.", "어떤 모습도 잘 어울려요."),
            W("photo", WishGroup.Photo, "photo", 1, 6, WishAct.Photo, "", "Hud_Photo", "저랑 사진 한 장 찍어요", "사진을 찍어요",
              "오늘을 남겨 두고 싶어요.", "브이 하는 법을 배웠어요.", "웃지 않아도 괜찮아요."),
            W("photo_2", WishGroup.Photo, "photo", 2, 8, WishAct.Photo, "", "Hud_Photo", "사진을 두 장 찍어요", "사진을 찍어요",
              "한 장은 제가 간직할래요.", "눈을 감았을지도 모르니까요.", "다른 자세도 해 봐요."),
            W("photo_walk", WishGroup.Photo, "photo_walk", 1, 8, WishAct.Walk, "", "Hud_Photo", "산책길에서 사진을 찍어요", "산책길에서 [사진]을 눌러요",
              "꽃밭이 참 예뻤어요.", "하늘이 넓게 나오면 좋겠어요.", "걷다가 멈추고 싶은 자리에서요."),
            W("photo_sea", WishGroup.Photo, "photo_sea", 1, 9, WishAct.Walk, "", "Hud_Photo", "바다를 배경으로 찍어요", "바닷가에서 [사진]을 눌러요",
              "파도도 같이 찍히고 싶대요.", "바다 색을 기억하고 싶어요.", "바람에 머리가 날려도 좋아요."),
            W("photo_night", WishGroup.Photo, "photo_night", 1, 8, WishAct.Photo, "", "Hud_Photo", "밤 사진을 찍어요", "저녁 여덟 시가 지나면 찍어요",
              "불빛이 켜진 정원이 좋아요.", "별도 찍힐까요?", "밤에는 다들 조금 더 솔직해져요."),
            W("photo_dusk", WishGroup.Photo, "photo_dusk", 1, 8, WishAct.Photo, "", "Hud_Photo", "저녁 무렵에 사진을 찍어요", "다섯 시에서 여덟 시 사이예요",
              "하루가 저무는 색이 있어요.", "오늘도 여기까지 왔네요.", "저녁 빛은 누구에게나 다정해요."),
            W("night", WishGroup.Time, "garden_night", 30, 7, WishAct.None, "", "Moon", "밤에 정원에 나와 봐요", "저녁 여덟 시가 지나면 반딧불이 나와요",
              "반딧불이 인사하러 와요.", "밤의 정원은 조용해서 좋아요.", "같이 별을 세어 봐요."),
            W("morning", WishGroup.Time, "water_morning", 1, 7, WishAct.None, "", "Sun", "아침에 물을 한 번 줘요", "오전 다섯 시에서 열한 시 사이예요",
              "아침 물이 제일 맛있대요.", "이슬이 마르기 전에요.", "오늘 하루도 잘 부탁해요."),
            W("evening", WishGroup.Time, "home_evening", 1, 6, WishAct.None, "", "Moon", "저녁에는 집에 들어가 쉬어요", "저녁 여섯 시가 지나면 집에 들어가요",
              "창문에 불이 켜지면 따뜻해져요.", "이불이 기다리고 있어요.", "오늘도 애썼어요."),
            W("rain", WishGroup.Time, "garden_rain", 30, 8, WishAct.None, "Rain", "Umbrella", "비 오는 정원에 잠깐 있어요", "빗소리를 들어요",
              "빗소리는 자장가 같아요.", "우산이 없어도 괜찮아요.", "꽃들이 물을 마시고 있어요."),
            W("snow", WishGroup.Time, "garden_snow", 30, 8, WishAct.None, "Snow", "Cloud", "눈 오는 정원에 잠깐 있어요", "눈이 쌓이는 걸 봐요",
              "세상이 조용해지는 날이에요.", "발자국을 남겨 봐요.", "코끝이 시원해요."),
            W("pet_feed", WishGroup.Pet, "feed", 1, 6, WishAct.None, "Pet", "Hud_Pets", "반려동물에게 밥을 챙겨 줘요", "밥그릇이 뜬 친구를 눌러요",
              "배에서 꼬르륵 소리가 났어요.", "같이 먹으면 더 맛있어요.", "먹는 모습이 참 귀여워요."),
            W("pet_feed2", WishGroup.Pet, "feed", 2, 8, WishAct.None, "Pets", "Hud_Pets", "친구 둘에게 밥을 챙겨 줘요", "밥그릇이 뜬 친구를 눌러요",
              "누가 먼저 올까요?", "한 입씩 사이좋게요.", "다 같이 배부른 날이에요."),
            W("pet_treat", WishGroup.Pet, "treat", 1, 8, WishAct.None, "Pet", "item:carrot", "반려동물에게 간식을 나눠 줘요", "바구니에서 채소·열매를 줘요",
              "좋아하는 간식이 있을 거예요.", "오늘 거둔 걸 자랑해 봐요.", "간식 앞에서는 다들 착해져요."),
            W("pet_look", WishGroup.Pet, "pet_look", 1, 6, WishAct.None, "Pet", "Heart", "반려동물을 쓰다듬어 줘요", "반려동물을 눌러 봐요",
              "가만히 곁에 있어 주는 친구예요.", "눈을 맞추면 마음이 전해져요.", "오늘은 더 많이요."),
            W("breathe", WishGroup.Rest, "breathe", 1, 8, WishAct.Breathe, "", "Hud_Breathe", "같이 숨을 골라 볼까요?", "숨을 한 번 이상 골라요",
              "저도 가끔 숨 쉬는 걸 잊어요.", "들이쉬고, 내쉬고. 그거면 돼요.", "잠깐이면 충분해요."),
            W("card", WishGroup.Rest, "card", 1, 6, WishAct.Card, "", "Hud_Cards", "위로 카드를 한 장 펼쳐요", "[위로 카드]를 열어요",
              "오늘은 어떤 말이 나올까요?", "꼭 필요한 말이 올지도 몰라요.", "저도 옆에서 읽을게요."),
            W("sit_garden", WishGroup.Rest, "sit_GardenBench", 1, 7, WishAct.None, "", "Tea", "정원 벤치에 앉아 쉬어요", "나무 아래 벤치를 눌러요",
              "그 자리는 언제나 비워 둘게요.", "앉아서 정원을 바라봐요.", "나란히 앉으면 좋겠어요."),
            W("stay", WishGroup.Rest, "garden_time", 180, 8, WishAct.None, "", "Heart", "정원에 삼 분만 있어 줘요", "아무것도 안 해도 돼요",
              "곁에 있어 주는 게 제일 좋아요.", "바쁜 일은 잠시 내려놓아요.", "저랑 같이 멍하니 있어요."),
            W("visit", WishGroup.Friend, "visit", 1, 8, WishAct.Friends, "Friend", "Hud_Friends", "친구 정원에 놀러 가요", "[친구]에서 놀러 가요",
              "다른 정원은 어떤 모습일까요?", "문을 두드려 봐요.", "구경만 해도 재미있어요."),
            W("greet", WishGroup.Friend, "greet", 1, 9, WishAct.Friends, "Friend", "Letter", "친구에게 인사를 남겨요", "친구 정원 우편함에 남겨요",
              "짧은 인사도 하루를 데워 줘요.", "잘 지내냐고 물어봐요.", "먼저 건네면 더 기뻐요."),
            W("gift", WishGroup.Friend, "gift", 1, 10, WishAct.Friends, "Friend", "Hud_Basket", "친구에게 수확물을 선물해요", "친구 정원에서 선물해요",
              "나누면 두 배로 즐거워요.", "오늘 거둔 것 중에 골라 봐요.", "받는 얼굴이 떠올라요."),
        };

        public static WishInfo Find(string id) { return Array.Find(All, w => w.id == id); }
    }
}
