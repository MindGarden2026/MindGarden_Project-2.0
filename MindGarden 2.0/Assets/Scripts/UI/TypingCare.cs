using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 글 적는 칸을 휴대폰에서 편하게 쓰도록 맞춰요. 칸을 만들 때 TypingCare.Apply(input)을 한 번 불러 주세요.
    //  - 글자가 들어가는 자리에 커서를 보여 줘요. 누른 자리로 커서가 옮겨 가요.
    //    (안드로이드에서는 자판 위의 작은 입력 줄을 숨겨야 Unity가 커서를 그려요)
    //  - 자판을 뒤로 가기로 내리면 Unity가 글을 처음으로 되돌려요. 쓰던 글이 사라지지 않게 다시 넣어 줘요.
    public class TypingCare : MonoBehaviour
    {
        private static readonly Color Caret = new Color(0.37f, 0.55f, 0.24f);
        private static readonly Color Selected = new Color(0.66f, 0.80f, 0.48f, 0.55f);

        private InputField field;
        private string typed;       // 자판이 떠 있는 동안 마지막으로 본 글

        public static void Apply(InputField input)
        {
            input.shouldHideMobileInput = true;
            input.customCaretColor = true;
            input.caretColor = Caret;
            input.caretWidth = 4;
            input.selectionColor = Selected;
            TypingCare care = input.gameObject.AddComponent<TypingCare>();
            care.field = input;
            input.onValueChanged.AddListener(care.Look);
            input.onEndEdit.AddListener(care.Finish);
        }

        private void Update() { Look(null); }

        private void Look(string _)
        {
            if (!field.isFocused || field.wasCanceled) return;
            TouchScreenKeyboard board = field.touchScreenKeyboard;
            if (board == null || board.status == TouchScreenKeyboard.Status.Visible) typed = field.text;
        }

        private void Finish(string _)
        {
            if (field.wasCanceled && typed != null && field.text != typed) field.text = typed;
            typed = null;
        }
    }
}
