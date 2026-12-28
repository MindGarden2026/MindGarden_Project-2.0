using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MindGarden
{
    // 로딩 화면 (Loading 장면에 하나만 있어요)
    //  - 정원 장면을 뒤에서 불러오는 동안, 몽이가 정원 문 앞에서 맞아 줘요. 지금 시각에 따라 낮이나 밤 그림이에요.
    //  - 줄기를 따라 빛이 지나가면 꽃이 한 송이씩 피어요. 핀 만큼이 진행 정도예요.
    //  - 풀은 바람에 흔들리고, 낮에는 꽃잎이, 밤에는 반딧불이 떠다녀요. [움직임 줄이기]를 켜면 멈춰 있어요.
    //  - 정원이 다 준비되면 부드럽게 사라져요. 인터넷은 기다리지 않아요.
    //  - 정원 장면에서 바로 ▶ 해도 되게, 이 화면이 없어도 게임은 똑같이 움직여요.
    public class LoadingScreen : MonoBehaviour
    {
        [SerializeField] private string nextScene = "Prototype_Garden";
        [SerializeField] private Font font;
        [Header("배경 그림 (낮, 밤)과 움직임 지도 (빨강 = 흔들리는 풀, 초록 = 물안개, 파랑 = 몽이)")]
        [SerializeField] private Texture2D day;
        [SerializeField] private Texture2D night, mask;
        [SerializeField] private Material sceneMaterial;
        [Tooltip("그림에서 몽이 발의 높이 (0 = 맨 아래, 1 = 맨 위)")]
        [SerializeField] private float feet = 0.24f;
        [SerializeField] private Sprite logo, vine;
        [Tooltip("꽃 네 송이 (가로 4칸)")]
        [SerializeField] private Texture2D blooms;
        [SerializeField] private Texture2D petal, glow, shade;
        [Tooltip("너무 빨리 지나가 번쩍이지 않게, 적어도 이만큼은 보여 줘요 (초)")]
        [SerializeField] private float shortest = 2.4f;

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

        private const float VineWidth = 700f, VineWave = 7f;
        private const int Blooms = 7;
        private static readonly int MaskId = Shader.PropertyToID("_Mask"), WindId = Shader.PropertyToID("_Wind"), FlowId = Shader.PropertyToID("_Flow"),
            BreathId = Shader.PropertyToID("_Breath"), BaseId = Shader.PropertyToID("_BodyBase"), MistId = Shader.PropertyToID("_MistColor");

        // 떠다니는 꽃잎이나 반딧불 하나
        private class Mote
        {
            public RectTransform rect;
            public RawImage picture;
            public Vector2 at;          // 배경 그림 안의 자리 (0~1)
            public float size, speed, phase, alpha;
        }

        private RectTransform canvasRect, back, shadeRect, vineRect, line, sign, halo, tip;
        private Image vineLit;
        private Image cover;
        private Material material;
        private readonly RectTransform[] flowers = new RectTransform[Blooms], buds = new RectTransform[Blooms];
        private Mote[] motes = new Mote[0];
        private bool dark;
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

        private void OnDestroy()
        {
            Covering = false;
            if (material != null) Destroy(material);
        }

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

        // 배경은 화면을 가득 덮고 아래쪽을 맞춰요
        private void Layout()
        {
            Rect r = canvasRect.rect;
            bool still = Accessibility.ReduceMotion;
            Texture2D picture = dark ? night : day;
            float aspect = picture != null ? (float)picture.width / picture.height : 0.5625f;
            float height = Mathf.Max(r.height, r.width / aspect), width = height * aspect;
            back.sizeDelta = new Vector2(width, height);
            shadeRect.sizeDelta = new Vector2(width, height * 0.26f);

            if (material != null)
            {
                material.SetFloat(WindId, still ? 0f : 0.42f + 0.18f * Mathf.Sin(clock * 0.7f));
                material.SetFloat(FlowId, still ? 0f : clock * 0.75f);
                material.SetFloat(BreathId, still ? 0f : 0.22f + 0.22f * Mathf.Sin(clock * 1.9f));
            }

            // 켜자마자 보이는 그림(MG_Splash)의 로고 자리에서 시작해, 바탕이 걷히는 동안 하늘로 올라가요
            float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((clock - 0.25f) / 0.9f));
            cover.color = new Color(1f, 0.965f, 0.89f, 1f - open);
            float from = r.height * 0.5f + 360f, to = r.height * 0.77f;
            sign.anchoredPosition = new Vector2(0f, still ? to : Mathf.Lerp(from, to, open));
            halo.anchoredPosition = sign.anchoredPosition;

            float y = r.height * 0.107f;
            vineRect.anchoredPosition = new Vector2(0f, y);
            vineLit.fillAmount = shown;
            line.anchoredPosition = new Vector2(0f, r.height * 0.068f);
            for (int i = 0; i < Blooms; i++)
            {
                float u = (i + 0.5f) / Blooms, k = Mathf.Clamp01((shown - u) / 0.09f + 0.35f);
                float pop = k <= 0f ? 0f : Mathf.SmoothStep(0f, 1f, k) + Mathf.Sin(k * Mathf.PI) * 0.22f;
                flowers[i].anchoredPosition = buds[i].anchoredPosition = OnVine(u);
                flowers[i].localScale = new Vector3(pop, pop, 1f);
                flowers[i].localRotation = Quaternion.Euler(0f, 0f, i * 23f + (1f - k) * 90f);
                buds[i].localScale = Vector3.one * (1f - k);
            }
            tip.anchoredPosition = OnVine(shown);
            float beat = still ? 1f : 1f + 0.12f * Mathf.Sin(clock * 5f);
            tip.localScale = new Vector3(beat, beat, 1f);
            Drift(width, height, still);
        }

        // 줄기 그림의 물결과 같은 모양
        private static Vector2 OnVine(float u) { return new Vector2((u - 0.5f) * VineWidth, VineWave * Mathf.Sin(u * 9f)); }

        private void Drift(float width, float height, bool still)
        {
            float dt = still ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            foreach (Mote m in motes)
            {
                float t = clock * m.speed + m.phase;
                Vector2 at = m.at;
                if (dark)
                {
                    at += new Vector2(Mathf.Sin(t * 0.55f) * 0.030f, Mathf.Sin(t * 0.83f + m.phase) * 0.014f);
                    float blink = still ? 0.8f : 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 0.9f));
                    m.picture.color = new Color(1f, 0.90f, 0.50f, m.alpha * blink);
                }
                else
                {
                    m.at.y -= dt * 0.045f * m.speed;
                    m.at.x += dt * 0.022f * m.speed;
                    if (m.at.y < -0.04f) m.at = new Vector2(Random.Range(0f, 0.95f), 0.86f);
                    at = m.at + new Vector2(Mathf.Sin(t * 1.3f) * 0.018f, 0f);
                    m.rect.localRotation = Quaternion.Euler(0f, 0f, t * 46f);
                    m.rect.localScale = new Vector3(1f, 0.35f + 0.65f * Mathf.Abs(Mathf.Cos(t * 1.7f)), 1f);       // 팔랑팔랑 뒤집혀요
                    m.picture.color = new Color(1f, 1f, 1f, m.alpha * Mathf.Clamp01((0.84f - at.y) * 8f));
                }
                m.rect.anchoredPosition = new Vector2((at.x - 0.5f) * width, at.y * height);
            }
        }

        // ---------- 화면 만들기 ----------

        private void Build()
        {
            float late = 0f, dusk, dawn;
            if (TimeOfDay.Enabled) TimeOfDay.Get(out late, out dusk, out dawn);
            dark = late > 0.5f && night != null;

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

            Vector2 bottom = new Vector2(0.5f, 0f), middle = new Vector2(0.5f, 0.5f);
            back = Make("Back", bottom, bottom);
            RawImage bg = Raw(back, dark ? night : day, Color.white);
            if (sceneMaterial != null && mask != null)
            {
                material = new Material(sceneMaterial);
                material.SetTexture(MaskId, mask);
                material.SetFloat(BaseId, feet);
                material.SetColor(MistId, dark ? new Color(0.45f, 0.60f, 0.85f, 0.22f) : new Color(1f, 0.93f, 0.86f, 0.42f));
                bg.material = material;
            }
            shadeRect = Make("Shade", bottom, bottom);
            Raw(shadeRect, shade, dark ? new Color(0.016f, 0.03f, 0.09f, 0.62f) : new Color(0.05f, 0.08f, 0.04f, 0.60f));
            Motes();

            vineRect = Make("Vine", bottom, middle);
            vineRect.sizeDelta = new Vector2(VineWidth, VineWidth * 48f / 1400f);
            Picture(vineRect, vine, Image.Type.Simple).color = new Color(1f, 1f, 1f, 0.38f);
            RectTransform lit = Make("Lit", middle, middle, vineRect);
            lit.sizeDelta = vineRect.sizeDelta;
            vineLit = Picture(lit, vine, Image.Type.Filled);
            vineLit.fillMethod = Image.FillMethod.Horizontal;
            vineLit.color = new Color(1f, 0.91f, 0.64f);
            for (int i = 0; i < Blooms; i++)
            {
                buds[i] = Make("Bud_" + i, middle, middle, vineRect);
                buds[i].sizeDelta = new Vector2(30f, 30f);
                Raw(buds[i], glow, new Color(1f, 1f, 1f, 0.9f));
                flowers[i] = Make("Bloom_" + i, middle, middle, vineRect);
                flowers[i].sizeDelta = new Vector2(66f, 66f);
                Raw(flowers[i], blooms, Color.white).uvRect = new Rect(i % 4 * 0.25f, 0f, 0.25f, 1f);
            }
            tip = Make("Light", middle, middle, vineRect);
            tip.sizeDelta = new Vector2(110f, 110f);
            Raw(tip, glow, new Color(1f, 0.94f, 0.72f));

            line = Make("Line", bottom, middle);
            line.sizeDelta = new Vector2(1000f, 70f);
            label = line.gameObject.AddComponent<Text>();
            FontLook.Use(label, font);
            FontLook.Size(label, 40);
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(1f, 0.98f, 0.92f);
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            Shadow s = line.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0.05f, 0.06f, 0.03f, 0.55f);
            s.effectDistance = new Vector2(0f, -3f);
            lineAt = Random.Range(0, Lines.Length);
            label.text = Lines[lineAt];

            halo = Make("Halo", bottom, middle);
            halo.sizeDelta = new Vector2(1500f, 760f);
            Raw(halo, glow, dark ? new Color(0.02f, 0.05f, 0.16f, 0.30f) : new Color(1f, 0.97f, 0.88f, 0.50f));
            RectTransform c = Make("Cover", bottom, bottom);
            c.anchorMin = Vector2.zero;
            c.anchorMax = Vector2.one;
            c.offsetMin = c.offsetMax = Vector2.zero;
            cover = Picture(c, null, Image.Type.Simple);

            sign = Make("Logo", bottom, middle);
            Picture(sign, logo, Image.Type.Simple);
            sign.sizeDelta = new Vector2(860f, logo != null ? 860f * logo.rect.height / logo.rect.width : 300f);
            Layout();
        }

        private void Motes()
        {
            if (!dark && Accessibility.ReduceMotion) return;
            motes = new Mote[dark ? 26 : 22];
            for (int i = 0; i < motes.Length; i++)
            {
                Mote m = new Mote { rect = Make("Mote", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f)), phase = Random.Range(0f, 40f), speed = Random.Range(0.7f, 1.4f) };
                bool near = !dark && i % 7 == 0;        // 가까이 지나가는 큰 꽃잎
                m.at = new Vector2(Random.Range(0.1f, 0.9f), dark ? Random.Range(0.13f, 0.52f) : Random.Range(0.02f, 0.80f));
                m.size = dark ? Random.Range(26f, 58f) : near ? Random.Range(84f, 120f) : Random.Range(26f, 52f);
                m.alpha = near ? 0.5f : 0.95f;
                m.rect.sizeDelta = new Vector2(m.size, m.size);
                m.picture = Raw(m.rect, dark ? glow : petal, Color.white);
                motes[i] = m;
            }
        }

        private static RawImage Raw(RectTransform r, Texture2D texture, Color color)
        {
            RawImage i = r.gameObject.AddComponent<RawImage>();
            i.texture = texture;
            i.color = color;
            i.raycastTarget = false;
            return i;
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
