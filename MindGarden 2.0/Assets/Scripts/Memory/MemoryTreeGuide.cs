using System.Collections;
using UnityEngine;

namespace MindGarden
{
    // 추억 나무 첫 안내. 처음 나무를 눌렀을 때 한 번만 나와요. 말하는 이는 몽이예요 (튜토리얼과 같은 말풍선).
    //  - 일기가 있으면: 나무 소개 → 잎을 직접 눌러 보기 → 그날 일기로 가는 길 → 표지판
    //  - 아직 없으면: 새싹 소개 한 장면. 네 장면은 첫 잎이 생긴 뒤 처음 누를 때 나와요.
    //  - [건너뛰기]를 누르면 다시 나오지 않아요. [설정 > 안내]에서 다시 볼 수 있어요.
    public class MemoryTreeGuide : MonoBehaviour
    {
        [SerializeField] private TutorialUI bubble;
        [SerializeField] private MemoryTreeUI ui;

        private const string SeenKey = "memory_tree_guide", HelloKey = "memory_tree_hello";

        private const string TreeText = "이 나무는 추억 나무예요.\n일기를 쓴 날마다 잎이 하나씩 돋아나요.";
        private const string LeafText = "빛나는 잎을 톡 눌러 보세요.\n그날의 일기가 떠올라요.\n잎 색은 일기를 쓴 계절을 닮았어요.";
        private const string OpenText = "[그날 일기 열기]를 누르면\n그날의 일기장이 펼쳐져요.\n화살표로 다른 날도 볼 수 있어요.";
        private const string SignText = "표지판에는 지금 나무의 이름이 있어요.\n쉬어도 잎은 떨어지지 않으니까\n쓰고 싶은 날에 천천히 써도 괜찮아요.";
        private const string SproutText = "이 새싹은 추억 나무가 될 거예요.\n첫 일기를 쓰면 첫 잎이 돋아나요.\n급하지 않으니 쓰고 싶은 날에 써 주세요.";

        private const float Bottom = 5000f;         // 말풍선을 화면 맨 아래에

        private Coroutine running;
        private bool next, pass;

        private void OnEnable()
        {
            bubble.Next += OnNext;
            bubble.Pass += OnPass;
            bubble.Skip += OnSkip;
        }

        private void OnDisable()
        {
            bubble.Next -= OnNext;
            bubble.Pass -= OnPass;
            bubble.Skip -= OnSkip;
        }

        private void OnNext() { next = true; }
        private void OnPass() { pass = true; }

        private void OnSkip()
        {
            if (running == null) return;
            PlayerPrefs.SetInt(SeenKey, 1);
            Stop();
            ui.PanelShown = true;
        }

        /// <summary>나무를 열 때마다 불러요. 이미 봤으면 아무것도 하지 않아요 (again이면 다시 보여 줘요)</summary>
        public void Begin(bool again)
        {
            bool any = ui.Tree.LeafCount > 0;
            if (!again && PlayerPrefs.GetInt(any ? SeenKey : HelloKey, 0) == 1) return;
            running = StartCoroutine(any ? Leaves() : Sprout());
        }

        /// <summary>처음 보는 것처럼 되돌려요 (시험용)</summary>
        public static void Forget()
        {
            PlayerPrefs.DeleteKey(SeenKey);
            PlayerPrefs.DeleteKey(HelloKey);
        }

        /// <summary>하던 안내를 그만둬요</summary>
        public void Stop()
        {
            if (running == null) return;
            StopCoroutine(running);
            running = null;
            bubble.Hide();
        }

        private IEnumerator Leaves()
        {
            ui.PanelShown = false;
            yield return new WaitForSecondsRealtime(Accessibility.ReduceMotion ? 0.2f : 1.6f);        // 카메라가 나무 앞에 올 때까지

            yield return Show(new TutorialView { text = TreeText, progress = "1 / 4", top = Bottom, dim = true, area = ui.TreeArea, next = "다음" });

            int leaf = ui.EasyLeaf();
            bubble.Say(new TutorialView { text = LeafText, progress = "2 / 4", top = Bottom, dim = true, through = true, area = () => ui.LeafArea(leaf) });
            while (!ui.Picked) yield return null;

            ui.PanelShown = true;
            PlayerPrefs.SetInt(SeenKey, 1);         // 여기까지 해 봤으면 다음부터는 묻지 않아요
            yield return Show(new TutorialView { text = OpenText, progress = "3 / 4", top = 70f, keep = 620f, dim = true, area = ButtonArea, next = "다음" });

            ui.PanelShown = false;
            yield return Show(new TutorialView { text = SignText, progress = "4 / 4", top = Bottom, dim = true, area = ui.SignArea, next = "알겠어요" });
            running = null;
            bubble.Hide();
            ui.PanelShown = true;
        }

        private IEnumerator Sprout()
        {
            ui.PanelShown = false;
            yield return new WaitForSecondsRealtime(Accessibility.ReduceMotion ? 0.2f : 1.4f);
            next = pass = false;
            bubble.Say(new TutorialView { text = SproutText, progress = "", top = Bottom, dim = true, area = ui.SignArea, next = "일기 쓰러 가기", pass = "나중에", plain = true });
            while (!next && !pass) yield return null;
            PlayerPrefs.SetInt(HelloKey, 1);
            bool go = next;
            running = null;
            bubble.Hide();
            ui.PanelShown = true;
            if (go) ui.GoWrite(); else ui.Shut();
        }

        private IEnumerator Show(TutorialView v)
        {
            next = false;
            bubble.Say(v);
            while (!next) yield return null;
        }

        private static readonly Vector3[] corners = new Vector3[4];

        private Rect? ButtonArea()
        {
            ui.Buttons.GetWorldCorners(corners);       // 화면에 바로 그리는 캔버스라 픽셀과 같아요
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
