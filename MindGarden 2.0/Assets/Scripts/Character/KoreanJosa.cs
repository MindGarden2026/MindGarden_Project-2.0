// =============================================================
// KoreanJosa.cs
// 대사 속 {name} 자리에 이름을 넣고, 받침에 맞게 조사를 골라 줘요.
//
//   {name}        → 이름 그대로            예) "지수"
//   {name:아야}   → 이름 + 아/야 (부를 때)  예) "민준아", "지수야"
//   {name:은는}   → 이름 + 은/는            예) "민준은", "지수는"
//   {name:이가}   → 이름 + 이/가            예) "민준이", "지수가"
//   {name:을를}   → 이름 + 을/를            예) "민준을", "지수를"
//   {name:과와}   → 이름 + 과/와            예) "민준과", "지수와"
//
// 한글이 아닌 글자(영문, 숫자)로 끝나면 받침이 없는 것으로 봐요.
// =============================================================
using System.Text.RegularExpressions;

namespace MindGarden
{
    public static class KoreanJosa
    {
        private static readonly Regex Token = new Regex(@"\{name(?::([^}]*))?\}");

        /// <summary>한글 이름의 마지막 글자에 받침이 있는지</summary>
        public static bool HasBatchim(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            char c = name[name.Length - 1];
            if (c < 0xAC00 || c > 0xD7A3) return false;
            return (c - 0xAC00) % 28 != 0;
        }

        /// <summary>줄 안의 {name} 표시를 이름과 조사로 바꿔요. 이름이 비어 있으면 표시를 지워요.</summary>
        public static string Fill(string line, string name)
        {
            if (string.IsNullOrEmpty(line) || line.IndexOf("{name", System.StringComparison.Ordinal) < 0) return line;
            if (name == null) name = "";
            bool batchim = HasBatchim(name);

            return Token.Replace(line, m =>
            {
                string kind = m.Groups[1].Success ? m.Groups[1].Value : "";
                if (name.Length == 0) return "";
                switch (kind)
                {
                    case "아야": return name + (batchim ? "아" : "야");
                    case "은는": return name + (batchim ? "은" : "는");
                    case "이가": return name + (batchim ? "이" : "가");
                    case "을를": return name + (batchim ? "을" : "를");
                    case "과와": return name + (batchim ? "과" : "와");
                    default: return name;
                }
            });
        }
    }
}
