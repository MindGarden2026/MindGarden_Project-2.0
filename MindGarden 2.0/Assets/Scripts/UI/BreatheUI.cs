using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 숨 고르기: 호숫가 풀밭에 몽이와 나란히 앉아 같이 숨 쉬어요
    //  - 들이마시면 민들레 홀씨가 차오르고 바람이 잦아들어요.
    //  - 내쉬면 홀씨가 바람을 타고 날아가고, 그 바람이 풀밭을 지나가요.
    //  - 숨이 한 번 지나갈 때마다 풀숲에 작은 빛이 켜지고, 마치면 모두 하늘로 올라가요.
    //  - 바람 소리도 숨을 따라 커졌다 잦아들고, 숨이 바뀔 때 부드러운 종이 울려요. 눈을 감고 해도 괜찮아요.
    //  - 풍경·박자·몽이의 말은 오늘 고른 기분에 따라 달라요.
    //  - 시간, 횟수, 점수, 기록, 보상은 없어요. 언제든 [마쳤어요]로 끝내요.
    public class BreatheUI : GardenUIBase
    {
        [Header("연결")]
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private Camera cam;

        [Header("풍경 (0 아침 안개, 1 달밤, 2 비 갠 뒤, 3 노을)")]
        [SerializeField] private Texture2D[] scenes = new Texture2D[0];
        [Tooltip("MindGarden/BreathScene 머티리얼")]
        [SerializeField] private Material sceneMaterial;

        [Header("그림")]
        [SerializeField] private Sprite seedSprite;
        [SerializeField] private Sprite coreSprite;
        [SerializeField] private Sprite stemSprite;
        [SerializeField] private Sprite glowSprite;
        [SerializeField] private Sprite shadeSprite;

        private const int SeedCount = 84;
        private const int LightCount = 40;
        private const float SceneAspect = 0.45f;    // 풍경 그림의 가로 / 세로

        private enum Place { Dawn, Night, Rain, Dusk }

        // 기분마다 다른 풍경과 박자, 몽이의 첫마디
        private class Style
        {
            public Place place;
            public float inhale = 4f, hold = 1f, exhale = 6f, rest = 1f;
            public string hello;
        }

        private class Seed
        {
            public RectTransform rect;
            public Image image;
            public float angle, length, delay, release, sway;
        }

        private class Spark
        {
            public RectTransform rect;
            public Image image;
            public Vector2 pos;
            public float born, phase, speed;
            public bool on;
        }

        private static readonly Color[] LightColors =
        {
            new Color(1f, 0.92f, 0.70f), new Color(0.80f, 0.93f, 1f), new Color(1f, 0.97f, 0.82f), new Color(1f, 0.84f, 0.66f),
        };
        private static readonly Color[] MistColors =
        {
            new Color(1f, 0.93f, 0.88f, 0.55f), new Color(0.55f, 0.70f, 0.95f, 0.35f), new Color(1f, 1f, 1f, 0.55f), new Color(1f, 0.82f, 0.80f, 0.50f),
        };
        // 글자가 잘 보이게 화면 위쪽에 까는 색
        private static readonly Color[] ShadeColors =
        {
            new Color(0.20f, 0.26f, 0.42f, 0.55f), new Color(0.02f, 0.05f, 0.14f, 0.45f), new Color(0.12f, 0.24f, 0.36f, 0.60f), new Color(0.28f, 0.16f, 0.36f, 0.55f),
        };

        private static readonly string[] Whispers =
        {
            "홀씨가 바람을 타고 날아가요",
            "몽이도 같이 숨 쉬고 있어요",
            "바람이 풀밭을 지나가요",
            "잘하려고 하지 않아도 돼요",
            "다른 생각이 떠올라도 괜찮아요",
            "지금은 숨만 쉬어도 충분해요",
        };

        private static readonly int WindId = Shader.PropertyToID("_Wind");
        private static readonly int FlowId = Shader.PropertyToID("_Flow");
        private static readonly int BreathId = Shader.PropertyToID("_Breath");
        private static readonly int MistId = Shader.PropertyToID("_MistColor");

        private readonly Seed[] seeds = new Seed[SeedCount];
        private readonly Spark[] sparks = new Spark[LightCount];
        private GameObject root;
        private CanvasGroup all, flower;
        private RawImage scene;
        private Material material;
        private Image shade, glow, stem, core;
        private Text guide, whisper;
        private Button done;
        private Style style;
        private Vector2 heart;      // 홀씨 가운데 (화면 아래 가운데 기준, 화면 높이에 맞춰 정해요)
        private bool open, ending, rising;
        private int breaths;
        private float wind, windTo, windRate, flow, now;
        private float drawing;      // 들이마시는 바람 소리 (0~1)
        private int sleepTimeout, cullingMask;

        protected override int SortingOrder { get { return 30; } }

        // ---------- 기분에 맞추기 ----------

        private static Style StyleOf(EmotionEntry today)
        {
            Style s = new Style { place = Place.Dawn, hello = "여기 앉아서 같이 숨 쉬어요." };
            if (today == null) return s;
            switch (today.Emotion)
            {
                case EmotionType.Anxious:
                    s.place = Place.Dusk; s.exhale = 7f; s.hello = "마음이 바빴죠?\n내쉬는 숨을 조금 더 길게 해 봐요."; break;
                case EmotionType.Angry:
                    s.place = Place.Dusk; s.exhale = 7f; s.hello = "뜨거운 마음은 그대로 두고,\n숨만 길게 내보내 봐요."; break;
                case EmotionType.Tired:
                    s.place = Place.Night; s.hold = s.rest = 0.5f; s.exhale = 4.5f; s.hello = "오늘은 힘을 빼고,\n편한 만큼만 쉬어요."; break;
                case EmotionType.Lonely:
                    s.place = Place.Night; s.hello = "제가 옆에 있을게요.\n같은 박자로 숨 쉬어요."; break;
                case EmotionType.Sad:
                    s.place = Place.Rain; s.hold = s.rest = 0.5f; s.exhale = 4.5f; s.hello = "아무 말 하지 않아도 괜찮아요.\n곁에서 같이 숨 쉴게요."; break;
                case EmotionType.Numb:
                    s.place = Place.Rain; s.hold = s.rest = 0.5f; s.exhale = 4.5f; s.hello = "느껴지지 않아도 괜찮아요.\n숨이 오가는 것만 바라봐요."; break;
                case EmotionType.Joy:
                    s.hello = "좋은 마음을\n숨에 담아 천천히 머금어 봐요."; break;
                case EmotionType.Calm:
                    s.hello = "이 고요함을\n숨과 함께 조금 더 누려요."; break;
                default:
                    s.hello = "이름 붙이기 어려운 마음도 괜찮아요.\n같이 숨 쉬어요."; break;
            }
            return s;
        }

        // ---------- 열고 닫기 ----------

        public void Open()
        {
            if (open) return;
            open = true;
            ending = rising = false;
            breaths = 0;
            drawing = 0f;
            AudioManager.Breathing = true;
            wind = windTo = 0.12f;
            style = StyleOf(EmotionRecords.Today);
            int place = (int)style.place;

            ShowOthers(false);
            root.SetActive(true);
            all.alpha = 0f;
            Vector2 size = ((RectTransform)root.transform).rect.size;
            float h = Mathf.Max(size.y, size.x / SceneAspect);      // 화면을 빈틈없이 채우고, 남는 하늘은 위로 잘려요
            scene.rectTransform.sizeDelta = new Vector2(h * SceneAspect, h);
            scene.texture = place < scenes.Length ? scenes[place] : null;
            material.SetColor(MistId, MistColors[place]);
            shade.color = ShadeColors[place];

            heart = new Vector2(15f, size.y * 0.62f);
            glow.rectTransform.anchoredPosition = core.rectTransform.anchoredPosition = heart;
            stem.rectTransform.anchoredPosition = heart;
            stem.rectTransform.sizeDelta = new Vector2(26f, heart.y * 0.93f);
            foreach (Spark s in sparks) { s.on = false; s.image.enabled = false; }

            guide.text = style.hello;
            whisper.text = "어지러우면 멈추고 평소처럼 쉬어요";
            done.interactable = true;
            Draw(0f, 0f);

            sleepTimeout = Screen.sleepTimeout;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;      // 보는 동안 화면이 꺼지지 않게
            if (mover != null) mover.InputLocked = true;
            if (cam != null) cullingMask = cam.cullingMask;
            StartCoroutine(Breathe());
        }

        public bool Running { get { return open; } }

        /// <summary>뒤로 가기: [그만하기]와 같아요</summary>
        public void Stop() { if (open) Finish(); }

        private void Finish()
        {
            if (ending) return;
            ending = true;
            done.interactable = false;
            StopAllCoroutines();
            drawing = 0f;
            StartCoroutine(End());
        }

        private void Restore()
        {
            if (!open) return;
            open = false;
            AudioManager.Breathing = false;
            Screen.sleepTimeout = sleepTimeout;
            if (mover != null) mover.InputLocked = false;
            if (cam != null) cam.cullingMask = cullingMask;
        }

        private void OnDisable() { Restore(); }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
        }

        // ---------- 숨 ----------

        private IEnumerator Breathe()
        {
            flower.alpha = 0f;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.2f) { all.alpha = t; yield return null; }
            all.alpha = 1f;
            if (cam != null) cam.cullingMask = 0;               // 가려진 정원은 그리지 않아서 배터리를 아껴요
            yield return new WaitForSecondsRealtime(2.4f);      // 몽이의 첫마디를 읽을 시간

            while (true)
            {
                guide.text = "코로 천천히 들이마셔요";
                whisper.text = "";
                Wind(0.05f, style.inhale);
                AudioManager.Play(SfxId.BreathIn);
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / style.inhale)
                {
                    flower.alpha = Mathf.Max(flower.alpha, t * 3f);
                    Draw(t, 0f);
                    drawing = Mathf.Sin(t * 3.14159f);
                    yield return null;
                }
                drawing = 0f;
                flower.alpha = 1f;
                Draw(1f, 0f);
                if (style.hold > 0.7f) guide.text = "잠깐 멈춰요";
                yield return new WaitForSecondsRealtime(style.hold);

                guide.text = "입으로 천천히 내쉬어요";
                whisper.text = Whispers[breaths % Whispers.Length];
                Wind(1f, style.exhale * 0.3f);
                AudioManager.Play(SfxId.BreathOut);
                bool calming = false;
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / style.exhale)
                {
                    Draw(1f, t);
                    if (t > 0.6f && !calming) { calming = true; Wind(0.12f, style.exhale * 0.4f); }
                    yield return null;
                }
                Draw(0f, 0f);
                breaths++;
                LightUp(4);
                if (style.rest > 0.7f) guide.text = "편안하게 쉬어요";
                yield return new WaitForSecondsRealtime(style.rest);
            }
        }

        // 마치면: 켜졌던 빛이 하늘로 올라가고, 천천히 정원으로 돌아와요
        private IEnumerator End()
        {
            if (breaths > 0)
            {
                guide.text = "숨이 지나간 자리마다\n작은 빛이 피었어요";
                whisper.text = "";
                Wind(0.35f, 1.5f);
                rising = true;
                AudioManager.Play(SfxId.BreathEnd);
                WishNotes.Tell("breathe");
                float from = flower.alpha;
                for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 3.8f) { flower.alpha = from * (1f - Mathf.Clamp01(t * 2f)); yield return null; }
            }
            if (cam != null) cam.cullingMask = cullingMask;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.9f) { all.alpha = 1f - t; yield return null; }
            all.alpha = 0f;
            root.SetActive(false);
            Restore();
            ShowOthers(true);
        }

        private void Wind(float strength, float seconds)
        {
            windTo = strength;
            windRate = Mathf.Abs(strength - wind) / Mathf.Max(0.1f, seconds);
        }

        protected override void Update()
        {
            base.Update();
            if (!open) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            now += dt;
            bool still = Accessibility.ReduceMotion;
            wind = Mathf.MoveTowards(wind, windTo, windRate * dt);
            AudioManager.BreathLevel = Mathf.Max(wind, drawing * 0.45f);
            flow = Mathf.Repeat(flow + dt * (0.5f + 0.9f * wind), 1000f);
            if (!still)
            {
                material.SetFloat(WindId, wind);
                material.SetFloat(FlowId, flow);
            }
            foreach (Spark s in sparks) if (s.on) DrawSpark(s, dt, still);
        }

        // ---------- 풀숲의 작은 빛 ----------

        private void LightUp(int count)
        {
            float h = scene.rectTransform.sizeDelta.y, w = ((RectTransform)root.transform).rect.width;
            foreach (Spark s in sparks)
            {
                if (s.on) continue;
                s.on = true;
                s.born = now;
                s.phase = Random.value * 6.28f;
                s.speed = Random.Range(0.6f, 1.3f);
                float depth = Random.value;                     // 0 가까이 ~ 1 멀리
                s.pos = new Vector2(Random.Range(-0.47f, 0.47f) * w, Mathf.Lerp(0.05f, 0.34f, depth) * h);
                float size = Mathf.Lerp(74f, 30f, depth);
                s.rect.sizeDelta = new Vector2(size, size);
                if (--count <= 0) return;
            }
        }

        private void DrawSpark(Spark s, float dt, bool still)
        {
            if (rising) s.pos.y += dt * 260f * s.speed;
            float sway = still ? 0f : Mathf.Sin(now * 0.7f * s.speed + s.phase) * 9f;
            float alpha = Mathf.Clamp01((now - s.born) / 1.2f) * (0.72f + 0.28f * Mathf.Sin(now * 1.6f * s.speed + s.phase));
            Color c = LightColors[(int)style.place];
            c.a = alpha;
            s.image.enabled = true;
            s.image.color = c;
            s.rect.anchoredPosition = s.pos + new Vector2(sway, sway * 0.4f);
        }

        // ---------- 홀씨 그리기 ----------

        // inhale: 0 비었음 ~ 1 가득 참, exhale: 0 ~ 1 다 날아감
        private void Draw(float inhale, float exhale)
        {
            bool still = Accessibility.ReduceMotion;
            float full = Mathf.SmoothStep(0f, 1f, inhale) * (1f - Mathf.SmoothStep(0f, 1f, exhale));
            material.SetFloat(BreathId, still ? 0f : full);     // 꼬마와 몽이도 같이 숨 쉬어요

            Color light = LightColors[(int)style.place];
            float size = still ? 800f : Mathf.Lerp(560f, 1020f, full);
            glow.rectTransform.sizeDelta = new Vector2(size, size);
            light.a = Mathf.Lerp(0.22f, 0.56f, full);
            glow.color = light;

            foreach (Seed s in seeds)
            {
                float grow = Mathf.SmoothStep(0f, 1f, inhale * 1.7f - s.delay * 0.7f);
                float away = Mathf.Clamp01((exhale - s.release) / 0.42f);
                float alpha = grow * (1f - Mathf.SmoothStep(0f, 1f, away));
                s.image.enabled = alpha > 0.01f;
                if (!s.image.enabled) continue;
                s.image.color = new Color(1f, 1f, 1f, alpha);

                float scale = still ? 1f : 0.3f + 0.7f * grow;
                float fly = still ? 0f : away * (0.6f + 0.4f * away);
                s.rect.localScale = Vector3.one * (scale * s.length);
                s.rect.localRotation = Quaternion.Euler(0f, 0f, -(s.angle + (still ? 0f : away * (50f + 40f * s.sway))));
                s.rect.anchoredPosition = heart + new Vector2(fly * 620f + (still ? 0f : Mathf.Sin(away * 5f + s.sway * 3f) * 30f * away), fly * (230f + 120f * s.sway));
            }
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            RectTransform r = NewRect("Breathe", canvas);
            Fill(r);
            root = r.gameObject;
            all = root.AddComponent<CanvasGroup>();

            // 풍경 (뒤의 정원이 눌리지 않게 막는 역할도 해요)
            RectTransform sc = NewRect("Scene", r);
            Anchor(sc, new Vector2(0.5f, 0f), Vector2.zero);
            scene = sc.gameObject.AddComponent<RawImage>();
            material = new Material(sceneMaterial);
            scene.material = material;

            RectTransform sh = NewRect("Shade", r);
            Fill(sh);
            shade = sh.gameObject.AddComponent<Image>();
            shade.sprite = shadeSprite;
            shade.raycastTarget = false;

            for (int i = 0; i < LightCount; i++)
            {
                Spark s = new Spark();
                s.image = Piece("Light", r, glowSprite, new Vector2(50f, 50f), new Vector2(0.5f, 0.5f));
                s.rect = s.image.rectTransform;
                sparks[i] = s;
            }

            RectTransform f = NewRect("Dandelion", r);
            Fill(f);
            flower = f.gameObject.AddComponent<CanvasGroup>();
            flower.blocksRaycasts = false;
            glow = Piece("Glow", f, glowSprite, new Vector2(560f, 560f), new Vector2(0.5f, 0.5f));
            stem = Piece("Stem", f, stemSprite, new Vector2(26f, 1000f), new Vector2(0.5f, 1f));
            core = Piece("Core", f, coreSprite, new Vector2(110f, 110f), new Vector2(0.5f, 0.5f));
            System.Random rnd = new System.Random(7);
            for (int i = 0; i < SeedCount; i++)
            {
                Seed s = new Seed();
                s.image = Piece("Seed", f, seedSprite, new Vector2(205f, 320f), new Vector2(0.5f, 0.05f));
                s.rect = s.image.rectTransform;
                s.angle = i * 137.508f;                                     // 골고루 퍼지는 각도
                s.length = 0.30f + 0.70f * Mathf.Sqrt((i + 0.5f) / SeedCount);
                s.delay = (float)rnd.NextDouble();
                s.sway = (float)rnd.NextDouble() * 2f - 1f;
                // 바람이 가는 쪽(오른쪽) 홀씨부터 떠나요
                s.release = Mathf.Clamp01(0.5f - 0.38f * Mathf.Sin(s.angle * Mathf.Deg2Rad) + 0.3f * (s.delay - 0.5f)) * 0.56f;
                seeds[i] = s;
            }

            RectTransform safe = Safe;
            guide = MakeText("Guide", safe, 58, TextAnchor.MiddleCenter);
            TopRow(guide.rectTransform, 150f, 170f, 60f);
            guide.color = Color.white;
            whisper = MakeText("Whisper", safe, 38, TextAnchor.MiddleCenter);
            TopRow(whisper.rectTransform, 318f, 60f, 60f);
            whisper.color = Color.white;
            foreach (Text t in new[] { guide, whisper })
            {
                Shadow s = t.gameObject.AddComponent<Shadow>();             // 밝은 하늘에서도 또렷하게
                s.effectColor = new Color(0.08f, 0.10f, 0.20f, 0.55f);
                s.effectDistance = new Vector2(0f, -3f);
            }
            done = MakeButton("Done", safe, "마쳤어요", pillSprite, null, new Vector2(340f, 132f));
            Anchor(done.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 60f));
            done.onClick.AddListener(Finish);
            safe.SetParent(r, false);                                       // 글자와 버튼도 같이 나타나고 사라지게

            root.SetActive(false);
        }

        private Image Piece(string name, Transform parent, Sprite sprite, Vector2 size, Vector2 pivot)
        {
            RectTransform r = NewRect(name, parent);
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = pivot;
            r.sizeDelta = size;
            Image img = r.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }
    }
}
