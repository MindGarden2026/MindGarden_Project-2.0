// =============================================================
// PetDefinition.cs
// 반려동물 "종류" 하나(고양이, 강아지 등)의 설정 파일입니다.
//
// ▶ 그림 바꾸는 법: Assets/Data/Pets/Pet_○○ 파일을 클릭하고,
//    Inspector의 그림 칸에 디자이너가 준 PNG를 마우스로 끌어다 놓으세요. (코드는 그대로 둬도 돼요)
//    - Walk Frames : 걷는 그림 (2장 이상이면 번갈아 보여 줘요)
//    - Sit Sprite  : 앉아 있는 그림
//    - Sleep Sprite: 자는 그림
//    - Icon        : 입양 창에 보이는 그림 (비우면 앉은 그림을 써요)
//    ※ 그림의 "피벗"은 발 아래 가운데에 두세요. (Sprite Editor의 Pivot → Bottom 근처)
// ▶ 새 종류 추가: 프로젝트 창에서 우클릭 → Create → MindGarden → 반려동물 종류 로 새 파일을 만들고,
//    PetCatalog 파일의 Pets 목록에 끌어다 놓으면 끝이에요.
// ※ 지금 들어 있는 그림은 모두 임시(더미)입니다.
// =============================================================
using UnityEngine;

namespace MindGarden
{
    [CreateAssetMenu(fileName = "Pet_new", menuName = "MindGarden/반려동물 종류")]
    public class PetDefinition : ScriptableObject
    {
        [Header("기본 정보")]
        [Tooltip("저장 파일에 적히는 이름표. 한 번 정하면 바꾸지 마세요. (예: cat)")]
        public string id = "cat";
        [Tooltip("화면에 보이는 이름 (예: 고양이)")]
        public string displayName = "고양이";
        [Tooltip("첫 친구 이후에 더 데려올 때 드는 햇살")]
        public int adoptPrice = 50;

        [Tooltip("프로필에 보이는 한 줄 소개 (임시 문구)")]
        [TextArea(1, 3)] public string profileText = "";

        [Header("그림 (디자이너 PNG를 끌어다 놓으세요)")]
        public Sprite icon;
        public Sprite[] walkFrames;
        public Sprite sitSprite;
        public Sprite sleepSprite;
        public Color tint = Color.white;
        [Tooltip("크기 배율. 1이 그림 원래 크기")]
        public float scale = 1f;

        [Header("움직임")]
        [Tooltip("걷는 빠르기 (1초에 월드 단위. 내 캐릭터는 4.5)")]
        public float walkSpeed = 1.4f;
        [Tooltip("걷는 그림이 바뀌는 빠르기 (1초에 몇 장)")]
        public float walkFps = 4f;
        [Tooltip("걸을 때 위아래로 튀는 높이")]
        public float bobHeight = 0.04f;

        public Sprite IconOrSit { get { return icon != null ? icon : sitSprite; } }
    }
}
