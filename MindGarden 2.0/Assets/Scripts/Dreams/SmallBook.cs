using System;

namespace MindGarden
{
    /// <summary>작은 꿈 하나</summary>
    public class SmallInfo
    {
        public string id, name, say;
        public bool local;          // 마음 기록과 이어진 꿈. 이룬 날을 이 휴대폰에만 적어요
    }

    // 작은 꿈: 재료 없이, 지내다 보면 이뤄지는 추억
    //  - 그림은 장면 만들기에서 같은 순서로 넣어요 (MG_Small_1~15). 새로 더할 때는 맨 뒤에 더해 주세요.
    //  - 알아채는 일은 SmallDreams가 해요. id는 저장에 쓰여서 바꾸지 않아요.
    //  - 모두 몇 가지인지, 몇 가지 남았는지는 어디에도 보여 주지 않아요.
    // ※ 글은 AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요
    public static class SmallBook
    {
        public static readonly SmallInfo[] All =
        {
            new SmallInfo { id = "rain", name = "비 오는 날 함께 걷기", say = "옷은 젖었는데\n마음은 보송했어요." },
            new SmallInfo { id = "night", name = "밤하늘 아래 앉아 있기", say = "별을 세다가\n다섯에서 잊어버렸어요." },
            new SmallInfo { id = "sea", name = "바다까지 걸어가기", say = "파도가 먼저\n인사해 줬어요." },
            new SmallInfo { id = "fish", name = "연못 물고기와 인사하기", say = "저를 보고\n꼬리를 흔든 것 같아요." },
            new SmallInfo { id = "tea", name = "내 잔 먼저 마시기", say = "따뜻할 때 마시니\n더 맛있었어요." },
            new SmallInfo { id = "guest", name = "손님과 사진 찍기", say = "다들 눈을 감았는데,\n그래서 좋아요." },
            new SmallInfo { id = "snow", name = "눈 오는 정원 바라보기", say = "발자국이\n나란히 두 줄이었어요." },
            new SmallInfo { id = "dawn", name = "새벽 정원에 나와 보기", say = "꽃들도 막\n일어나는 참이었어요." },
            new SmallInfo { id = "flower", name = "일기에 말린 꽃 붙이기", say = "시든 게 아니라\n간직하는 거래요.", local = true },
            new SmallInfo { id = "tree", name = "나무 한 그루 옮겨 심기", say = "내년에는 그늘이\n더 넓어질 거예요." },
            new SmallInfo { id = "breath", name = "천천히 숨 쉬어 보기", say = "같이 쉬니까\n금방 편안해졌어요.", local = true },
            new SmallInfo { id = "still", name = "아무것도 안 하고 앉아 있기", say = "제일 어려운 꿈인 줄\n알았는데요." },
            new SmallInfo { id = "treat", name = "반려동물에게 간식 주기", say = "저도 하나 먹어 봤어요.\n비밀이에요." },
            new SmallInfo { id = "mix", name = "새로운 색의 꽃 만나기", say = "둘이 만나서\n셋이 됐어요." },
            new SmallInfo { id = "leaf", name = "추억 나무에 잎 하나 달기", say = "오늘도 여기 있었다는\n표시예요.", local = true },
        };

        public static SmallInfo Find(string id) { return Array.Find(All, s => s.id == id); }
        public static int IndexOf(string id) { return Array.FindIndex(All, s => s.id == id); }
    }
}
