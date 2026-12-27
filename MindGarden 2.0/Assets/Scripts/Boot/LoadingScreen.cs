using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MindGarden
{
    // 로딩 화면 (Loading 장면에 하나만 있어요)
    //  - 정원 장면을 뒤에서 불러오는 동안 몽이가 언덕을 걸어요. 걷는 자리가 곧 진행 정도예요.
    //  - 정원이 다 준비되면 부드럽게 사라져요. 인터넷은 기다리지 않아요.
    //  - 정원 장면에서 바로 ▶ 해도 되게, 이 화면이 없어도 게임은 똑같이 움직여요.
    public class LoadingScreen : MonoBehaviour
    {
        [SerializeField] private string nextScene = "Prototype_Garden";
        [SerializeField] private Font font;
        [SerializeField] private Texture2D background;
        [SerializeField] private Sprite logo, bar, fill;
        [Tooltip("걷는 몽이 12장 (가로 4칸, 세로 3칸)")]
        [SerializeField] private Texture2D walk;
        [Tooltip("너무 빨리 지나가 번쩍이지 않게, 적어도 이만큼은 보여 줘요 (초)")]
        [SerializeField] private float shortest = 1.6f;

        private static readonly string[] Lines =
        {
            "정원에 햇살이 드는 중이에요.",
            "몽이가 물뿌리개를 찾고 있어요.",
            "밤사이 자란 새싹을 살펴보는 중이에요.",
            "바람이 풀잎을 깨우고 있어요.",
            "몽이가 스카프를 고쳐 매고 있어요.",
            "서두르지 않아도 괜찮아요.",
            "꽃들이 기지개를 켜는 중이에요.",
            "오늘도 와 줘서 고마워요.",
        };

        /// <summary>정원을 아직 가리고 있는지</summary>
        public static bool Covering { get; private set; }

        private const float BarWidth = 760f, BarHeight = 44f, WalkerSize = 270f;
        private RectTransform canvasRect, back, track, mongi, line;
        private RectTransform fillRect;
        private RawImage walker;
        private CanvasGroup fade;
        private Text label;
        private float shown, clock, lineTime;
        private int lineAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Covering = false; }

        private void Awake()
        {
            Covering = true;
            Build();
        }

        private void OnDestroy() { Covering = false; }

        private IEnumerator Start()
        {
            yield return null;      // 이 화면이 먼저 보이고 나서 불러오기 시작해요
            yield return null;
            AsyncOperation load = SceneManager.LoadSceneAsync(nextScene);
            load.allowSceneActivation = false;
            while (load.progress < 0.9f || clock < shortest || shown < 0.88f)
            {
                Advance(Mathf.Min(load.progress, clock / shortest * 0.9f));
                yield return null;
            }

            DontDestroyOnLoad(gameObject);      // 정원이 처음 그려질 때까지 계속 가려 둬요
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;

            // 첫 화면들은 준비하느라 느려서, 조금 매끄러워진 다음에 걷어요
            float waited = 0f;
            int smooth = 0;
            while (smooth < 4 && waited < 2.5f)
            {
                yield return null;
                waited += Time.unscaledDeltaTime;
                smooth = Time.unscaledDeltaTime < 0.06f ? smooth + 1 : 0;
                Advance(1f);
            }
            while (shown < 0.995f && waited < 3f)
            {
                waited += Time.unscaledDeltaTime;
                Advance(1f);
                yield return null;
            }

            Covering = false;
            for (float t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.7f)
            {
                fade.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
                yield return null;
            }
            Destroy(gameObject);
        }

        private void Advance(float goal) { shown = Mathf.MoveTowards(shown, goal, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 1.3f); }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            clock += dt;
            lineTime += dt;
            if (lineTime > 3.6f)
            {
                lineTime = 0f;
                lineAt = (lineAt + 1) % Lines.Length;
                label.text = Lines[lineAt];
            }
            Layout();
        }

        // 배경은 화면을 가득 덮고 아래쪽을 맞춰요. 막대와 몽이는 앞 언덕 위에 놓여요
        private void Layout()
        {
            Rect r = canvasRect.rect;
            float aspect = background != null ? (float)background.width / background.height : 0.5625f;
            float height = Mathf.Max(r.height, r.width / aspect);
            back.sizeDelta = new Vector2(height * aspect, height);

            float feet = height * 0.172f;
            track.anchoredPosition = new Vector2(0f, feet - 62f);
            line.anchoredPosition = new Vector2(0f, feet - 140f);
            float inner = BarWidth - 12f;
            fillRect.sizeDelta = new Vector2(Mathf.Max(BarHeight - 12f, inner * shown), BarHeight - 12f);
            mongi.anchoredPosition = new Vector2(-BarWidth * 0.5f + BarWidth * Mathf.Lerp(0.04f, 0.96f, shown), feet - 24f);
            int f = Accessibility.ReduceMotion ? 0 : (int)(clock * 15f) % 12;
            walker.uvRect = new Rect(f % 4 * 0.25f, 1f - (f / 4 + 1) / 3f, 0.25f, 1f / 3f);
        }

        // ---------- 화면 만들기 ----------

        private void Build()
        {
            GameObject go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            fade = go.GetComponent<CanvasGroup>();
            canvasRect = go.GetComponent<RectTransform>();

            back = Make("Back", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            RawImage bg = back.gameObject.AddComponent<RawImage>();
            bg.texture = background;
            bg.raycastTarget = false;

            // 켜자마자 보이는 그림(MG_Splash)과 같은 자리라 로고가 그대로 이어져 보여요
            RectTransform l = Make("Logo", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            Picture(l, logo, Image.Type.Simple);
            l.sizeDelta = new Vector2(860f, logo != null ? 860f * logo.rect.height / logo.rect.width : 300f);
            l.anchoredPosition = new Vector2(0f, 360f);

            track = Make("Bar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f));
            track.sizeDelta = new Vector2(BarWidth, BarHeight);
            Picture(track, bar, Image.Type.Sliced).pixelsPerUnitMultiplier = 60f / BarHeight;
            fillRect = Make("Fill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), track);
            fillRect.anchoredPosition = new Vector2(6f, 0f);
            Picture(fillRect, fill, Image.Type.Sliced).pixelsPerUnitMultiplier = 60f / (BarHeight - 12f);

            mongi = Make("Mongi", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.09f));
            mongi.sizeDelta = new Vector2(WalkerSize, WalkerSize);
            walker = mongi.gameObject.AddComponent<RawImage>();
            walker.texture = walk;
            walker.raycastTarget = false;

            line = Make("Line", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f));
            line.sizeDelta = new Vector2(1000f, 60f);
            label = line.gameObject.AddComponent<Text>();
            FontLook.Use(label, font);
            FontLook.Size(label, 38);
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.17f, 0.10f, 0.04f);
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            lineAt = Random.Range(0, Lines.Length);
            label.text = Lines[lineAt];
            Layout();
        }

        private RectTransform Make(string name, Vector2 anchor, Vector2 pivot, Transform parent = null)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform r = go.GetComponent<RectTransform>();
            r.SetParent(parent != null ? parent : canvasRect, false);
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            return r;
        }

        private static Image Picture(RectTransform r, Sprite sprite, Image.Type type)
        {
            Image i = r.gameObject.AddComponent<Image>();
            i.sprite = sprite;
            i.type = type;
            i.raycastTarget = false;
            return i;
        }
    }
}
