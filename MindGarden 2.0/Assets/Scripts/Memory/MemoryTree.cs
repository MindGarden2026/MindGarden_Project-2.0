using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 추억 나무: 정원에 서 있는 한 그루. 일기를 쓴 날마다 잎이 하나씩 돋고, 옆의 표지판에 지금 이름이 적혀요.
    //  - 글이 있는 일기나 꾸민 쪽이 있는 날이 잎이 돼요. 안 쓴 날은 표시하지 않고, 쉬어도 잎은 떨어지지 않아요.
    //  - 한번 자라면 작아지지 않아요. 기록을 모두 지웠을 때만 새싹으로 돌아가요.
    //  - 쓴 날수와 자란 정도는 이 휴대폰에만 적어요 (PlayerPrefs). 정원 저장 파일에는 서 있는 칸만 적혀서 서버로 가지 않아요.
    //  - 1m 칸 두 개(나무, 표지판)를 차지해요. [정원 가꾸기]에서 옮길 수 있고, 없앨 수는 없어요.
    //  - 나무나 표지판을 누르면 MemoryTreeUI가 열려요. 모양 계산은 MemoryTreeShape에 있어요.
    public class MemoryTree : MonoBehaviour
    {
        [SerializeField] private TextAsset skeleton;
        [SerializeField] private Material material;
        [SerializeField] private GameObject signPrefab;
        [SerializeField] private Font font;
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenHouse house;
        [SerializeField] private GardenTrees trees;
        [SerializeField] private HomeController home;
        [SerializeField] private Transform player;
        [SerializeField] private GardenFx fx;
        [SerializeField] private SeedPickerUI messages;

        private const string BestKey = "memory_tree_days", StageKey = "memory_tree_stage";
        private static readonly Vector2Int SignCell = new Vector2Int(1, 0);

        private MemoryTreeShape shape;
        private Mesh mesh, glowMesh;
        private Transform root, body, sign;
        private GameObject glow;
        private Text signName, signDay;
        private readonly List<DateTime> days = new List<DateTime>();
        private List<Vector3> centers = new List<Vector3>();
        private bool dirty, wide = true, built;
        private Rect[] cut = new Rect[0];
        private float searchAt;
        private int size;               // 지금 모양이 나타내는 날수

        /// <summary>자리를 옮기거나 자랐을 때 (길을 다시 찾게)</summary>
        public event Action Changed;

        /// <summary>나무가 서 있는 칸 (표지판은 오른쪽 칸)</summary>
        public Vector2Int Cell { get; private set; }
        public bool Placed { get; private set; }
        /// <summary>나무를 들여다보는 중인지 (이때는 모양을 바꾸지 않아요)</summary>
        public bool Watching { get; set; }

        /// <summary>잎이 된 날들 (이른 것이 앞)</summary>
        public IList<DateTime> Days { get { return days; } }
        /// <summary>화면에 달린 잎의 수. 마지막 잎이 마지막 날이에요</summary>
        public int LeafCount { get { return centers.Count; } }
        public float Grown { get; private set; }
        public Vector3 Foot { get { return GardenPlots.CellCenter(Cell); } }
        public Bounds Body { get { Bounds b = mesh.bounds; b.center += Foot; return b; } }
        public Vector3 SignPoint { get { return sign.position + Vector3.up * (0.43f * sign.localScale.y); } }
        public float SignScale { get { return sign.localScale.y; } }

        private void Awake()
        {
            shape = new MemoryTreeShape(skeleton.bytes);
            mesh = new Mesh { name = "MemoryTree" };
            glowMesh = new Mesh { name = "MemoryLeaf" };
            root = new GameObject("View").transform;
            root.SetParent(transform, false);
            body = Part("Tree", mesh, root).transform;
            glow = Part("Glow", glowMesh, body);
            glow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glow.SetActive(false);
            BuildSign();

            ProgressData d = ProgressStore.Data;
            if (d.hasMemoryCell)
            {
                Cell = new Vector2Int(d.memoryGx, d.memoryGy);
                wide = !d.memoryNarrow;
                Placed = true;
            }
            plots.MemoryAt = Occupies;
            root.gameObject.SetActive(false);
        }

        private GameObject Part(string name, Mesh m, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private void OnEnable()
        {
            EmotionRecords.Changed += Later;
            DiaryStore.Changed += Later;
            AppLock.Changed += WriteSign;
            VisitController.Changed += OnVisit;
        }

        private void OnDisable()
        {
            EmotionRecords.Changed -= Later;
            DiaryStore.Changed -= Later;
            AppLock.Changed -= WriteSign;
            VisitController.Changed -= OnVisit;
        }

        private void OnDestroy()
        {
            Destroy(mesh);
            Destroy(glowMesh);
        }

        private IEnumerator Start()
        {
            yield return null;          // 밭과 나무, 집이 모두 제자리를 찾은 다음에
            Count();
            PlayerPrefs.SetInt(StageKey, MemoryTreeShape.StageOf(Best));        // 처음 만날 때는 지금까지 쓴 만큼 이미 자라 있어요
            Draw(Best);
            if (!Placed) Placed = Find();
            Stand();
            built = true;
        }

        private void Later() { dirty = true; }
        private void OnVisit() { root.gameObject.SetActive(Placed && !VisitController.Active); }

        /// <summary>내 정원에 나와 있는지</summary>
        public bool InGarden { get { return !home.Inside && !home.IsMoving && !MeadowController.Active && !VisitController.Active; } }

        private bool Calm
        {
            get
            {
                return !Watching && !TitleUI.Showing && !TutorialState.Running && !GardenUIBase.AnyWindowOpen && InGarden;
            }
        }

        private void Update()
        {
            if (!built) return;
            if (!Placed && Time.unscaledTime > searchAt)
            {
                searchAt = Time.unscaledTime + 5f;      // 빈 땅이 생기면 그때 서요
                if (!VisitController.Active && Find()) { Placed = true; Stand(); }
            }
            if (dirty && Calm) Grow();
        }

        // ---------- 잎과 자라기 ----------

        /// <summary>한 번이라도 가장 많았던 날수. 일기를 지워도 나무는 작아지지 않아요</summary>
        private static int Best
        {
            get { return PlayerPrefs.GetInt(BestKey, 0); }
            set { PlayerPrefs.SetInt(BestKey, value); }
        }

        private void Count()
        {
            dirty = false;
            if (!DiaryStore.Ready) return;          // 기록을 아직 열 수 없으면 그대로 둬요
            HashSet<DateTime> set = new HashSet<DateTime>();
            foreach (EmotionEntry e in EmotionRecords.Store.Entries)
                if (e.Emotion == EmotionType.Note || !string.IsNullOrEmpty(e.memo)) set.Add(e.LocalTime.Date);
            foreach (DiaryPage p in DiaryStore.All.pages)
            {
                DateTime d;
                if (DiaryPage.TryDay(p.day, out d)) set.Add(d.Date);
            }
            days.Clear();
            days.AddRange(set);
            days.Sort();
            if (days.Count == 0) Best = 0;
            else if (days.Count > Best) Best = days.Count;
        }

        private void Draw(int grownDays)
        {
            size = grownDays;
            Grown = MemoryTreeShape.Growth(size);
            centers = shape.Draw(mesh, days, Grown);
            WriteSign();
        }

        private void Grow()
        {
            int before = days.Count, stage = PlayerPrefs.GetInt(StageKey, 0);
            float was = Grown, high = mesh.bounds.max.y;
            Count();
            Draw(Best);
            int now = MemoryTreeShape.StageOf(Best);
            PlayerPrefs.SetInt(StageKey, now);
            if (Changed != null && !Mathf.Approximately(was, Grown)) Changed();
            if (!Placed || days.Count <= before) return;

            if (now > stage)
            {
                StartCoroutine(Rise(Mathf.Clamp(high / Mathf.Max(0.05f, mesh.bounds.max.y), 0.6f, 0.96f)));
                messages.Toast("추억 나무가 한 뼘 자랐어요.");
                AudioManager.Play(SfxId.Success);
                Bounds b = Body;
                for (int i = 0; i < 6; i++)
                    fx.Sparkle(b.center + Vector3.Scale(UnityEngine.Random.insideUnitSphere, b.extents * 0.8f), 8, new Color(1f, 0.90f, 0.50f, 1f));
                fx.Sparkle(SignPoint, 10, new Color(1f, 0.90f, 0.50f, 1f));
            }
            else if (centers.Count > 0)
            {
                fx.Sparkle(Foot + centers[centers.Count - 1], 14, new Color(0.86f, 1f, 0.55f, 1f));
                if (before == 0) messages.Toast("추억 나무에 첫 잎이 돋았어요.");
            }
        }

#if UNITY_EDITOR
        /// <summary>자란 모습 미리 보기 (시험용). 저장하지 않아요. 0보다 작으면 내 일기대로 되돌려요</summary>
        public void Preview(int count)
        {
            if (Watching) return;
            if (count < 0) { Count(); Draw(Best); }
            else
            {
                days.Clear();
                for (int i = count - 1; i >= 0; i--) days.Add(DateTime.Now.Date.AddDays(-i));
                Draw(count);
                StartCoroutine(Rise(0.8f));
            }
            if (Changed != null) Changed();
        }
#endif

        // 작았던 키에서 지금 키로 쑥 자라요
        private IEnumerator Rise(float from)
        {
            if (Accessibility.ReduceMotion) yield break;
            const float time = 1.1f;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float k = t / time, s = Mathf.Lerp(from, 1f, 1f - Mathf.Pow(1f - k, 3f)) + Mathf.Sin(k * Mathf.PI) * 0.04f;
                body.localScale = new Vector3(s, s, s);
                yield return null;
            }
            body.localScale = Vector3.one;
        }

        // ---------- 표지판 ----------

        private void BuildSign()
        {
            sign = new GameObject("Sign").transform;
            sign.SetParent(root, false);
            sign.localRotation = Quaternion.Euler(0f, 10f, 0f);
            Instantiate(signPrefab, sign, false);

            GameObject paper = new GameObject("Paper", typeof(Canvas));
            paper.transform.SetParent(sign, false);
            paper.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            RectTransform r = paper.GetComponent<RectTransform>();
            r.sizeDelta = new Vector2(480f, 210f);
            r.localPosition = new Vector3(0f, 0.43f, -0.041f);
            r.localScale = Vector3.one * 0.001f;
            signName = SignLine(r, 136, 38f, 134f);
            signDay = SignLine(r, 58, -66f, 66f);
        }

        private Text SignLine(RectTransform paper, int size, float y, float height)
        {
            Text t = new GameObject("Line", typeof(RectTransform)).AddComponent<Text>();
            t.transform.SetParent(paper, false);
            t.rectTransform.sizeDelta = new Vector2(470f, height);
            t.rectTransform.anchoredPosition = new Vector2(0f, y);
            t.font = font;
            t.fontSize = t.resizeTextMaxSize = size;
            t.resizeTextMinSize = size / 3;
            t.resizeTextForBestFit = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(0.20f, 0.11f, 0.06f);
            t.raycastTarget = false;
            return t;
        }

        private void WriteSign()
        {
            signName.text = MemoryTreeShape.StageNames[MemoryTreeShape.StageOf(size)];
            if (AppLock.On) signDay.text = "추억 나무";          // 일기를 잠갔으면 날짜를 적지 않아요
            else if (days.Count == 0) signDay.text = size == 0 ? "첫 일기를 기다려요" : "추억 나무";
            else signDay.text = "첫 잎 " + days[0].Year + "년 " + days[0].Month + "월 " + days[0].Day + "일";
        }

        // ---------- 자리 ----------

        public bool Occupies(Vector2Int c) { return Placed && (c == Cell || (wide && c == Cell + SignCell)); }

        // 처음 서는 자리: 집 오른쪽 앞에서 가장 가까운 빈 땅 두 칸. 두 칸이 없으면 한 칸에 표지판까지 모여 서요
        private bool Find()
        {
            Vector2Int want = house.Cell + new Vector2Int(3, -3), me = GardenPlots.CellOf(player.position);
            for (int pass = 0; pass < 2; pass++)
            {
                int best = int.MaxValue;
                for (int x = -GardenPlots.HalfCells; x < GardenPlots.HalfCells; x++)
                    for (int z = -GardenPlots.HalfCells; z < GardenPlots.HalfCells; z++)
                    {
                        Vector2Int c = new Vector2Int(x, z);
                        int far = (c - want).sqrMagnitude;
                        if (far >= best || (c - me).sqrMagnitude <= 1 || (c + SignCell - me).sqrMagnitude == 0) continue;
                        if (!plots.CanPlace(c) || (pass == 0 && !plots.CanPlace(c + SignCell))) continue;
                        best = far;
                        Cell = c;
                    }
                if (best == int.MaxValue) continue;
                wide = pass == 0;
                Save();
                return true;
            }
            return false;
        }

        private void Save()
        {
            ProgressData d = ProgressStore.Data;
            d.memoryGx = Cell.x;
            d.memoryGy = Cell.y;
            d.memoryNarrow = !wide;
            d.hasMemoryCell = true;
            ProgressStore.Save();
        }

        private void Stand()
        {
            foreach (Rect r in cut) GrassMask.RemoveArea(r);
            cut = new Rect[0];
            root.gameObject.SetActive(Placed && !VisitController.Active);
            if (!Placed) return;
            root.position = Foot;
            sign.localPosition = wide ? new Vector3(0.92f, 0f, -0.18f) : new Vector3(0.24f, 0f, -0.38f);
            sign.localScale = Vector3.one * (wide ? 1f : 0.72f);
            Vector3 s = sign.position;
            cut = new[] { new Rect(Foot.x - 0.2f, Foot.z - 0.2f, 0.4f, 0.4f), new Rect(s.x - 0.16f, s.z - 0.20f, 0.32f, 0.30f) };
            foreach (Rect r in cut) GrassMask.AddArea(r);
            if (Changed != null) Changed();
        }

        /// <summary>이 칸으로 옮길 수 있는지 (오른쪽 칸에는 표지판이 서요)</summary>
        public bool CanMoveTo(Vector2Int c)
        {
            return Placed && (Occupies(c) || plots.CanPlace(c)) && (Occupies(c + SignCell) || plots.CanPlace(c + SignCell));
        }

        public bool TryMove(Vector2Int c)
        {
            if ((c == Cell && wide) || !CanMoveTo(c)) return false;
            Cell = c;
            wide = true;
            Save();
            Stand();
            StartCoroutine(Rise(0.8f));
            AudioManager.Play(SfxId.TreePlant);
            return true;
        }

        /// <summary>이 자리가 밑동이나 표지판에 막혔는지 (margin: 몸 반지름)</summary>
        public bool Blocks(Vector3 p, float margin)
        {
            if (!Placed) return false;
            Vector3 a = p - Foot, b = p - sign.position;
            float r = 0.06f + 0.10f * Grown + margin, half = 0.26f * sign.localScale.x + margin;
            return a.x * a.x + a.z * a.z < r * r || (Mathf.Abs(b.x) < half && Mathf.Abs(b.z) < 0.05f + margin);
        }

        // ---------- 누르기 ----------

        /// <summary>나무나 표지판을 눌렀는지</summary>
        public bool Hit(Ray ray, out float distance)
        {
            distance = float.MaxValue;
            if (!Placed || !root.gameObject.activeSelf) return false;
            float d;
            Bounds all = Body;
            // 밑동과, 손가락 아래에 정말 잎이 있는 곳만 눌려요. 잎 사이로 보이는 밭이나 친구는 그대로 누를 수 있어요
            Bounds trunk = new Bounds();
            trunk.SetMinMax(Foot - new Vector3(0.2f, 0f, 0.2f), Foot + new Vector3(0.2f, Mathf.Max(0.35f, all.size.y * 0.5f), 0.2f));
            if (trunk.IntersectRay(ray, out d)) distance = d;
            all.Expand(0.1f);
            if (all.IntersectRay(ray, out d))
                foreach (Vector3 c in centers)
                {
                    Vector3 to = Foot + c - ray.origin;
                    float ahead = Vector3.Dot(to, ray.direction);
                    if (ahead > 0f && ahead < distance && (to - ray.direction * ahead).sqrMagnitude < 0.12f * 0.12f) distance = ahead;
                }
            float s = sign.localScale.x;
            if (new Bounds(sign.position + Vector3.up * 0.32f * s, new Vector3(0.66f, 0.66f, 0.24f) * s).IntersectRay(ray, out d) && d < distance) distance = d;
            return distance < float.MaxValue;
        }

        // ---------- 잎 고르기 (MemoryTreeUI) ----------

        /// <summary>잎 번호가 가리키는 날</summary>
        public DateTime DayOfLeaf(int leaf) { return days[days.Count - centers.Count + leaf]; }

        /// <summary>그날의 잎 번호. 너무 오래되어 잎으로 달리지 않았으면 -1</summary>
        public int LeafOf(int day) { return Mathf.Max(-1, day - (days.Count - centers.Count)); }

        public Vector3 LeafPoint(int leaf) { return Foot + centers[leaf]; }

        /// <summary>이 잎을 밝게 비춰요. -1이면 꺼요</summary>
        public void Light(int leaf)
        {
            glow.SetActive(leaf >= 0);
            if (leaf < 0) return;
            shape.DrawGlow(glowMesh, DayOfLeaf(leaf), centers[leaf], Grown);
            fx.Sparkle(LeafPoint(leaf), 10, new Color(1f, 0.95f, 0.65f, 1f));
        }

        /// <summary>나무를 비출 때 가리는 것이 없는 쪽. 표지판이 읽히는 앞쪽이 먼저예요</summary>
        public float OpenSide(Vector3 look, float pitch, float distance)
        {
            foreach (float yaw in new[] { 0f, 22f, -22f, 44f, -44f, 70f, -70f, 100f, -100f, 140f, -140f, 180f })
            {
                Vector3 at = look - Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward * distance, to = look - at;
                Ray ray = new Ray(at, to);
                float d;
                if (house.Hit(ray, out d) && d < distance) continue;
                if (house.Placed && GardenHouse.BlocksAt(house.Center, at, 0.5f)) continue;
                bool blocked = false;
                foreach (GardenTrees.Tree t in trees.All)
                {
                    Vector3 c = GardenPlots.CellCenter(t.Cell) - at;
                    Vector3 flat = new Vector3(to.x, 0f, to.z).normalized;
                    c.y = 0f;
                    float ahead = Vector3.Dot(c, flat);
                    if (ahead > 0f && ahead < distance - 0.6f && (c - flat * ahead).magnitude < 0.75f) { blocked = true; break; }
                }
                if (!blocked) return yaw;
            }
            return 0f;
        }
    }
}
