// =============================================================
// PlayerProfile.cs
// 내 이름(닉네임), 친구 코드, 방문 받기 설정입니다. (기기 안에만 저장돼요)
//
//  - 닉네임은 자유 입력이 아니라 "분위기 단어 + 동물"을 골라 만들어요. (예: 졸린 두더지)
//    → 이상한 이름이 만들어질 수 없어서 금칙어 검사가 필요 없어요.
//  - 친구 코드는 처음 한 번 만들어 두고 계속 써요. (8글자, 헷갈리는 글자 제외)
//  - 서버가 생기면 코드는 서버가 발급하는 값으로 바꿔 끼워요.
// =============================================================
using System;
using System.Text;
using UnityEngine;

namespace MindGarden
{
    public static class PlayerProfile
    {
        public static readonly string[] Adjectives =
        {
            "졸린", "포근한", "느긋한", "수줍은", "반짝이는", "말랑한",
            "차분한", "든든한", "엉뚱한", "다정한", "조용한", "햇살 가득한",
        };

        public static readonly string[] Animals =
        {
            "두더지", "다람쥐", "토끼", "고양이", "강아지", "여우",
            "곰", "오리", "고슴도치", "거북이", "수달", "참새",
        };

        public const string DefaultName = "작은 방문자";

        private const string AdjKey = "nick_adj";
        private const string AnimalKey = "nick_animal";
        private const string CodeKey = "friend_code";
        private const string VisitClosedKey = "visit_closed";
        private const string CodeChars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // 0/O, 1/I 제외

        // ---------- 내가 부르는 이름 (몽이가 불러 줘요) ----------
        // 자유 입력이지만 이 기기 안에서만 쓰고, 친구/방문자/서버에는 절대 보내지 않아요.
        // (친구에게 보이는 이름은 위의 "분위기 단어 + 동물" 닉네임이에요)
        private const string MyNameKey = "my_name";
        private const string NamePromptedKey = "my_name_prompted";
        public const int MyNameMaxLength = 8;

        /// <summary>내가 부르는 이름이 바뀌면 알려 줘요. (몽이가 확인 인사를 해요)</summary>
        public static event Action MyNameChanged;

        public static string MyName { get { return PlayerPrefs.GetString(MyNameKey, ""); } }
        public static bool HasMyName { get { return MyName.Length > 0; } }

        /// <summary>처음 이름을 지어 보라고 물어봤는지 (건너뛰어도 true)</summary>
        public static bool NamePrompted { get { return PlayerPrefs.GetInt(NamePromptedKey, 0) == 1; } }

        public static void MarkNamePrompted()
        {
            PlayerPrefs.SetInt(NamePromptedKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// 입력을 다듬어요: 앞뒤 공백 제거, 연속 공백 하나로, 글자·숫자·공백·'-'·'.'·'_' 만 남김, 최대 8글자.
        /// (&lt; &gt; 같은 기호를 빼서 글자 꾸밈 코드가 끼어들 수 없어요) 비면 null.
        /// </summary>
        public static string SanitizeName(string raw) { return SanitizeText(raw, MyNameMaxLength); }

        /// <summary>SanitizeName과 같은 규칙으로, 최대 글자 수만 직접 정해요. (친구 메모 등)</summary>
        public static string SanitizeText(string raw, int maxLength)
        {
            if (string.IsNullOrEmpty(raw)) return null;

            StringBuilder sb = new StringBuilder();
            bool lastSpace = true;   // 앞쪽 공백은 건너뜀
            foreach (char c in raw)
            {
                if (char.IsLetterOrDigit(c)) { sb.Append(c); lastSpace = false; }
                else if (c == '-' || c == '.' || c == '_') { sb.Append(c); lastSpace = false; }
                else if (char.IsWhiteSpace(c))
                {
                    if (!lastSpace) { sb.Append(' '); lastSpace = true; }
                }
                if (sb.Length >= maxLength) break;
            }
            string result = sb.ToString().Trim();
            return result.Length == 0 ? null : result;
        }

        /// <summary>내가 부르는 이름을 저장해요. 저장된 이름(다듬은 값)을 돌려주고, 쓸 수 없으면 null.</summary>
        public static string SetMyName(string raw)
        {
            string name = SanitizeName(raw);
            if (name == null) return null;
            PlayerPrefs.SetString(MyNameKey, name);
            PlayerPrefs.SetInt(NamePromptedKey, 1);
            PlayerPrefs.Save();
            MyNameChanged?.Invoke();
            return name;
        }

        /// <summary>내가 부르는 이름을 지워요. 다시 묻지는 않아요.</summary>
        public static void ClearMyName()
        {
            PlayerPrefs.DeleteKey(MyNameKey);
            PlayerPrefs.SetInt(NamePromptedKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>이름·방문 설정이 바뀌면 알려 줘요. (공개 정보를 다시 내보내는 데 써요)</summary>
        public static event Action Changed;

        public static int AdjIndex { get { return PlayerPrefs.GetInt(AdjKey, -1); } }
        public static int AnimalIndex { get { return PlayerPrefs.GetInt(AnimalKey, -1); } }

        public static string DisplayName { get { return NameOf(AdjIndex, AnimalIndex); } }

        /// <summary>단어 번호로 닉네임을 만들어요. 서버에는 번호만 오가서, 이상한 글이 이름으로 보일 수 없어요</summary>
        public static string NameOf(int adj, int animal)
        {
            if (adj < 0 || adj >= Adjectives.Length || animal < 0 || animal >= Animals.Length) return DefaultName;
            return Adjectives[adj] + " " + Animals[animal];
        }

        public static void SetNickname(int adjIndex, int animalIndex)
        {
            if (adjIndex < 0 || adjIndex >= Adjectives.Length) return;
            if (animalIndex < 0 || animalIndex >= Animals.Length) return;
            PlayerPrefs.SetInt(AdjKey, adjIndex);
            PlayerPrefs.SetInt(AnimalKey, animalIndex);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>내 친구 코드 (8글자). 처음 부를 때 한 번만 만들어요.</summary>
        public static string FriendCode
        {
            get
            {
                string code = PlayerPrefs.GetString(CodeKey, "");
                if (code.Length == 8) return code;

                System.Random rnd = new System.Random(Guid.NewGuid().GetHashCode());
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < 8; i++) sb.Append(CodeChars[rnd.Next(0, CodeChars.Length)]);
                code = sb.ToString();
                PlayerPrefs.SetString(CodeKey, code);
                PlayerPrefs.Save();
                return code;
            }
        }

        /// <summary>겹치지 않는 코드를 새로 뽑을 때 쓰는 무작위 8글자 (서버에서 중복 검사해요)</summary>
        public static string RandomFriendCode()
        {
            System.Random rnd = new System.Random(Guid.NewGuid().GetHashCode());
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < 8; i++) sb.Append(CodeChars[rnd.Next(0, CodeChars.Length)]);
            return sb.ToString();
        }

        /// <summary>서버 정보를 지웠을 때: 다음에는 새 코드로 시작해요</summary>
        public static void ForgetFriendCode()
        {
            PlayerPrefs.DeleteKey(CodeKey);
            PlayerPrefs.Save();
        }

        /// <summary>서버가 정해 준 코드를 기기에도 저장해요. 모양이 맞지 않으면 무시해요.</summary>
        public static bool SetFriendCode(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length != 8) return false;
            foreach (char c in code) if (CodeChars.IndexOf(c) < 0) return false;
            PlayerPrefs.SetString(CodeKey, code);
            PlayerPrefs.Save();
            return true;
        }

        /// <summary>화면에 보여 줄 모양 (ABCD-EFGH)</summary>
        public static string FormattedCode
        {
            get { string c = FriendCode; return c.Substring(0, 4) + "-" + c.Substring(4); }
        }

        /// <summary>켜면 친구도 내 정원을 방문할 수 없어요.</summary>
        public static bool VisitClosed
        {
            get { return PlayerPrefs.GetInt(VisitClosedKey, 0) == 1; }
            set
            {
                PlayerPrefs.SetInt(VisitClosedKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
    }
}
