using System;
using System.Collections.Generic;

namespace MindGarden
{
    // 휴대폰 알림에 적는 글.
    //  - 재촉하거나 미안하게 만드는 말은 쓰지 않아요 ("기다리고 있어요", "왜 안 와요", "잊었어요?" 같은 말).
    //  - 잠금 화면에서 다른 사람이 볼 수도 있어요. 기분, 일기, 마음 기록과 내 이름은 적지 않아요.
    public static class NoticeLines
    {
        public const string MongiTitle = "몽이가 안부를 전해요";

        private static readonly string[] Grown =
        {
            "시들지 않으니 편할 때 보러 와요.",
            "천천히 와도 그대로 있을게요.",
            "몽이가 곁에서 잘 지키고 있을게요.",
            "서두르지 않아도 괜찮아요.",
        };

        private static readonly string[] Any =
        {
            "저는 정원에서 잘 지내고 있어요.",
            "물 한 잔 마셨어요? 저는 방금 마셨어요.",
            "정원에 바람이 부드럽게 불어요. 잠깐 숨 돌려요.",
            "어깨에 힘을 한 번 툭 내려놓아 봐요.",
            "창밖을 한 번 바라보는 건 어때요?",
            "답장은 안 해도 돼요. 그냥 인사하고 싶었어요.",
            "정원은 그대로 있어요. 마음 놓고 다녀와요.",
            "아무것도 안 하는 시간도 좋은 시간이에요.",
        };
        private static readonly string[] Morning =
        {
            "좋은 아침이에요. 오늘도 천천히 가요.",
            "아침 햇살이 정원에 내려왔어요.",
            "기지개 한 번 켜고 시작해요. 저도 같이할게요.",
        };
        private static readonly string[] Noon =
        {
            "점심은 먹었어요? 저는 도토리를 먹었어요.",
            "잠깐 눈을 감고 쉬어도 괜찮아요.",
            "오후도 천천히, 할 수 있는 만큼만요.",
        };
        private static readonly string[] Evening =
        {
            "오늘도 애썼어요. 저는 정원에 있을게요.",
            "하루가 저물어요. 이제 조금 쉬어도 돼요.",
            "정원에 등불을 켜 두었어요. 편안한 밤 보내요.",
        };

        /// <summary>다 자란 식물을 알리는 제목</summary>
        public static string GrownTitle(IList<string> names)
        {
            if (names.Count == 1) return KoreanJosa.Fill("{name:이가} 다 자랐어요", names[0]);
            if (names.Count == 2) return KoreanJosa.Fill("{name:과와} ", names[0]) + KoreanJosa.Fill("{name:이가} 다 자랐어요", names[1]);
            return names[0] + " 등 식물 " + names.Count + "가지가 다 자랐어요";
        }

        public static string GrownText() { return Grown[UnityEngine.Random.Range(0, Grown.Length)]; }

        /// <summary>안부 count개를 서로 다르게 골라요. slot: 0 아침, 1 낮, 2 저녁</summary>
        public static List<string> Mongi(int slot, int count)
        {
            List<string> all = new List<string>(Any), picked = new List<string>();
            all.AddRange(slot == 0 ? Morning : slot == 1 ? Noon : Evening);
            while (picked.Count < count && all.Count > 0)
            {
                int i = UnityEngine.Random.Range(0, all.Count);
                picked.Add(all[i]);
                all.RemoveAt(i);
            }
            return picked;
        }
    }
}
