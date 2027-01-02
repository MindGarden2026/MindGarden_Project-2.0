// =============================================================
// CharacterDialogue.Walk.cs
// 초원으로 산책을 나갈 때와 산책 중에 몽이가 하는 말이에요.
//
// ※ AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요.
// ※ 원칙: 재촉·의무감·죄책감 없이, 다정하고 편안하게.
// =============================================================
namespace MindGarden
{
    public static partial class CharacterDialogue
    {
        // 초원으로 나왔을 때
        public static readonly string[] WalkEnter =
        {
            "우와, 하늘이 넓어요!",
            "오늘은 어디까지 가지 않아도 돼요. 그냥 걸어요.",
            "풀 냄새 나요. 제가 옆에서 걸을게요.",
            "천천히 가요. 늦을 곳이 없으니까요.",
            "바람이 먼저 마중 나와 있었네요.",
        };

        // 정원으로 돌아왔을 때
        public static readonly string[] WalkLeave =
        {
            "다녀왔습니다! 정원이 반겨 주네요.",
            "걷고 오니까 발이 따끈해요.",
            "초원은 늘 거기 있을 거예요. 또 가고 싶을 때 가요.",
            "주머니에 바람을 조금 담아 왔어요.",
        };

        // 산책 중 혼잣말
        public static readonly string[] IdleWalk =
        {
            "저 구름, 솜사탕보다 커 보여요.",
            "언덕 위에 큰 나무가 있어요. 그늘이 넓대요.",
            "연못에 하늘이 비쳐요. 하늘이 두 개예요.",
            "길이 아닌 데로 걸어도 괜찮아요. 풀이 푹신해요.",
            "잠깐 서 있어도 산책이에요.",
            "꽃들도 저마다 친한 친구끼리 모여 피었나 봐요.",
            "뛰어도 좋고, 걸어도 좋고, 가만히 있어도 좋아요.",
            "바람 지나가는 거 보였어요? 풀이 알려 줬어요.",
            "여기선 아무 생각 안 해도 길을 잃지 않아요.",
            "돌아가는 길은 제가 기억하고 있을게요.",
            "언덕 너머에서 짠 냄새가 나는 것 같아요.",
        };

        // 앉았을 때 (벤치, 큰 나무 아래, 바닷가 통나무)
        public static string[] SatAt(WalkRest.Place place)
        {
            if (place == WalkRest.Place.GardenBench) return SatGarden;
            if (place == WalkRest.Place.Deck) return SatDeck;
            if (place == WalkRest.Place.Tea) return SatTea;
            if (place == WalkRest.Place.Pier) return SatPier;
            if (place == WalkRest.Place.Boat) return SatBoat;
            if (place == WalkRest.Place.Diner) return SatDiner;
            return place == WalkRest.Place.Bench ? SatBench : place == WalkRest.Place.Tree ? SatTree : SatLog;
        }

        private static readonly string[] SatGarden =
        {
            "우리 정원이 한눈에 보여요.",
            "나무 그늘 아래가 제일 편해요.",
            "잠깐 쉬어도 식물들은 잘 자라고 있어요.",
        };

        private static readonly string[] SatTea =
        {
            "여기가 우리 가게예요. 헤헤.",
            "차는 천천히 식어요. 우리도 천천히 있어요.",
            "전등이 조르르 걸려 있으니까 마음도 환해져요.",
        };

        private static readonly string[] SatDiner =
        {
            "여기서는 꼭 앉아서, 천천히 먹기예요.",
            "바다가 보이는 자리예요. 제일 좋은 자리!",
            "배가 안 고파도 앉아 있어도 돼요. 우리 식당이니까요.",
            "화덕이 따끈따끈해요. 마음도 데워지는 것 같아요.",
        };

        private static readonly string[] SatBoat =
        {
            "출발! 노는 안 저어도 돼요. 물결이 데려다줘요.",
            "흔들흔들. 바다가 안아 주는 것 같아요.",
            "어디로 가냐고요? 음, 저쪽이요!",
        };

        // 먼 바다에 떠 있는 동안
        public static readonly string[] IdleBoat =
        {
            "여기선 서두르는 게 하나도 없어요.",
            "우리 정원이 저기 어딘가에 있어요. 잘 있을 거예요.",
            "물결 소리를 세다가 까먹었어요. 다시 안 세도 돼요.",
            "바구니에 간식이 있어요. 배고프면 말해요.",
            "바다는 대답 대신 찰랑거려요.",
            "멀리 나온 것 같은데, 마음은 가까워졌어요.",
            "손끝을 살짝 담가 볼까요? 저는 구경만 할게요.",
        };

        private static readonly string[] SatPier =
        {
            "발밑에서 물소리가 나요. 저 끝에는 뭐가 있을까요?",
            "다리를 흔들흔들. 바다가 간지럽겠어요.",
            "멀리 볼수록 마음도 넓어지는 것 같아요.",
            "물결은 서두르지 않는데도 늘 도착해요.",
        };

        private static readonly string[] SatDeck =
        {
            "발밑에 물이 있으니까 마음도 찰랑찰랑해요.",
            "가만히 있으면 물고기가 먼저 인사하러 와요.",
            "여기 앉으려고 그렇게 애썼나 봐요. 좋다.",
        };

        private static readonly string[] SatBench =
        {
            "여기 앉으면 연못이 다 보여요.",
            "제 자리도 있네요! 나란히 앉아요.",
            "다리 쭉. 아, 좋다.",
        };

        private static readonly string[] SatTree =
        {
            "나무에 등을 기대면 나무가 숨 쉬는 것 같아요.",
            "그늘이 시원해요. 여기서 조금 있다 가요.",
            "나뭇잎 사이로 하늘이 조각조각 보여요.",
        };

        private static readonly string[] SatLog =
        {
            "여기가 제일 좋은 자리예요. 바다가 앞에 있어요.",
            "파도 소리 듣기 딱 좋은 통나무네요.",
            "같이 앉아서 바다 봐요.",
        };

        // 앉아서 쉬는 동안 하는 혼잣말
        public static readonly string[] IdleRest =
        {
            "아무 말 안 해도 괜찮아요. 저도 그냥 있을게요.",
            "쉬는 것도 오늘 한 일이에요.",
            "생각이 지나가면, 지나가게 둬요. 구름처럼요.",
            "어깨가 조금 내려왔어요?",
            "더 있다 가도 돼요. 시간은 우리 편이에요.",
            "같이 앉아 있으니까 좋아요.",
        };

        // 작은 발견을 주웠을 때 (처음 / 다시)
        public static readonly string[] FindNew =
        {
            "우와, 이런 건 처음 봐요!",
            "반짝이던 게 이거였네요.",
            "잘 간직해요. 도감에 넣어 둘게요.",
            "오늘 산책이 준 선물이에요.",
        };

        public static readonly string[] FindAgain =
        {
            "또 만났네요. 반가워요.",
            "이건 지난번 거랑 조금 다르게 생겼어요.",
            "주머니가 묵직해졌어요. 헤헤.",
        };

        // 바다가 보이는 곳에서
        public static readonly string[] IdleSea =
        {
            "바다다! 끝이 안 보여요.",
            "파도가 왔다가, 다시 가요. 급한 게 하나도 없나 봐요.",
            "파도 소리에 맞춰 숨 쉬면 조금 편안해져요.",
            "모래가 발바닥을 간질여요.",
            "저기 등대 보여요? 늘 저 자리에 있어요.",
            "조개껍데기마다 작은 바다 소리가 들어 있대요.",
            "발자국은 파도가 지워 줄 거예요. 마음껏 걸어요.",
            "마음이 꽉 찼을 때는 넓은 걸 보면 좋대요.",
        };
    }
}
