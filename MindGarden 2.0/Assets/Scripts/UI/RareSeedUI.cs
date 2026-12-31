using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 특별한 씨앗을 처음 찾았을 때의 화면
    //  - 거둔 밭에서 빛이 떠올라 두근거리다가, 고리가 퍼지며 씨앗 봉투가 튀어나와요. 그 식물의 꽃이 봉투를 둘러싸고 꽃잎이 흩날려요.
    //  - 색과 꽃잎은 식물마다 달라요 (PlantData의 rare 칸들).
    //  - 화면을 누르면 앞부분을 건너뛰어요. [움직임 줄이기]면 빛줄기와 고리 없이 조용히 나타나요.
    //  - 이미 만난 씨앗은 이 화면 없이 안내 글로만 알려요 (PlotInteraction).
    public class RareSeedUI : GardenUIBase
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private Sprite rays, ring, glow, star;

        private const float Burst = 1.75f;                  // 봉투가 튀어나오는 때 (초)
        private const float StageHeight = 1700f, StageLift = 146f;
        private const int FallCount = 44, PopCount = 40, StarCount = 32, WreathCount = 10;

        private class Job
        {
            public PlantData plant;
            public Vector3 from;
            public string say;
            public float wait;
        }

        private class Bit
        {
            public RectTransform rect;
            public Image image;
            public float x, y, speed, sway, phase, spin, size;
        }

        private readonly Queue<Job> jobs = new Queue<Job>();
        private readonly List<Bit> falls = new List<Bit>(), pops = new List<Bit>(), stars = new List<Bit>(), wreath = new List<Bit>();
        private readonly Image[] rings = new Image[3];
        private GameObject root;
        private RectTransform canvasRect, holder, stage;
        private Image dim, middle, rayA, rayB, halo, orb, seed, packet, flash;
        private CanvasGroup title, plate, buttons;
        private Text nameText, sayText;
        private Outline titleEdge;
        private Job now;
        private float time;
        private Vector2 start;
        private bool opened;

        // 다른 창과 안내 글보다 위, 시작 화면(55)보다 아래
        protected override int SortingOrder { get { return 54; } }

        /// <summary>보여 줘요. 다른 창이 열려 있으면 닫힐 때까지 기다려요. partner: 제 짝을 거두다가 나왔는지</summary>
        public void Open(PlantData plant, Vector3 from, bool partner, float wait)
        {
            jobs.Enqueue(new Job { plant = plant, from = from, wait = wait, say = partner ? plant.rareFound : "밭을 돌보다가 찾았어요" });
        }

        /// <summary>몽이가 선물로 준 씨앗</summary>
        public void OpenGift(PlantData plant, Vector3 from)
        {
            jobs.Enqueue(new Job { plant = plant, from = from, wait = 0.3f, say = "몽이가 아껴 둔 씨앗이에요" });
        }

        protected override void Update()
        {
            base.Update();
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (now == null)
            {
                if (jobs.Count == 0) return;
                Job next = jobs.Peek();
                next.wait -= dt;
                if (next.wait > 0f || AnyWindowOpen || LoadingScreen.Covering) return;
                Begin(jobs.Dequeue());
            }
            time += dt;
            Draw();
        }

        private void Begin(Job job)
        {
            now = job;
            PlantData p = job.plant;
            bool still = Accessibility.ReduceMotion;
            time = still ? Burst : 0f;
            opened = false;
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            float have = holder.rect.height;
            stage.localScale = Vector3.one * Mathf.Min(1f, have > 1f ? have / StageHeight : 1f);

            start = new Vector2(-240f, -700f);
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 s = cam.WorldToScreenPoint(job.from + Vector3.up * 0.3f);
                if (s.z > 0f) RectTransformUtility.ScreenPointToLocalPointInRectangle(stage, s, null, out start);
            }
            dim.color = Clear(p.rareDeep);
            middle.color = Clear(p.rareMid);
            packet.sprite = p.GetSeedSprite();
            seed.sprite = p.seedPicture != null ? p.seedPicture : p.GetSeedSprite();
            nameText.text = p.displayName;
            sayText.text = job.say;
            titleEdge.effectColor = new Color(p.rareDeep.r * 0.7f, p.rareDeep.g * 0.7f, p.rareDeep.b * 0.7f, 0.85f);
            foreach (Bit b in falls) Dress(b, p);
            foreach (Bit b in pops) Dress(b, p);
            foreach (Bit b in wreath)
            {
                b.image.sprite = p.rareWreath;
                b.image.enabled = p.rareWreath != null;
            }
            if (!still) AudioManager.Play(SfxId.RareRise);
            Draw();
        }

        private static void Dress(Bit b, PlantData p)
        {
            Sprite s = p.rarePetals != null && p.rarePetals.Length > 0 ? p.rarePetals[Random.Range(0, p.rarePetals.Length)] : null;
            b.image.sprite = s;
            b.image.enabled = s != null;
            if (s != null) b.rect.sizeDelta = s.rect.size * 0.667f;
        }

        // ---------- 그리기 ----------

        private void Draw()
        {
            PlantData p = now.plant;
            bool still = Accessibility.ReduceMotion;
            float u = time - Burst, dark = still ? Ease(0f, 0.5f, u) : Ease(0.55f, 1.15f, time);
            dim.color = Fade(p.rareDeep, 0.88f * dark);
            middle.color = Fade(p.rareMid, 0.92f * dark);

            // 1. 빛이 떠올라 두근거려요
            bool rising = u < 0f;
            orb.enabled = seed.enabled = rising;
            if (rising)
            {
                float k = Ease(0.05f, 0.95f, time), beat = time > 1f ? Mathf.Max(0f, Mathf.Sin((time - 1f) * 13f)) * (time - 0.5f) : 0f;
                Vector2 at = Vector2.Lerp(start, Vector2.zero, k) + new Vector2(Mathf.Sin(k * Mathf.PI) * 76f, 0f);
                float size = (0.55f + 0.95f * k) * (1f + 0.13f * beat);
                orb.color = Fade(Color.Lerp(p.rareGlow, Color.white, 0.35f), Mathf.Min(1f, time * 6f));
                Put(orb.rectTransform, at, 360f * size, 0f);
                seed.color = Fade(Color.white, Ease(0.4f, 0.8f, k));
                Put(seed.rectTransform, at, 200f * k * (1f + 0.13f * beat), time > 1f ? 6f * Mathf.Sin(time * 22f) : 0f);
            }
            else if (!opened)
            {
                opened = true;
                AudioManager.Play(SfxId.RareOpen);
                PhoneBuzz.Soft();
            }

            // 2. 고리와 빛줄기
            float on = Mathf.Clamp01(u * 3f), wide = Mathf.Min(1f, Mathf.Max(0f, u) * 2.2f);
            rayA.enabled = rayB.enabled = halo.enabled = packet.enabled = !rising;
            for (int i = 0; i < rings.Length; i++)
            {
                float q = (u - i * 0.16f) / 0.8f;
                bool show = !still && q > 0f && q < 1f;
                rings[i].enabled = show;
                if (!show) continue;
                rings[i].color = Fade(i == 0 ? Color.white : i == 1 ? new Color(1f, 0.85f, 0.5f) : p.rareGlow, 0.85f * (1f - q));
                Put(rings[i].rectTransform, Vector2.zero, 200f + 2000f * (1f - Mathf.Pow(1f - q, 2.4f)), 0f);
            }
            float bob = still ? 0f : 10f * Mathf.Sin(Mathf.Max(0f, u) * 2.1f);
            if (!rising)
            {
                rayA.color = Fade(p.rareRay, (still ? 0.3f : 0.62f) * on);
                rayB.color = Fade(new Color(1f, 0.86f, 0.52f), still ? 0f : 0.5f * on);
                halo.color = Fade(p.rareGlow, 0.6f * on);
                Put(rayA.rectTransform, new Vector2(0f, bob), 1900f + 700f * wide, still ? 0f : u * 9f);
                Put(rayB.rectTransform, new Vector2(0f, bob), 1400f + 640f * wide, 20f - u * 6f);
                Put(halo.rectTransform, new Vector2(0f, bob), 1320f, 0f);

                // 3. 봉투와 둘러싼 꽃
                float a = still ? 1f : Mathf.Clamp01(u / 0.35f);
                Put(packet.rectTransform, new Vector2(0f, bob), 592f * Mathf.Max(0.05f, Over(a)), still ? 0f : 4f * Mathf.Sin(u * 1.3f));
                packet.color = Fade(Color.white, still ? on : 1f);
                for (int i = 0; i < wreath.Count; i++)
                {
                    float k = still ? on : Mathf.Clamp01((u - 0.12f - i * 0.045f) / 0.38f), q = k <= 0f ? 0f : Over(k), d = i * Mathf.PI * 2f / WreathCount;
                    float drift = still ? 0f : 8f * Mathf.Sin(u * 1.5f + i);
                    wreath[i].rect.gameObject.SetActive(q > 0.05f);
                    Put(wreath[i].rect, new Vector2(Mathf.Sin(d) * (276f + drift), Mathf.Cos(d) * (344f + drift)) * Mathf.Min(1f, q) + new Vector2(0f, bob),
                        (i % 2 == 0 ? 222f : 186f) * q, -d * Mathf.Rad2Deg + (still ? 0f : 5f * Mathf.Sin(u * 1.6f + i)));
                }
            }
            else foreach (Bit b in wreath) b.rect.gameObject.SetActive(false);

            Petals(u, still);

            // 4. 이름과 단추
            Reveal(title, u, still ? 0f : 0.35f, new Vector2(0f, 610f), 32f);
            Reveal(plate, u, still ? 0f : 0.6f, new Vector2(0f, -555f), -36f);
            Reveal(buttons, u, still ? 0.2f : 1.15f, new Vector2(0f, -896f), -28f);
            buttons.interactable = buttons.blocksRaycasts = buttons.alpha > 0.5f;
            flash.color = new Color(1f, 1f, 1f, still || u < 0f || u > 0.28f ? 0f : 0.34f * Mathf.Pow(1f - u / 0.28f, 1.6f));
        }

        private void Petals(float u, bool still)
        {
            Rect r = canvasRect.rect;
            float k = stage.localScale.x, high = r.height / k + 120f, half = r.width * 0.5f / k;
            foreach (Bit b in falls)
            {
                bool show = !still && u > 0f;
                if (b.rect.gameObject.activeSelf != show) b.rect.gameObject.SetActive(show);
                if (!show) continue;
                float y = Mathf.Repeat(b.y * high + b.speed * (u + 3.5f), high), x = b.x * half + b.sway * Mathf.Sin(u * 1.1f + b.phase);
                Vector2 at = new Vector2(x, high * 0.5f - StageLift - y);
                bool behind = Mathf.Abs(at.x) < 300f && Mathf.Abs(at.y) < 380f;      // 봉투 앞에서는 옅게
                b.image.color = Fade(Color.white, 0.85f * Mathf.Min(1f, u * 1.5f) * (behind ? 0.3f : 1f));
                Turn(b, at, b.phase * 57f + b.spin * u);
            }
            foreach (Bit b in pops)
            {
                bool show = !still && u > 0f && u < 1.5f;
                if (b.rect.gameObject.activeSelf != show) b.rect.gameObject.SetActive(show);
                if (!show) continue;
                float q = 1f - Mathf.Exp(-u * 3.2f);
                b.image.color = Fade(Color.white, 1f - Ease(0.7f, 1.5f, u));
                Turn(b, new Vector2(Mathf.Cos(b.phase), Mathf.Sin(b.phase)) * b.speed * q - new Vector2(0f, 140f * u * u), b.phase * 57f + b.spin * u);
            }
            foreach (Bit b in stars)
            {
                float s = u <= 0f ? 0f : still ? 0.6f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Repeat(u + b.phase, b.speed) / b.speed * Mathf.PI)), 3f);
                b.image.color = Fade(new Color(1f, 0.98f, 0.88f), s * Mathf.Min(1f, u * 2f));
            }
        }

        private static void Turn(Bit b, Vector2 at, float angle)
        {
            b.rect.anchoredPosition = at;
            b.rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private static void Put(RectTransform r, Vector2 at, float size, float angle)
        {
            r.anchoredPosition = at;
            r.sizeDelta = new Vector2(size, size);
            r.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private static void Reveal(CanvasGroup g, float u, float at, Vector2 home, float slide)
        {
            float k = Ease(at, at + 0.4f, u);
            g.alpha = k;
            ((RectTransform)g.transform).anchoredPosition = home + new Vector2(0f, slide * (1f - k));
        }

        private static float Ease(float a, float b, float t) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t)); }
        // 조금 넘쳤다가 제자리로
        private static float Over(float a) { return 1f + 2.7f * Mathf.Pow(a - 1f, 3f) + 1.7f * Mathf.Pow(a - 1f, 2f); }
        private static Color Fade(Color c, float alpha) { c.a = alpha; return c; }
        private static Color Clear(Color c) { return Fade(c, 0f); }

        // ---------- 누르기 ----------

        private void Skip() { if (now != null && time < Burst) time = Burst; }

        private void Close()
        {
            if (now == null) return;
            if (time < Burst) { Skip(); return; }
            root.SetActive(false);
            now = null;
        }

        private void PlantNow()
        {
            if (now == null) return;
            PlantData p = now.plant;
            Close();
            List<GardenPlots.Plot> empty = plants.EmptyPlots();
            if (empty.Count > 0 && plants.TryPlant(empty[0], p)) messages.Toast(p.displayName + " 씨앗을 심었어요.\n다 자라면 어떤 모습일까요?");
            else messages.Toast("지금은 빈 밭이 없어요.\n씨앗은 잘 넣어 두었으니 빈 밭을 눌러 심어 보세요.");
        }

        // ---------- 화면 만들기 ----------

        private Image Pic(string name, Transform parent, Sprite sprite, bool keep = true)
        {
            Image i = NewRect(name, parent).gameObject.AddComponent<Image>();
            i.sprite = sprite;
            i.preserveAspect = keep;
            i.raycastTarget = false;
            return i;
        }

        private void Bits(List<Bit> list, string name, int count, Sprite sprite)
        {
            for (int i = 0; i < count; i++)
            {
                Image img = Pic(name, stage, sprite);
                list.Add(new Bit { image = img, rect = img.rectTransform });
            }
        }

        private CanvasGroup Group(string name, Vector2 size)
        {
            RectTransform r = NewRect(name, stage);
            r.sizeDelta = size;
            CanvasGroup g = r.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            return g;
        }

        protected override void Build(RectTransform canvas)
        {
            canvasRect = canvas;
            RectTransform all = NewRect("Found", canvas);
            Fill(all);
            root = all.gameObject;
            dim = all.gameObject.AddComponent<Image>();
            Button skip = all.gameObject.AddComponent<Button>();
            skip.transition = Selectable.Transition.None;
            skip.onClick.AddListener(Skip);

            holder = NewRect("Safe", all);
            KeepSafe(holder);
            stage = NewRect("Stage", holder);
            stage.anchoredPosition = new Vector2(0f, StageLift);

            middle = Pic("Middle", stage, glow, false);
            middle.rectTransform.sizeDelta = new Vector2(1900f, 2700f);
            rayB = Pic("RayB", stage, rays);
            rayA = Pic("RayA", stage, rays);
            halo = Pic("Halo", stage, glow);
            for (int i = 0; i < rings.Length; i++) rings[i] = Pic("Ring", stage, ring);
            Bits(falls, "Petal", FallCount, null);
            Bits(pops, "Pop", PopCount, null);
            Bits(wreath, "Flower", WreathCount, null);
            orb = Pic("Orb", stage, glow);
            seed = Pic("Seed", stage, null);
            packet = Pic("Packet", stage, null);
            Bits(stars, "Star", StarCount, star);

            System.Random r = new System.Random(5);
            System.Func<float, float, float> any = (a, b) => a + (b - a) * (float)r.NextDouble();
            foreach (Bit b in falls)
            {
                b.x = any(-1f, 1f); b.y = any(0f, 1f); b.speed = any(180f, 360f); b.sway = any(24f, 68f); b.phase = any(0f, 6.28f); b.spin = any(-60f, 60f); b.size = any(0.6f, 1.15f);
                b.rect.localScale = Vector3.one * b.size;
            }
            foreach (Bit b in pops)
            {
                b.phase = any(0f, 6.28f); b.speed = any(210f, 700f); b.spin = any(-260f, 260f); b.size = any(0.8f, 1.35f);
                b.rect.localScale = Vector3.one * b.size;
            }
            float[] sizes = { 60f, 90f, 130f, 180f };
            foreach (Bit b in stars)
            {
                float d = any(0f, 6.28f), far = any(220f, 600f);
                b.phase = any(0f, 2.2f); b.speed = any(1.4f, 2.4f);
                Put(b.rect, new Vector2(Mathf.Cos(d) * far, Mathf.Sin(d) * far * 1.05f), sizes[r.Next(sizes.Length)], 0f);
            }

            title = Group("Title", new Vector2(1000f, 130f));
            Text t = MakeText("Text", title.transform, 82, TextAnchor.MiddleCenter);
            t.text = "특별한 씨앗을 찾았어요!";
            t.color = new Color(1f, 0.957f, 0.784f);
            Fill(t.rectTransform);
            FitText(t, 40);
            titleEdge = t.gameObject.AddComponent<Outline>();
            titleEdge.effectDistance = new Vector2(4f, -4f);

            plate = Group("Plate", new Vector2(700f, 250f));
            SetSliced(plate.gameObject.AddComponent<Image>(), panelSprite, 2.3f);
            nameText = MakeText("Name", plate.transform, 60, TextAnchor.MiddleCenter);
            TopRow(nameText.rectTransform, 48f, 84f, 60f);
            FitText(nameText, 34);
            sayText = MakeText("Say", plate.transform, 35, TextAnchor.MiddleCenter);
            sayText.color = TextSoft;
            TopRow(sayText.rectTransform, 134f, 56f, 56f);
            FitText(sayText, 24);

            buttons = Group("Buttons", new Vector2(860f, 132f));
            Button ok = MakeButton("Ok", buttons.transform, "고마워요", disabledSprite, null, new Vector2(400f, 132f));
            Anchor(ok.GetComponent<RectTransform>(), new Vector2(0f, 0.5f), Vector2.zero);
            ok.onClick.AddListener(Close);
            Button plant = MakeButton("Plant", buttons.transform, "바로 심기", buttonSprite, null, new Vector2(440f, 132f));
            Anchor(plant.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), Vector2.zero);
            plant.onClick.AddListener(PlantNow);

            flash = Pic("Flash", all, null, false);
            Fill(flash.rectTransform);
            flash.color = Color.clear;
            root.SetActive(false);
            TrackWindow(root, Close);
        }
    }
}
