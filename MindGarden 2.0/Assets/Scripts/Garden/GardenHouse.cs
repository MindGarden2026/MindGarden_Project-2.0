using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 정원에 서 있는 "우리 집"
    //  - 3x3칸을 차지하고, 문 앞 두 칸은 드나들 수 있게 비워 둬요. 그 자리에는 밭과 나무를 놓을 수 없어요.
    //  - [정원 가꾸기]에서 집을 눌러 다른 자리로 옮길 수 있어요. 없앨 수는 없어요.
    //  - 저장된 밭이나 나무와 겹치면, 겹치지 않는 가장 가까운 빈 땅에 서요.
    //  - 내 캐릭터나 몽이가 집 뒤로 가면 집이 비쳐 보여요.
    // 모델 바꾸기: View 아래의 모델을 바꾸세요. 문은 앞쪽(-Z)이에요.
    public class GardenHouse : MonoBehaviour
    {
        [SerializeField] private GardenPlots plots;
        [SerializeField] private Transform player;
        [SerializeField] private Transform companion;
        [SerializeField] private Camera cam;
        [SerializeField] private Transform view;
        [Tooltip("처음 서는 자리 (집 가운데 칸)")]
        [SerializeField] private Vector2Int firstCell = new Vector2Int(0, 4);
        [Tooltip("뒤에 누가 있을 때 얼마나 보일지 (1 = 그대로)")]
        [Range(0.1f, 1f)] [SerializeField] private float behindAlpha = 0.4f;

        private const float BodyX = 1.36f, BodyZ = 1.26f;       // 벽까지의 반너비 (미터)
        private const float DoorX = -0.56f, MongiDoorX = 0.6f;  // 문의 자리 (집 가운데 기준)

        private Material[] materials = new Material[0];
        private float alpha = 1f;

        /// <summary>집 가운데 칸</summary>
        public Vector2Int Cell { get; private set; }
        /// <summary>집을 세울 자리를 찾았는지 (빈 땅이 전혀 없으면 false)</summary>
        public bool Placed { get; private set; }
        /// <summary>정원 가꾸기 중에는 뒤쪽 칸이 보이게 늘 비쳐 보여요</summary>
        public bool SeeThrough { get; set; }
        public event Action Changed;

        public Vector3 Center { get { return GardenPlots.CellCenter(Cell); } }
        /// <summary>문 앞에 서는 자리 / 문이 있는 자리</summary>
        public Vector3 DoorStand { get { return DoorStandAt(Center); } }
        public static Vector3 DoorStandAt(Vector3 center) { return center + new Vector3(DoorX, 0f, -1.85f); }
        /// <summary>집 모습 (친구 정원의 집도 같은 모델로 세워요)</summary>
        public GameObject View { get { return view.gameObject; } }
        public Vector3 DoorPoint { get { return Center + new Vector3(DoorX, 0f, -1.2f); } }
        public Vector3 MongiStand { get { return Center + new Vector3(MongiDoorX, 0f, -1.7f); } }
        /// <summary>이름표가 뜨는 자리</summary>
        public Vector3 SignPoint { get { return Center + new Vector3(0f, 2.62f, -1.4f); } }

        private void Awake()
        {
            Placed = Find();
            view.gameObject.SetActive(Placed);
            view.position = Center;
            plots.HouseAt = Occupies;

            List<Material> list = new List<Material>();
            foreach (Renderer r in view.GetComponentsInChildren<Renderer>()) list.AddRange(r.materials);
            materials = list.ToArray();
        }

        private void Start()
        {
            if (Placed) SetGrass(true);
            Raise();
        }

        private void OnDestroy()
        {
            foreach (Material m in materials) if (m != null) Destroy(m);
        }

        // ---------- 자리 ----------

        private static IEnumerable<Vector2Int> CellsOf(Vector2Int c)
        {
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++) yield return new Vector2Int(c.x + x, c.y + z);
            yield return new Vector2Int(c.x - 1, c.y - 2);      // 문 앞
            yield return new Vector2Int(c.x, c.y - 2);
        }

        // 저장된 자리가 비어 있으면 그대로, 아니면 처음 자리에서 가장 가까운 빈 땅
        private bool Find()
        {
            ProgressData d = ProgressStore.Data;
            HashSet<Vector2Int> used = new HashSet<Vector2Int>();
            foreach (PlotCellSave s in d.plotCells) if (s != null) used.Add(new Vector2Int(s.gx, s.gy));
            foreach (TreeSave s in d.trees) if (s != null) used.Add(new Vector2Int(s.gx, s.gy));
            if (d.hasMemoryCell)
            {
                used.Add(new Vector2Int(d.memoryGx, d.memoryGy));
                if (!d.memoryNarrow) used.Add(new Vector2Int(d.memoryGx + 1, d.memoryGy));
            }

            Vector2Int want = d.hasHouseCell ? new Vector2Int(d.houseGx, d.houseGy) : firstCell;
            int best = int.MaxValue;
            for (int x = -GardenPlots.HalfCells; x < GardenPlots.HalfCells; x++)
                for (int z = -GardenPlots.HalfCells; z < GardenPlots.HalfCells; z++)
                {
                    Vector2Int c = new Vector2Int(x, z);
                    int far = (c - want).sqrMagnitude;
                    if (far >= best) continue;
                    bool free = true;
                    foreach (Vector2Int k in CellsOf(c)) if (used.Contains(k) || !plots.IsOpenLand(k)) { free = false; break; }
                    if (!free) continue;
                    best = far;
                    Cell = c;
                }
            if (best == int.MaxValue) Debug.LogWarning("[마음 정원] 집을 세울 빈 땅이 없어요. 밭을 조금 거두면 다음에 켤 때 다시 나타나요.");
            return best < int.MaxValue;
        }

        public bool Occupies(Vector2Int cell)
        {
            if (!Placed) return false;
            foreach (Vector2Int c in CellsOf(Cell)) if (c == cell) return true;
            return false;
        }

        /// <summary>집 문 앞 칸인지 (돌길은 여기까지 놓을 수 있어요)</summary>
        public bool IsDoorCell(Vector2Int cell)
        {
            return Placed && cell.y == Cell.y - 2 && (cell.x == Cell.x - 1 || cell.x == Cell.x);
        }

        /// <summary>이 칸을 가운데로 집을 옮길 수 있는지</summary>
        public bool CanMoveTo(Vector2Int center)
        {
            if (!Placed) return false;
            foreach (Vector2Int c in CellsOf(center))
            {
                if (!plots.IsEmptyGround(c)) return false;
                ShopItem item = plots.FurnitureAt != null ? plots.FurnitureAt(c) : null;
                bool door = c.y == center.y - 2;
                if (item != null && !(door && item.walkable)) return false;     // 문 앞의 돌길은 괜찮아요
            }
            return true;
        }

        public bool TryMove(Vector2Int center)
        {
            if (center == Cell || !CanMoveTo(center)) return false;
            SetGrass(false);
            Cell = center;
            view.position = Center;
            SetGrass(true);
            ProgressData d = ProgressStore.Data;
            d.houseGx = center.x;
            d.houseGy = center.y;
            d.hasHouseCell = true;
            ProgressStore.Save();
            StartCoroutine(Pop());
            Raise();
            return true;
        }

        private void SetGrass(bool cut)
        {
            foreach (Rect r in GrassAreas(Center)) if (cut) GrassMask.AddArea(r); else GrassMask.RemoveArea(r);
        }

        /// <summary>집 가운데가 c일 때 풀을 비우는 자리</summary>
        public static Rect[] GrassAreas(Vector3 c)
        {
            return new[]
            {
                new Rect(c.x - 1.40f, c.z - 1.30f, 2.80f, 2.60f),
                new Rect(c.x + DoorX - 0.40f, c.z - 2.00f, 0.80f, 0.75f),
                new Rect(c.x + MongiDoorX - 0.20f, c.z - 1.55f, 0.40f, 0.30f),
            };
        }

        private IEnumerator Pop()
        {
            const float time = 0.35f;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                float k = e / time, s = Mathf.Lerp(0.88f, 1f, k) + Mathf.Sin(k * 3.14159f) * 0.05f;
                view.localScale = new Vector3(s, s, s);
                yield return null;
            }
            view.localScale = Vector3.one;
        }

        private void Raise()
        {
            if (Changed != null) Changed();
        }

        // ---------- 길과 누르기 ----------

        /// <summary>이 자리가 벽 안쪽인지 (margin: 몸 반지름)</summary>
        public bool Blocks(Vector3 p, float margin)
        {
            return Placed && BlocksAt(Center, p, margin);
        }

        public static bool BlocksAt(Vector3 c, Vector3 p, float margin)
        {
            return Mathf.Abs(p.x - c.x) < BodyX + margin && Mathf.Abs(p.z - c.z) < BodyZ + margin;
        }

        /// <summary>화면에서 집을 눌렀는지 (벽과 지붕을 층층이 쌓은 상자로 봐요)</summary>
        public bool Hit(Ray ray, out float distance)
        {
            distance = float.MaxValue;
            return Placed && HitAt(Center, ray, out distance);
        }

        public static bool HitAt(Vector3 c, Ray ray, out float distance)
        {
            distance = float.MaxValue;
            float d;
            if (Layer(c, 0.00f, 1.05f, 1.35f, 1.25f).IntersectRay(ray, out d)) distance = d;
            if (Layer(c, 1.05f, 1.60f, 1.40f, 1.50f).IntersectRay(ray, out d) && d < distance) distance = d;
            if (Layer(c, 1.60f, 2.05f, 0.95f, 1.50f).IntersectRay(ray, out d) && d < distance) distance = d;
            if (Layer(c, 2.05f, 2.50f, 0.45f, 1.50f).IntersectRay(ray, out d) && d < distance) distance = d;
            return distance < float.MaxValue;
        }

        private static Bounds Layer(Vector3 c, float y0, float y1, float halfX, float halfZ)
        {
            return new Bounds(new Vector3(c.x, (y0 + y1) * 0.5f, c.z), new Vector3(halfX * 2f, y1 - y0, halfZ * 2f));
        }

        // ---------- 비쳐 보이기 ----------

        private void LateUpdate()
        {
            if (!Placed) return;
            float want = SeeThrough ? 0.55f : IsHiding(player) || IsHiding(companion) ? behindAlpha : 1f;
            if (Mathf.Approximately(alpha, want)) return;
            alpha = Mathf.MoveTowards(alpha, want, Time.deltaTime * 2.5f);
            foreach (Material m in materials) RenderWeight.Fade(m, alpha);
        }

        private bool IsHiding(Transform who)
        {
            if (who == null || cam == null) return false;
            Vector3 from = cam.transform.position, to = who.position + Vector3.up * 0.4f - from;
            float d;
            return Hit(new Ray(from, to), out d) && d < to.magnitude - 0.1f;
        }
    }
}
