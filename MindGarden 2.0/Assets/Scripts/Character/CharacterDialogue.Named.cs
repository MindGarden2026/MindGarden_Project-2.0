// =============================================================
// CharacterDialogue.Named.cs
// 몽이가 "내 이름"을 불러 주는 대사 모음이에요. ({name} 자리에 이름이 들어가요)
//
//   {name}  {name:아야}  {name:은는}  {name:이가}  {name:을를}  {name:과와}
//   (자세한 건 KoreanJosa.cs)
//
// ※ AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요.
// ※ 원칙: 재촉·의무감·죄책감 없이, 다정하고 편안하게. "안 해도 괜찮다"는 쪽으로 말해요.
// ※ 더 늘리려면 한 줄씩 추가하세요. (쉼표 잊지 마세요)
// =============================================================
namespace MindGarden
{
    public static partial class CharacterDialogue
    {
        // 이름을 막 지었을 때
        public static readonly string[] NameSet =
        {
            "{name}… 참 예쁜 이름이에요. 오래오래 기억할게요.",
            "{name:아야}, 앞으로 그렇게 부를게요. 만나서 반가워요.",
            "{name} 님이라니, 마음에 쏙 들어요. 잘 부탁해요.",
            "와, {name:이가} 이름이었군요. 이제 더 가까워진 기분이에요.",
            "{name:아야}, 이름을 알려 줘서 고마워요.",
        };

        // 이름을 바꿨을 때
        public static readonly string[] NameChanged =
        {
            "좋아요, 이제부터 {name:아야}라고 부를게요.",
            "{name}… 새 이름도 잘 어울려요.",
            "알겠어요, {name:아야}. 언제든 바꿔도 괜찮아요.",
        };

        // 이름 짓기를 건너뛰었을 때 (이름 없이도 괜찮아요)
        public static readonly string[] NameSkipped =
        {
            "괜찮아요. 이름은 생각나면 그때 알려 줘요.",
            "천천히 정해도 돼요. 저는 여기 있을게요.",
        };

        // 처음 만났을 때 (이름을 지은 뒤 첫 인사)
        public static readonly string[] GreetingFirstNamed =
        {
            "{name:아야}, 와 줘서 고마워요. 여기는 천천히 쉬어 가는 곳이에요.",
            "{name} 님, 반가워요. 오늘도 여기 있어 줘서 좋아요.",
        };

        // 인사 (아침·낮·저녁·밤 구분 없이 어울리는 말)
        public static readonly string[] GreetingNamed =
        {
            "어서 와요, {name:아야}. 보고 싶었어요.",
            "{name:아야}, 왔구나! 오늘은 어떤 하루였어요?",
            "{name} 님, 오늘도 와 줘서 고마워요.",
            "{name:아야}, 잘 왔어요. 편하게 있다 가요.",
            "어, {name:아야}! 마침 생각하고 있었어요.",
            "{name:아야}, 정원이 {name:을를} 반기고 있어요.",
            "오늘도 만나서 기뻐요, {name:아야}.",
            "{name:아야}, 숨 한 번 크게 쉬고 가요. 여긴 편안한 곳이니까요.",
        };

        // 오랜만에 왔을 때 (며칠인지는 말하지 않아요)
        public static readonly string[] GreetingBackNamed =
        {
            "{name:아야}, 왔구나. 얼마나 지났든 괜찮아요. 반가워요.",
            "{name:아야}! 기다린 게 아니라, 그냥 계속 좋아하고 있었어요.",
            "돌아와 줘서 고마워요, {name:아야}. 정원은 {name:을를} 기억하고 있어요.",
            "{name} 님, 어서 와요. 오늘은 천천히 있다 가요.",
        };

        // 혼잣말 / 눌렀을 때
        public static readonly string[] IdleNamed =
        {
            "{name:아야}, 오늘 하루도 수고했어요.",
            "{name:아야}, 잠깐 멍하니 있어도 괜찮아요.",
            "저는 {name:이가} 편안했으면 좋겠어요.",
            "{name:아야}, 물 한 모금 마셨어요?",
            "{name} 님이랑 있으면 마음이 따뜻해져요.",
            "{name:아야}, 오늘은 어떤 기분이에요? 말하지 않아도 괜찮아요.",
            "{name:아야}, 어깨에 힘 조금만 빼 봐요.",
            "{name:은는} 지금 그대로도 충분해요.",
            "{name:아야}, 여기서는 아무것도 안 해도 돼요.",
            "{name:아야}, 햇살이 {name:을를} 좋아하나 봐요.",
            "{name:아야}, 작은 일 하나라도 해낸 날엔 칭찬해 줘요.",
            "{name} 님, 저 옆에 잠깐 앉아 있을래요?",
        };

        // 마음 기록 직후 (감정 종류 상관없이 다정하게)
        public static readonly string[] EmotionNamed =
        {
            "알려 줘서 고마워요, {name:아야}. 어떤 마음이든 괜찮아요.",
            "{name:아야}, 마음을 들여다본 것만으로도 대단해요.",
            "{name} 님의 마음, 소중히 들었어요.",
            "{name:아야}, 오늘의 마음도 여기에 두고 가요.",
            "그랬구나, {name:아야}. 곁에 있을게요.",
        };

        // 물 줄 때
        public static readonly string[] WaterNamed =
        {
            "{name:아야}, 고마워요. 새싹도 기뻐하고 있어요.",
            "{name} 님이 주는 물은 더 달게 느껴져요.",
            "{name:아야}, 손길이 참 다정해요.",
        };

        // 수확할 때
        public static readonly string[] HarvestNamed =
        {
            "{name:아야}, 잘 자랐네요. 함께 돌본 보람이 있어요.",
            "{name} 님 덕분이에요. 정말 고마워요.",
            "{name:아야}, 수고했어요. 정원이 {name:을를} 닮아 가요.",
        };

        // 심을 때
        public static readonly string[] PlantedNamed =
        {
            "{name:아야}, 좋은 자리예요. 잘 자라 줄 거예요.",
            "{name} 님 손으로 심었으니 분명 잘 자랄 거예요.",
        };

        // 정원을 넓혔을 때
        public static readonly string[] ExpandedNamed =
        {
            "{name:아야}, 정원이 넓어졌어요. 마음에 들어요?",
            "{name} 님의 정원이 점점 아늑해져요.",
        };
    }
}
