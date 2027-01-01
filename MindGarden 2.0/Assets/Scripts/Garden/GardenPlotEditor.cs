using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MindGarden
{
    // [정원 가꾸기] 화면: 위에서 내려다보며 밭을 놓고, 옮기고, 거둬요.
    //  - 밝은 칸을 톡 누르면 밭이 놓여요.
    //  - 놓인 밭을 톡 누르면 골라지고, 다른 밝은 칸을 누르면 그리로 옮겨요.
    //  - 옮겨 심은 나무와 밭에서 자라는 묘목도 옮기거나 없앨 수 있어요.
    //  - 집을 누르면 골라지고, 밝은 칸을 누르면 그 칸을 가운데로 옮겨요. 추억 나무도 같아요.
    //  - 다 자란 묘목을 정원으로 옮겨 심을 때도 이 화면을 써요 (BeginTransplant).
    //  - 한 손가락으로 끌면 화면이 움직이고, 두 손가락으로 확대·축소해요.
    //  - 가꾸는 동안 풀은 납작하게 눕고, 내 캐릭터는 움직이지 않아요.
    public class GardenPlotEditor : MonoBehaviour
    {
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private GardenTrees trees;
        [SerializeField] private GardenHouse house;
        [SerializeField] private MemoryTree memory;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [Tooltip("놓을 수 있는 칸을 칠하는 머티리얼 (MindGarden/CellOverlay)")]
        [SerializeField] private Material overlayMaterial;
        [SerializeField] private Color freeColor = new Color(1f, 0.99f, 0.86f, 0.5f);
        [SerializeField] private Color selectedColor = new Color(1f, 0.83f, 0.36f, 0.85f);

        /// <summary>한 가지만 고칠 수 있게 할 때 (튜토리얼)</summary>
        public enum Part { All, Plots, House }
        public Part Only
        {
            get { return only; }
            set
            {
                only = value;
                ClearSelection();
                if (IsActive) Refresh();
            }
        }
        private Part only;

        public bool IsActive { get; private set; }
        /// <summary>정원 가구를 놓는 중인지 (GardenDecorEditor가 알려 줘요)</summary>
        public bool Decorating { get; private set; }
        /// <summary>밭이든 가구든 정원을 가꾸는 중인지</summary>
        public bool IsBusy { get { return IsActive || Decorating; } }
        public GardenPlots.Plot Selected { get; private set; }
        public GardenTrees.Tree SelectedTree { get; private set; }
        /// <summary>집을 골랐는지</summary>
        public bool HouseSelected { get; private set; }
        /// <summary>추억 나무를 골랐는지</summary>
        public bool MemorySelected { get; private set; }
        /// <summary>옮겨 심는 중인 나무가 자라던 밭. 아니면 null.</summary>
        public GardenPlots.Plot Transplanting { get; private set; }
        /// <summary>옮겨 심기를 마쳤을 때 (받은 햇살·씨앗, 심은 자리)</summary>
        public event Action<GardenPlants.HarvestResult, Vector3> Transplanted;
        public GardenPlots Plots { get { return plots; } }

        /// <summary>안내 문구나 버튼을 다시 그려야 할 때</summary>
        public event Action StateChanged;

        private static readonly int FlattenId = Shader.PropertyToID("_MG_GrassFlatten");
        private float flatten;
        private Mesh mesh;
        private GameObject overlay;
        private bool pressing, dragging, ignorePress;
        private Vector2 pressPos, lastPos;

        private void OnEnable()
        {
            if (plots != null) plots.Changed += Refresh;
            Shader.SetGlobalFloat(FlattenId, 0f);
        }

        private void OnDisable()
        {
            if (plots != null) plots.Changed -= Refresh;
            Shader.SetGlobalFloat(FlattenId, 0f);
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        public void Enter()
        {
            if (IsActive) return;
            IsActive = true;
            ClearSelection();
            pressing = false;
            ignorePress = true;     // 버튼을 누른 손가락이 떨어질 때까지 기다려요
            if (mover != null) mover.InputLocked = true;
            if (house != null) house.SeeThrough = true;     // 집 뒤쪽 칸도 보이게
            if (rig != null) rig.BeginOverview();
            Refresh();
        }

        /// <summary>정원 가구를 놓는 동안 풀을 눕히고 집을 비쳐 보이게 해요</summary>
        public void SetDecorating(bool on)
        {
            Decorating = on;
            if (house != null) house.SeeThrough = on;
            Refresh();
        }

        /// <summary>다 자란 나무를 심을 칸 고르기</summary>
        public void BeginTransplant(GardenPlots.Plot from)
        {
            if (!plants.IsGrownTree(from)) return;
            Enter();
            Transplanting = from;
            Refresh();
        }

        private void ClearSelection()
        {
            Selected = null;
            SelectedTree = null;
            HouseSelected = false;
            MemorySelected = false;
            Transplanting = null;
        }

        public void Exit()
        {
            if (!IsActive) return;
            IsActive = false;
            only = Part.All;
            ClearSelection();
            if (mover != null) mover.InputLocked = false;
            if (house != null) house.SeeThrough = false;
            if (rig != null) rig.EndOverview();
            Refresh();
        }

        /// <summary>고른 것이 나무인지 (정원의 나무, 또는 밭에서 자라는 묘목)</summary>
        public bool IsTreeSelected { get { return SelectedTree != null || plants.IsTreePlot(Selected); } }

        /// <summary>고른 밭·나무를 없애요. 밭에서 자라는 묘목이면 묘목만 뽑고 밭은 남겨요.</summary>
        public void RemoveSelected()
        {
            if (SelectedTree != null)
            {
                GardenTrees.Tree tree = SelectedTree;
                SelectedTree = null;
                trees.TryRemove(tree);
                Refresh();
                return;
            }
            if (plants.IsTreePlot(Selected))
            {
                plants.TryUproot(Selected);
                Refresh();
                return;
            }

            GardenPlots.Plot p = Selected;
            Selected = null;
            if (p == null || !plots.TryRemove(p)) Refresh();
        }

        private void Update()
        {
            float want = IsBusy ? 0.8f : 0f;
            if (!Mathf.Approximately(flatten, want))
            {
                flatten = Mathf.MoveTowards(flatten, want, Time.deltaTime * 3f);
                Shader.SetGlobalFloat(FlattenId, flatten);
            }
            if (IsActive) ReadInput();
        }

        // ---------- 입력 ----------

        private void ReadInput()
        {
            Vector2 pos = lastPos;
            int count = 0;

            Touchscreen ts = Touchscreen.current;
            if (ts != null)
                foreach (var t in ts.touches)
                    if (t.press.isPressed)
                    {
                        if (count == 0) pos = t.position.ReadValue();
                        count++;
                    }
            Mouse m = Mouse.current;
            if (count == 0 && m != null && m.leftButton.isPressed)
            {
                pos = m.position.ReadValue();
                count = 1;
            }

            if (count >= 2) { pressing = false; ignorePress = true; return; }   // 확대·축소 중
            if (count == 0)
            {
                if (pressing && !dragging) Tap(lastPos);
                pressing = false;
                ignorePress = false;
                return;
            }
            if (ignorePress) return;

            if (!pressing)
            {
                if (PlayerMover3D.IsOverUI(pos) || DevOverlay.BlocksPointer(pos)) { ignorePress = true; return; }
                pressing = true;
                dragging = false;
                pressPos = lastPos = pos;
                return;
            }

            if (!dragging && (pos - pressPos).magnitude > Screen.width * 0.025f) dragging = true;
            Vector3 a, b;
            if (dragging && rig != null && Ground(lastPos, out a) && Ground(pos, out b)) rig.Pan(a - b);
            lastPos = pos;
        }

        private bool Ground(Vector2 screenPos, out Vector3 point)
        {
            Ray ray = cam.ScreenPointToRay(screenPos);
            float enter;
            bool hit = new Plane(Vector3.up, Vector3.zero).Raycast(ray, out enter);
            point = hit ? ray.GetPoint(enter) : Vector3.zero;
            return hit;
        }

        private void Tap(Vector2 screenPos)
        {
            Vector3 p;
            if (!Ground(screenPos, out p)) return;
            Vector2Int cell = GardenPlots.CellOf(p);

            if (Transplanting != null)
            {
                GardenPlants.HarvestResult got;
                if (!plants.TryTransplant(Transplanting, trees, cell, out got)) return;    // 놓을 수 없는 칸이면 그대로 기다려요
                Exit();
                if (Transplanted != null) Transplanted(got, GardenPlots.CellCenter(cell));
                return;
            }
            if (HouseSelected)
            {
                HouseSelected = false;
                if (house.TryMove(cell)) AudioManager.Play(SfxId.FurniturePlace);             // 옮길 수 없는 칸이면 고르기만 풀려요
                Refresh();
                return;
            }
            if (MemorySelected)
            {
                MemorySelected = false;
                memory.TryMove(cell);
                Refresh();
                return;
            }

            if (SelectedTree != null)
            {
                GardenTrees.Tree moving = SelectedTree;
                SelectedTree = null;
                trees.TryMove(moving, cell);     // 놓을 수 없는 칸이면 고르기만 풀려요
                Refresh();
                return;
            }

            float far;
            if (Selected == null && only != Part.Plots && house != null && house.Hit(cam.ScreenPointToRay(screenPos), out far))
            {
                HouseSelected = true;
                Refresh();
                return;
            }

            if (only == Part.House) return;

            GardenPlots.Plot hit = plots.At(cell);
            if (hit == null && Selected == null && only == Part.All)
            {
                if (memory != null && (memory.Occupies(cell) || memory.Hit(cam.ScreenPointToRay(screenPos), out far)) && !plots.CanPlace(cell))
                {
                    MemorySelected = true;
                    Refresh();
                    return;
                }
                SelectedTree = trees.Hit(cam.ScreenPointToRay(screenPos));
                if (SelectedTree != null) { Refresh(); return; }
            }
            if (hit != null)
            {
                Selected = hit == Selected ? null : hit;
                Refresh();
                return;
            }
            if (Selected != null)
            {
                GardenPlots.Plot moving = Selected;
                if (!plots.CanPlace(cell)) { Selected = null; Refresh(); return; }
                Selected = null;
                if (!plots.TryMove(moving, cell)) Refresh();
                return;
            }
            plots.TryPlace(cell);
        }

        // ---------- 칸 표시 ----------

        private void Refresh()
        {
            DrawCells();
            if (StateChanged != null) StateChanged();
        }

        private void DrawCells()
        {
            if (overlay == null)
            {
                overlay = new GameObject("CellOverlay");
                overlay.transform.SetParent(transform, false);
                mesh = new Mesh();
                mesh.name = "CellOverlay";
                overlay.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer r = overlay.AddComponent<MeshRenderer>();
                r.sharedMaterial = overlayMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            overlay.SetActive(IsActive);
            if (!IsActive) return;

            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<Color> col = new List<Color>();
            List<int> tris = new List<int>();

            bool locked = Selected != null && plots.IsLocked(Selected);
            if (HouseSelected)
            {
                for (int x = -GardenPlots.HalfCells; x < GardenPlots.HalfCells; x++)
                    for (int z = -GardenPlots.HalfCells; z < GardenPlots.HalfCells; z++)
                    {
                        Vector2Int c = new Vector2Int(x, z);
                        if (c != house.Cell && house.CanMoveTo(c)) Quad(v, uv, col, tris, c, 0.46f, 0.08f, freeColor);
                    }
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++) Quad(v, uv, col, tris, house.Cell + new Vector2Int(x, z), 0.5f, 0.1f, selectedColor);
            }
            if (MemorySelected)
            {
                for (int x = -GardenPlots.HalfCells; x < GardenPlots.HalfCells; x++)
                    for (int z = -GardenPlots.HalfCells; z < GardenPlots.HalfCells; z++)
                    {
                        Vector2Int c = new Vector2Int(x, z);
                        if (c != memory.Cell && memory.CanMoveTo(c)) Quad(v, uv, col, tris, c, 0.46f, 0.08f, freeColor);
                    }
                Quad(v, uv, col, tris, memory.Cell, 0.62f, 0.1f, selectedColor);
            }

            bool showFree = !HouseSelected && !MemorySelected && only != Part.House && (Transplanting != null || SelectedTree != null || (Selected != null ? !locked : plots.Count < plots.MaxPlots));
            if (showFree)
                for (int x = -GardenPlots.HalfCells; x < GardenPlots.HalfCells; x++)
                    for (int z = -GardenPlots.HalfCells; z < GardenPlots.HalfCells; z++)
                    {
                        Vector2Int c = new Vector2Int(x, z);
                        if (plots.CanPlace(c)) Quad(v, uv, col, tris, c, 0.46f, 0.08f, freeColor);
                    }
            if (Selected != null) Quad(v, uv, col, tris, Selected.cell, 0.62f, 0.1f, selectedColor);
            if (SelectedTree != null) Quad(v, uv, col, tris, SelectedTree.Cell, 0.62f, 0.1f, selectedColor);
            if (Transplanting != null) Quad(v, uv, col, tris, Transplanting.cell, 0.62f, 0.1f, selectedColor);

            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetColors(col);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        private static void Quad(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tris,
                                 Vector2Int cell, float half, float y, Color color)
        {
            Vector3 c = GardenPlots.CellCenter(cell) + Vector3.up * y;
            int i = v.Count;
            v.Add(c + new Vector3(-half, 0f, -half)); uv.Add(new Vector2(0f, 0f));
            v.Add(c + new Vector3(-half, 0f, half)); uv.Add(new Vector2(0f, 1f));
            v.Add(c + new Vector3(half, 0f, half)); uv.Add(new Vector2(1f, 1f));
            v.Add(c + new Vector3(half, 0f, -half)); uv.Add(new Vector2(1f, 0f));
            for (int k = 0; k < 4; k++) col.Add(color);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }
    }
}
