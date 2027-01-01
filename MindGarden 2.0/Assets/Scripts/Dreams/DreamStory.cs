using System.Collections;
using UnityEngine;

namespace MindGarden
{
    // 몽이의 꿈 이야기 장면. 튜토리얼 이야기와 같은 종이에 글을 보여 주고, 뒤로는 진짜 정원과 초원이 보여요.
    //  - [건너뛰기]를 누르면 남은 글을 넘겨요. 지난 이야기는 수첩의 [이야기]에서 다시 읽을 수 있어요.
    public class DreamStory : MonoBehaviour
    {
        [SerializeField] private TutorialUI paper;
        [SerializeField] private HomeUI curtain;
        [SerializeField] private HomeController home;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private GardenFx fx;
        [SerializeField] private DreamUI book;
        [Tooltip("몽이가 땅에서 파낸 수첩")]
        [SerializeField] private GameObject note;

        private bool next, skip;

        /// <summary>이야기 장면이 나오는 중인지</summary>
        public static bool Running { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Running = false; }

        private void Awake() { note.SetActive(false); }

        private void OnEnable()
        {
            paper.Next += OnNext;
            paper.Skip += OnSkip;
        }

        private void OnDisable()
        {
            paper.Next -= OnNext;
            paper.Skip -= OnSkip;
            Running = false;
        }

        private void OnNext() { next = true; }
        private void OnSkip() { skip = true; }

        /// <summary>다른 화면을 치우고 이야기를 시작해요</summary>
        public void Begin()
        {
            Running = true;
            mover.InputLocked = true;
            paper.ShowOnly(u => false);
        }

        /// <summary>글을 한 장씩 보여 줘요</summary>
        public IEnumerator Tell(string[] pages, string last)
        {
            skip = false;
            for (int i = 0; i < pages.Length && !skip; i++)
            {
                next = false;
                paper.Story(pages[i], i == pages.Length - 1 ? last : "다음", pages.Length > 1 ? (i + 1) + " / " + pages.Length : "");
                while (!next && !skip) yield return null;
            }
            paper.Hide();
        }

        public void End()
        {
            paper.Hide();
            paper.ShowOnly(u => true);
            mover.InputLocked = false;
            Running = false;
        }

        // ---------- 수첩을 찾은 날 ----------

        public void PlayFound()
        {
            if (Running || home.Inside || home.IsMoving || MeadowController.Active || VisitController.Active) return;
            StartCoroutine(FoundNote());
        }

        private IEnumerator FoundNote()
        {
            Begin();
            yield return curtain.Fade(1f, 0.4f);

            // 집 앞 풀밭에 나란히 서요. 집이 없으면 지금 있는 곳에서요
            WalkMap map = WalkMap.Current;
            Vector3 middle = home.House.Placed ? home.House.Center + new Vector3(-0.15f, 0f, -2.75f) : mover.transform.position;
            Vector3 me = map.Ground(map.NearestFree(middle + new Vector3(-0.44f, 0f, 0.05f)));
            Vector3 him = map.Ground(map.NearestFree(middle + new Vector3(0.44f, 0f, 0f)));
            Vector3 book3d = (me + him) * 0.5f + new Vector3(0f, 0f, -0.30f);
            mover.Warp(me, 158f);
            mongi.Warp(him, 205f);
            mongi.PhotoSpot = him;
            mongi.PhotoLook = him + Quaternion.Euler(0f, 205f, 0f) * Vector3.forward * 3f;
            note.transform.SetPositionAndRotation(map.Ground(book3d), Quaternion.identity);
            note.SetActive(true);
            Vector3 look = (me + him) * 0.5f + new Vector3(0f, 0.42f, -0.1f);
            rig.Film(look, 0f, 11f, 4.1f, 0.16f);
            yield return new WaitForSecondsRealtime(0.2f);
            yield return curtain.Fade(0f, 0.8f);
            fx.Sparkle(book3d + Vector3.up * 0.25f, 12, new Color(1f, 0.90f, 0.50f, 1f));
            AudioManager.Play(SfxId.Discover);
            mongi.Hop();

            yield return Tell(DreamBook.Found, "펼쳐 보기");

            note.SetActive(false);
            mongi.PhotoSpot = null;
            rig.EndFilm();
            End();
            MongiDreams.SetFound();
            book.Open();
        }
    }
}
