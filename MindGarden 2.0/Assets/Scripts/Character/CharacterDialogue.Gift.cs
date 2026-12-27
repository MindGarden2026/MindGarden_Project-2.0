namespace MindGarden
{
    // 수확물을 선물했을 때 몽이가 하는 말. {name} 자리에 수확물이나 식물 이름이 들어가요 (조사는 KoreanJosa.cs)
    public static partial class CharacterDialogue
    {
        public static readonly string[] Gift =
        {
            "{name:을를} 저한테요? 고마워요. 오래오래 들여다볼게요.",
            "와, {name:이가} 참 곱게 자랐네요. 굴 입구에 놓아둘게요.",
            "{name}에서 흙냄새가 나요. 제가 제일 좋아하는 냄새예요.",
            "천천히 키운 거잖아요. 그 마음까지 잘 받을게요.",
            "이렇게 좋은 걸 나눠 줘서 고마워요. 오늘 굴이 환해지겠어요.",
        };

        // 하루에 한 번, 보답으로 씨앗을 줄 때
        public static readonly string[] GiftBack =
        {
            "저도 드릴 게 있어요. 땅속에서 {name} 씨앗을 찾았어요!",
            "이건 제 보답이에요. {name} 씨앗이에요. 천천히 심어 봐요.",
            "굴을 파다가 {name} 씨앗을 만났어요. 당신 정원에 어울릴 것 같아서요.",
        };
    }
}
