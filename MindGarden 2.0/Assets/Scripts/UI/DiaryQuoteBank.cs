// =============================================================
// DiaryQuoteBank.cs
// 일기장 마지막 쪽 "하루를 마치며"에 나오는 명언 모음입니다.
//
//  - 인스펙터(장면)에 저장된 목록과 별개로, 이 파일의 목록이 항상 함께 쓰여요.
//    (장면 목록은 옛날 값으로 굳어 있어서 코드로 늘려도 반영되지 않기 때문이에요.)
//  - author가 ""인 것은 몽이네 정원이 직접 건네는 말이에요. (출처 걱정 없음)
//  - 2026-12-28에 출처를 확인하고, 잘못 알려진 말(위고, 아리스토텔레스, 코리 텐 붐)은 빼거나 바로잡았어요.
//  - 새로 넣는 말은 널리 퍼진 이름을 그대로 믿지 말고, 실제 책이나 글에 있는지 확인해 주세요. 옮긴 글은 직접 다듬은 문장이에요.
//  - 새 명언을 넣을 땐 아래 목록에 Q(...) 한 줄만 추가하면 돼요.
// =============================================================
using System.Collections.Generic;

namespace MindGarden
{
    public static class DiaryQuoteBank
    {
        private static List<DiaryQuote> all;
        public static List<DiaryQuote> All { get { if (all == null) all = Build(); return all; } }

        private const EmotionType Calm = EmotionType.Calm, Joy = EmotionType.Joy, Tired = EmotionType.Tired,
            Sad = EmotionType.Sad, Anxious = EmotionType.Anxious, Angry = EmotionType.Angry,
            Lonely = EmotionType.Lonely, Numb = EmotionType.Numb, Other = EmotionType.Other;

        private static void Q(List<DiaryQuote> l, string text, string author, params EmotionType[] e)
        {
            l.Add(new DiaryQuote { text = text, author = author, emotions = e });
        }

        private static List<DiaryQuote> Build()
        {
            List<DiaryQuote> l = new List<DiaryQuote>();

            // ---- 우울 ----
            Q(l, "긴 밤에도\n아침은 조금씩 다가오고 있어요.", "", Sad, Lonely, Anxious, Numb);
            Q(l, "이 또한 지나가리라.", "오래된 격언", Sad, Lonely, Anxious, Numb);
            Q(l, "삶이 있는 한, 희망은 있다.", "키케로", Sad, Lonely, Anxious, Numb);
            Q(l, "겨울이 지나면\n봄이 온다.", "속담", Sad, Tired, Numb);
            Q(l, "구름 뒤에는\n여전히 해가 빛나고 있다.", "롱펠로", Sad, Anxious, Lonely);
            Q(l, "울고 싶은 날엔 울어도 괜찮아요.\n그것도 마음이 일하는 방식이에요.", "", Sad, Other);
            Q(l, "오늘 마음이 무거웠다면,\n그만큼 열심히 느낀 하루였어요.", "", Sad, Tired, Other);
            Q(l, "비 온 뒤에 땅이 굳는다.", "속담", Sad, Angry, Anxious);

            // ---- 외로움 ----
            Q(l, "멈춰 있는 것 같은 날에도\n마음은 제 속도로 가고 있어요.", "", Lonely, Tired);
            Q(l, "가장 중요한 것은\n눈에 보이지 않는다.", "생텍쥐페리", Lonely, Sad, Other);
            Q(l, "혼자인 시간에도\n몽이네 정원은 함께 있어요.", "", Lonely, Other);
            Q(l, "누군가를 길들인다는 건\n서로에게 하나뿐인 존재가 되는 거야.", "생텍쥐페리", Lonely, Joy);
            Q(l, "오늘 누구와도 말하지 않았어도,\n당신은 충분히 소중해요.", "", Lonely, Numb);
            Q(l, "네가 오후 네 시에 온다면\n나는 세 시부터 행복해질 거야.", "생텍쥐페리", Lonely, Joy, Calm);
            Q(l, "자신을 아는 사람은 현명하고,\n자신을 이기는 사람은 강하다.", "노자", Lonely, Anxious, Calm);

            // ---- 불안 ----
            Q(l, "천 리 길도 한 걸음부터.", "노자", Anxious, Numb, Tired);
            Q(l, "우리는 현실보다 상상 속에서\n더 자주 괴로워한다.", "세네카", Anxious);
            Q(l, "우리를 괴롭히는 것은 사건이 아니라\n그것에 대한 생각이다.", "에픽테토스", Anxious, Angry);
            Q(l, "한 번에 한 가지만.\n지금 숨 한 번이면 충분해요.", "", Anxious, Other);
            Q(l, "걱정은 내일의 슬픔을 비우지 못하고\n오늘의 힘을 비울 뿐이다.", "알렉산더 매클래런", Anxious);
            Q(l, "시작이 반이다.", "속담", Anxious, Numb, Tired);
            Q(l, "모르는 채로 오늘을 보내도 괜찮아요.\n내일의 내가 이어서 걸어 줄 거예요.", "", Anxious, Other);

            // ---- 피곤 ----
            Q(l, "쉬는 것은 게으름이 아니다.", "존 러벅", Tired, Numb, Angry);
            Q(l, "충분히 쉰 사람만\n멀리 갈 수 있어요.", "", Tired, Numb);
            Q(l, "오늘 한 일이 적어도 괜찮아요.\n하루를 버틴 것도 큰 일이에요.", "", Tired, Sad, Numb);
            Q(l, "활을 늘 당겨 두면\n시위가 끊어진다.", "오래된 격언", Tired, Angry);
            Q(l, "잘 자는 것도 오늘의 중요한 일이에요.", "", Tired, Other);
            Q(l, "고생 끝에 낙이 온다.", "속담", Tired, Sad);
            Q(l, "물은 멈춰 쉬는 동안\n다시 맑아져요.", "", Tired, Anxious, Calm);

            // ---- 화남 ----
            Q(l, "부드러움이 단단함을 이긴다.", "노자", Angry, Calm);
            Q(l, "화가 났다는 건\n지키고 싶은 게 있다는 뜻이에요.", "", Angry, Other);
            Q(l, "숨을 세 번 쉬고 나면\n마음이 조금 넓어져요.", "", Angry, Anxious);
            Q(l, "화를 낸 나도 여전히 괜찮은 사람이에요.", "", Angry, Sad);
            Q(l, "불은 바람에 커지고\n마음은 쉬어야 가라앉아요.", "", Angry, Tired);
            Q(l, "말은 마음을 거쳐 나올 때\n더 따뜻해진다.", "", Angry, Lonely);
            Q(l, "마음이 뜨거운 날엔\n식을 때까지 기다려 줘도 돼요.", "", Angry);

            // ---- 무감각 ----
            Q(l, "아무것도 느껴지지 않는 날도\n마음이 쉬는 하나의 방식이에요.", "", Numb, Tired, Other);
            Q(l, "감정이 돌아오는 데는\n시간이 걸려요. 서두르지 않아도 돼요.", "", Numb, Sad);
            Q(l, "작은 새싹도\n흙 속에서 한참 기다려요.", "", Numb, Tired, Sad);
            Q(l, "오늘의 빈 칸도\n일기의 한 쪽이에요.", "", Numb, Other);
            Q(l, "물 한 잔, 창밖 하늘 한 번.\n그걸로도 오늘은 충분해요.", "", Numb, Tired, Lonely);
            Q(l, "인간은 노력하는 한 방황한다.", "괴테", Numb, Sad, Anxious);

            // ---- 평온 ----
            Q(l, "스스로를 사랑하는 것은\n평생 이어지는 로맨스의 시작이다.", "오스카 와일드", Calm, Joy);
            Q(l, "너 자신을 알라.", "델포이 신전에 새겨진 말", Calm, Joy);
            Q(l, "마음은\n생각의 빛깔로 물든다.", "마르쿠스 아우렐리우스", Calm, Joy, Anxious);
            Q(l, "고요한 날엔\n고요함을 충분히 누려요.", "", Calm);
            Q(l, "바람이 잔잔한 오늘,\n몽이네 정원도 고요해요.", "", Calm, Joy);
            Q(l, "지금 이 순간이\n마음이 쉬는 자리예요.", "", Calm, Other);
            Q(l, "천천히 걷는 사람도\n결국 도착해요.", "", Calm, Tired);

            // ---- 기쁨 ----
            Q(l, "배우고 때로 익히면\n또한 기쁘지 아니한가.", "공자", Joy, Calm);
            Q(l, "오늘의 기쁨을\n마음속 화분에 심어 두세요.", "", Joy);
            Q(l, "기쁜 날은 그대로 기뻐해도 돼요.\n미안해하지 않아도 돼요.", "", Joy);
            Q(l, "웃은 날의 햇살은\n내일까지 남아 있어요.", "", Joy, Calm);
            Q(l, "작은 즐거움이 모여\n큰 하루가 돼요.", "", Joy, Calm);
            Q(l, "세상에서 가장 좋고 아름다운 것은\n보거나 만질 수 없고, 마음으로 느껴진다.", "헬렌 켈러", Joy, Calm, Lonely);

            // ---- 기타 / 어떤 날에도 ----
            Q(l, "내일은 또 내일의 해가 뜬다.", "마거릿 미첼");
            Q(l, "오늘도 여기까지 온 것만으로 충분해요.", "");
            Q(l, "말로 다 하지 못한 마음도\n여기서는 괜찮아요.", "", Other);
            Q(l, "이름 붙이지 못한 기분도\n소중한 내 마음이에요.", "", Other, Numb);
            Q(l, "오늘 하루도\n수고했어요.", "");
            Q(l, "마음에도 날씨가 있어요.\n오늘은 이런 날이었네요.", "");
            Q(l, "기록해 둔 오늘은\n내일의 나에게 보내는 편지예요.", "");

            return l;
        }
    }
}
