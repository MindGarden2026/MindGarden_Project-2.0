// =============================================================
// PetDefinition.cs
// 반려동물 "종류" 하나(고양이, 강아지 등)의 설정 파일입니다. (Assets/Data/Pets/Pet_○○)
//  - 모델 하나에 털 색 머티리얼을 갈아입혀요. 색 이름과 아이콘은 같은 순서예요.
//  - 새 종류 추가: 우클릭 → Create → MindGarden → 반려동물 종류 로 만들고, PetCatalog의 Pets 목록에 넣으세요.
//    모델의 뼈 이름(Body, Head, FrontL ...)은 PetRig.cs를 봐 주세요.
// =============================================================
using UnityEngine;

namespace MindGarden
{
    /// <summary>걷는 모양</summary>
    public enum PetGait
    {
        Walk = 0,       // 네 발로 걷기 (고양이, 강아지)
        Hop = 1,        // 깡충깡충 (토끼)
        Waddle = 2,     // 뒤뚱뒤뚱 (오리)
    }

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
        [Tooltip("프로필에 보이는 한 줄 소개")]
        [TextArea(1, 3)] public string profileText = "";

        [Header("모델과 털 색 (셋의 순서를 맞춰 주세요)")]
        public GameObject model;
        public Material[] coats = new Material[0];
        public string[] coatNames = new string[0];
        public Sprite[] icons = new Sprite[0];

        [Header("움직임")]
        public PetGait gait = PetGait.Walk;
        [Tooltip("걷는 빠르기 (1초에 몇 미터)")]
        public float walkSpeed = 0.5f;
        [Tooltip("꼬리 흔드는 빠르기와 크기 (도)")]
        public float tailSpeed = 2f;
        public float tailSwing = 12f;

        public int CoatCount { get { return Mathf.Max(1, coats.Length); } }

        public Sprite IconOf(int color)
        {
            return icons.Length > 0 ? icons[Mathf.Clamp(color, 0, icons.Length - 1)] : null;
        }
    }
}
