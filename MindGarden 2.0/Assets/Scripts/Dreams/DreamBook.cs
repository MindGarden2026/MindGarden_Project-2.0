using System;

namespace MindGarden
{
    /// <summary>큰 꿈의 한 단계</summary>
    public class DreamStep
    {
        public string name;         // "나무 데크"
        public string now;          // 이 단계를 시작하기 전의 모습
        public int sun, flower, crop;
        public string after;        // 이 단계를 마쳤을 때 몽이의 말
    }

    /// <summary>큰 꿈 하나</summary>
    public class DreamInfo
    {
        public string id, name, about, place;
        public bool ready;          // 이번에 지을 수 있는지. false면 그림만 보여요
        public DreamStep[] steps = new DreamStep[0];
        public string done;         // 다 이룬 뒤 수첩에 적히는 글
        public string storyTitle;
        public string[] story = new string[0];
    }

    /// <summary>연못의 물고기 한 가지</summary>
    public class FishInfo
    {
        public string id, name, about;
        public FishWhen when;
    }

    public enum FishWhen { Always, Morning, Day, Evening, Rain, Night, ClearNight }

    // 꿈 수첩에 담긴 이야기와 재료, 연못의 물고기
    //  - 재료의 수를 바꾸려면 sun·flower·crop을 고치면 돼요. 이미 담은 것은 그대로 남아요.
    //  - 그림은 장면 만들기에서 같은 순서로 넣어요 (MG_Dream_*.png, MG_Fish_*.fbx).
    // ※ 이야기 글은 AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요
    public static class DreamBook
    {
        public const string Pond = "pond", Tea = "tea", Green = "green", Pier = "pier", Diner = "diner";

        public const string FoundTitle = "수첩을 찾은 날";
        public static readonly string[] Found =
        {
            "\"땅을 파다가 이걸 찾았어요.\n정원지기님이랑 같이 쓰던\n꿈 수첩이에요.\"",
            "\"하고 싶은 게 참 많았는데,\n한 번에 다 하려다가\n그만 지쳐 버렸어요.\"",
            "\"이번에는 하나씩,\n천천히 해 볼까요?\n안 해도 괜찮고요.\"",
        };

        public static readonly DreamInfo[] Big =
        {
            new DreamInfo
            {
                id = Pond, name = "반딧불 연못", about = "잊힌 물가를 되살려서\n가만히 앉아 있기", place = "초원의 연못", ready = true,
                steps = new[]
                {
                    new DreamStep { name = "물가 치우기", now = "풀이 우거진 물가예요. 먼저 말끔히 치워 볼까요?", sun = 30, after = "\"와, 물이 다시 반짝여요!\n물고기들도 한결 편해 보여요.\"" },
                    new DreamStep { name = "나무 데크", now = "물가를 말끔히 치웠어요. 다음은 나무 데크예요.", sun = 50, flower = 6, after = "\"이제 물 위에 앉을 수 있어요.\n삐걱 소리도 정겨워요.\"" },
                    new DreamStep { name = "연꽃과 등불", now = "나무 데크가 생겼어요. 다음은 연꽃과 등불이에요.", sun = 70, flower = 10 },
                },
                done = "데크에 앉으면 물고기가 다가와요.\n밤에는 등불이 켜지고 반딧불이 떠요.",
                storyTitle = "연못을 되살린 날",
                story = new[]
                {
                    "\"정원지기님은 이 물가를\n늘 뛰어서 지나갔어요.\n앉아 보고 싶다고 적어만 두고요.\"",
                    "\"그런데 오늘은 우리가 앉아 있네요.\n아무것도 안 하고요.\"",
                    "\"이것도 꿈을 이룬 거예요.\"",
                },
            },
            new DreamInfo
            {
                id = Tea, name = "몽이네 찻집", about = "거둔 것으로 차를 끓여\n손님에게 내주기", place = "초원 입구의 풀밭", ready = true,
                steps = new[]
                {
                    new DreamStep { name = "터 닦기", now = "아직은 빈 풀밭이에요. 먼저 터를 닦아 볼까요?", sun = 50, after = "\"여기가 창구, 여기가 테이블!\n벌써 다 보이는 것 같아요.\"" },
                    new DreamStep { name = "뼈대 세우기", now = "반듯한 터가 생겼어요. 다음은 뼈대 세우기예요.", sun = 80, crop = 8, after = "\"지붕 모양이 생겼어요!\n비 오는 날에도 앉을 수 있겠어요.\"" },
                    new DreamStep { name = "몽이네 찻집", now = "뼈대가 튼튼해요. 이제 찻집을 완성할 차례예요.", sun = 110, crop = 12 },
                },
                done = "창구에서 두 가지를 고르면 차를 끓여요.\n친구나 손님과 나란히 앉아 쉬어 가요.",
                storyTitle = "찻집 문을 연 날",
                story = new[]
                {
                    "\"정원지기님은 손님 차만 챙기느라,\n자기 잔은 늘 식어 있었어요.\"",
                    "\"그래서 첫 잔은\n손님 말고\n당신 거예요.\"",
                    "\"식기 전에 마셔요.\n제가 옆에 있을게요.\"",
                },
            },
            new DreamInfo
            {
                id = Green, name = "유리 온실", about = "꽃 두 송이를 나란히 심어\n새로운 색 만나기", place = "초원 큰 나무 아래쪽 풀밭", ready = true,
                steps = new[]
                {
                    new DreamStep { name = "터 닦기", now = "아직은 빈 풀밭이에요. 먼저 터를 닦아 볼까요?", sun = 70, after = "\"벽돌을 반듯하게 놓았어요.\n햇빛이 잘 드는 자리예요.\"" },
                    new DreamStep { name = "뼈대 세우기", now = "반듯한 터가 생겼어요. 다음은 뼈대 세우기예요.", sun = 110, flower = 10, after = "\"하얀 뼈대가 섰어요!\n벌써 꽃이 가득한 것 같아요.\"" },
                    new DreamStep { name = "유리 온실", now = "뼈대가 튼튼해요. 이제 유리를 끼울 차례예요.", sun = 140, flower = 10, crop = 10 },
                },
                done = "꽃 두 송이를 나란히 심으면\n다음 날 새로운 색의 씨앗이 맺혀요.",
                storyTitle = "온실에 햇살이 든 날",
                story = new[]
                {
                    "\"꽃이 시들면 정원지기님은\n자기 탓을 했어요.\"",
                    "\"저는 땅속에 사니까 알아요.\n꽃은 진 게 아니라\n뿌리에서 쉬고 있었어요.\"",
                    "\"그때 이 말을 못 해 줬는데,\n이제야 하네요.\"",
                },
            },
            new DreamInfo
            {
                id = Pier, name = "작은 선착장", about = "물 위에 앉아서\n먼 바다 바라보기", place = "언덕 너머 바닷가", ready = true,
                steps = new[]
                {
                    new DreamStep { name = "말뚝 세우기", now = "낡은 말뚝만 남았어요. 먼저 튼튼한 말뚝을 세워 볼까요?", sun = 90, after = "\"바다까지 말뚝이 섰어요!\n파도가 와도 끄떡없어요.\"" },
                    new DreamStep { name = "마루 깔기", now = "말뚝이 튼튼해요. 다음은 마루 깔기예요.", sun = 130, flower = 10, after = "\"바다 위를 걸을 수 있어요!\n저기서는 배도 만들고 있어요.\"" },
                    new DreamStep { name = "작은 선착장", now = "마루까지 깔았어요. 이제 배를 띄울 차례예요.", sun = 160, flower = 10, crop = 10 },
                },
                done = "배를 누르면 먼 바다로 나가요.\n끝에 걸터앉으면 낚시도 할 수 있어요.",
                storyTitle = "바다가 가까워진 날",
                story = new[]
                {
                    "\"정원지기님은 바다를 좋아했어요.\n늘 '다음에 가자'고 했고요.\"",
                    "\"그 '다음'이 오늘인가 봐요.\n바다가 이렇게 가까웠네요.\"",
                    "\"빨리 안 가도 되는 배예요.\n물결이 미는 만큼만\n가면 되거든요.\"",
                },
            },
            new DreamInfo
            {
                id = Diner, name = "바닷가 식당", about = "바다가 준 것으로 요리해\n천천히 나눠 먹기", place = "언덕 너머 바닷가", ready = true,
                steps = new[]
                {
                    new DreamStep { name = "화덕과 터", now = "헌 배 한 척이 쉬고 있어요. 먼저 화덕과 터를 만들어 볼까요?", sun = 110, crop = 6, after = "\"화덕에서 벌써\n고소한 냄새가 나는 것 같아요.\"" },
                    new DreamStep { name = "뼈대와 마루", now = "화덕이 생겼어요. 다음은 뼈대와 마루예요.", sun = 150, flower = 10, after = "\"마루가 넓어요!\n다 같이 앉아도 되겠어요.\"" },
                    new DreamStep { name = "몽이네 식당", now = "마루가 튼튼해요. 이제 식당 문을 열 차례예요.", sun = 180, crop = 14 },
                },
                done = "바다 재료 하나와 요리법 하나면 충분해요.\n손님에게 내거나, 둘이 앉아 먹어요.",
                storyTitle = "식당 문을 연 날",
                story = new[]
                {
                    "\"정원지기님은\n밥을 늘 서서 먹었어요.\n바쁘다고요.\"",
                    "\"그래서 이 식당에는\n약속이 하나 있어요.\n꼭 앉아서, 천천히 먹기.\"",
                    "\"첫 손님은 우리예요.\n배고프죠?\n얼른 앉아요.\"",
                },
            },
        };

        /// <summary>순서는 장면 만들기의 물고기 모델·그림 순서와 같아요</summary>
        public static readonly FishInfo[] Fish =
        {
            new FishInfo { id = "Gold", name = "금붕어", when = FishWhen.Always, about = "꼬리를 살랑거리며 제일 먼저 나와요.\n반가운 걸 숨기지 못해요." },
            new FishInfo { id = "Koi", name = "비단잉어", when = FishWhen.Always, about = "무늬가 물 위에 번진 물감 같아요.\n서두르는 법이 없어요." },
            new FishInfo { id = "Medaka", name = "송사리", when = FishWhen.Morning, about = "아침 물가에서 반짝이는 작은 친구예요.\n작아도 제 갈 길을 알아요." },
            new FishInfo { id = "Gaksi", name = "각시붕어", when = FishWhen.Day, about = "햇살이 들면 몸빛이 무지개 같아요.\n한낮의 물가를 좋아해요." },
            new FishInfo { id = "Paradise", name = "버들붕어", when = FishWhen.Evening, about = "해가 기울 무렵 지느러미를 활짝 펴요.\n노을을 닮은 색이에요." },
            new FishInfo { id = "Loach", name = "미꾸라지", when = FishWhen.Rain, about = "비 오는 날이면 신이 나서 올라와요.\n흐린 날에도 좋은 일은 있어요." },
            new FishInfo { id = "Catfish", name = "아기 메기", when = FishWhen.Night, about = "밤이 되면 수염을 쓰다듬으며 나와요.\n어두워도 무섭지 않대요." },
            new FishInfo { id = "Moon", name = "달빛 물고기", when = FishWhen.ClearNight, about = "맑은 밤, 달이 물에 비칠 때 만나요.\n몸에 별이 몇 개 묻어 있어요." },
        };

        public static DreamInfo Find(string id) { return Array.Find(Big, d => d.id == id); }

        /// <summary>이 물고기가 지금 나올 수 있는지</summary>
        public static bool Out(FishInfo f)
        {
            float h = TimeOfDay.Hour;
            bool night = h >= 20f || h < 5f;
            switch (f.when)
            {
                case FishWhen.Morning: return h >= 5f && h < 10f;
                case FishWhen.Day: return h >= 10f && h < 16f;
                case FishWhen.Evening: return h >= 16f && h < 20f;
                // 동네 날씨를 켜지 않은 정원에서는 비를 만나기 어려워서, 저녁에도 나와요
                case FishWhen.Rain: return GardenWeather.Raining || (!WeatherSettings.Enabled && h >= 17f && h < 21f);
                case FishWhen.Night: return night;
                case FishWhen.ClearNight: return night && !GardenWeather.Falling;
                default: return true;
            }
        }
    }
}
