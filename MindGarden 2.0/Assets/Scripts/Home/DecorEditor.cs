using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MindGarden
{
    // 가구 꾸미기의 공통 부분. [방 꾸미기](RoomEditor)와 정원의 [가구 놓기](GardenDecorEditor)가 같이 써요.
    //  - 목록에서 가구를 고르고 밝은 칸을 누르면 놓여요.
    //  - 놓인 가구를 누르면 골라지고, 다른 칸을 누르면 옮겨요. 돌리거나 창고에 넣을 수도 있어요.
    //  - 한 손가락으로 끌면 화면이 움직이고, 두 손가락으로 확대·축소해요.
    //  - 바꾼 것은 바로 저장돼요.
    public abstract class DecorEditor : MonoBehaviour
    {
        [SerializeField] protected FurnitureField furniture;
        [SerializeField] protected PlayerMover3D mover;
        [SerializeField] protected CompanionFollower mongi;
        [SerializeField] protected PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [Tooltip("놓을 수 있는 칸을 칠하는 머티리얼 (MindGarden/CellOverlay)")]
        [SerializeField] private Material overlayMaterial;
        [SerializeField] private Color freeColor = new Color(1f, 0.99f, 0.86f, 0.55f);
        [SerializeField] private Color selectedColor = new Color(1f, 0.83f, 0.36f, 0.9f);

        public bool IsActive { get; private set; }
        /// <summary>목록에서 골라 놓으려는 가구</summary>
        public ShopItem Picked { get; private set; }
        /// <summary>놓인 것 중에 고른 가구</summary>
        public FurnitureField.Piece Selected { get; private set; }
        public FurnitureField Furniture { get { return furniture; } }
        /// <summary>방금 일어난 일을 알리는 한 줄. 없으면 null.</summary>
        public string Notice { get; private set; }

        /// <summary>안내나 버튼을 다시 그려야 할 때</summary>
        public event Action StateChanged;
        /// <summary>꾸미기를 마쳤을 때 (바뀐 것이 있으면 true)</summary>
        public event Action<bool> Finished;

        private int turn;
        private bool touched;
        private Mesh mesh;
        private GameObject overlay;
        private bool pressing, dragging, ignorePress;
        private Vector2 pressPos, lastPos;

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        // ---------- 놓는 곳마다 다른 부분 ----------

        /// <summary>전체가 보이게 카메라를 옮기는 등, 시작할 때 할 일</summary>
        protected abstract void OnBegin();
        protected abstract void OnEnd();
        /// <summary>다른 꾸미기로 바로 넘어가는 버튼의 글자. 없으면 null.</summary>
        public virtual string SwitchLabel { get { return null; } }
        public virtual void Switch() { }
        /// <summary>칸 표시의 높이 (미터)</summary>
        protected virtual float CellHeight { get { return 0.035f; } }

        // ---------- 시작과 끝 ----------

        public void Enter()
        {
            if (IsActive) return;
            IsActive = true;
            Picked = null;
            Selected = null;
            touched = false;
            pressing = false;
            ignorePress = true;
            mover.InputLocked = true;
            OnBegin();
            Refresh(null);
        }

        public void Exit()
        {
            if (!IsActive) return;
            IsActive = false;
            Picked = null;
            Selected = null;
            mover.InputLocked = false;
            OnEnd();

            Refresh(null);      // 창부터 닫아요

            // 서 있던 자리에 가구를 놓았으면 옆으로 비켜서요
            StepAside(mover.transform, mover.Warp);
            StepAside(mongi.transform, mongi.Warp);
            if (Finished != null) Finished(touched);
        }

        private static void StepAside(Transform who, Action<Vector3, float> warp)
        {
            WalkMap map = WalkMap.Current;
            if (map != null && !map.IsFree(who.position)) warp(map.NearestFree(who.position), who.eulerAngles.y);
        }

        // ---------- 목록과 버튼 ----------

        /// <summary>목록에서 가구 고르기 (창고에 있을 때만)</summary>
        public void Pick(ShopItem item)
        {
            Selected = null;
            Picked = Picked == item || furniture.Shop.FurnitureAvailable(item.id) <= 0 ? null : item;
            turn = 0;
            Refresh(null);
        }

        /// <summary>고른 가구를 90도 돌려요. 자리가 좁으면 바로 옆 칸까지 찾아봐요.</summary>
        public void Turn()
        {
            if (Picked != null)
            {
                turn = (turn + 1) % 4;
                Refresh("놓을 방향을 바꿨어요. 밝은 칸을 눌러 놓아 보세요.");      // 아직 놓기 전이라 눈에 보이지 않아서 말로 알려 줘요
                return;
            }
            if (Selected == null) return;
            PlacedFurniture e = Selected.entry;
            int[] dx = { 0, 1, -1, 0, 0 }, dy = { 0, 0, 0, 1, -1 };
            for (int step = 1; step <= 3; step++)
            {
                int t = (e.turn + step) % 4;
                for (int i = 0; i < dx.Length; i++)
                    if (furniture.TryMove(Selected, e.gx + dx[i], e.gy + dy[i], t))
                    {
                        touched = true;
                        Refresh(null);
                        return;
                    }
            }
            Refresh("방향을 바꿀 자리가 부족해요. 조금 넓은 곳으로 옮겨 보세요.");
        }

        public void Stow()
        {
            if (Selected == null) return;
            string name = Selected.item.displayName;
            furniture.Stow(Selected);
            Selected = null;
            touched = true;
            Refresh(name + ": 창고에 넣었어요. 언제든 다시 꺼낼 수 있어요.");
        }

        /// <summary>햇살로 사고, 바로 놓을 수 있게 골라 둬요</summary>
        public void Buy(ShopItem item)
        {
            if (!furniture.Keeper.TryBuyFurniture(item)) return;
            Selected = null;
            Picked = item;
            turn = 0;
            Refresh(KoreanJosa.Fill("{name:이가} 생겼어요! 밝은 칸을 눌러 놓아 보세요.", item.displayName));
        }

        public void Say(string message) { Refresh(message); }

        /// <summary>방이나 정원을 눌러 가구를 고를 수 있는지 (벽지를 고르는 동안에는 쉬어요)</summary>
        protected virtual bool CanTouch { get { return true; } }
        protected void MarkTouched() { touched = true; }
        protected void Deselect() { Picked = null; Selected = null; }

        // ---------- 입력 ----------

        private void Update()
        {
            if (!IsActive) return;
            if (GardenUIBase.AnyWindowOpen) { pressing = false; ignorePress = true; return; }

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
            if (dragging && Ground(lastPos, out a) && Ground(pos, out b)) rig.Pan(a - b);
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
            if (!CanTouch) return;
            FurnitureField.Piece hit = furniture.Hit(cam.ScreenPointToRay(screenPos));
            Vector3 p;
            bool floor = Ground(screenPos, out p) && furniture.Contains(p);

            if (Selected != null)
            {
                if (hit == Selected) { Selected = null; Refresh(null); return; }
                if (hit != null) { Selected = hit; Refresh(null); return; }
                if (floor)
                {
                    Vector2Int c = furniture.CellFor(Selected.item, p, Selected.entry.turn);
                    bool same = c.x == Selected.entry.gx && c.y == Selected.entry.gy;
                    if (same) { Selected = null; Refresh(null); return; }
                    if (furniture.TryMove(Selected, c.x, c.y, Selected.entry.turn)) { touched = true; Refresh(null); return; }
                }
                FurnitureField.Piece rug = floor ? furniture.FlatAt(p) : null;
                bool other = rug != null && rug != Selected;
                Selected = other ? rug : null;
                Refresh(other || !floor ? null : "거기에는 놓을 수 없어요.");
                return;
            }

            if (Picked != null)
            {
                if (floor)
                {
                    Vector2Int c = furniture.CellFor(Picked, p, turn);
                    FurnitureField.Piece placed = furniture.TryPlace(Picked, c.x, c.y, turn);
                    if (placed != null)
                    {
                        touched = true;
                        if (!Picked.unlimited)      // 돌길은 이어서 계속 놓을 수 있게 그대로 둬요
                        {
                            Picked = null;
                            Selected = placed;      // 이어서 돌리거나 옮길 수 있게 골라 둬요
                        }
                        Refresh(null);
                        return;
                    }
                }
                if (hit != null) { Picked = null; Selected = hit; Refresh(null); return; }
                Refresh(floor ? "거기에는 놓을 수 없어요. 밝은 칸을 눌러 주세요." : null);
                return;
            }

            Selected = hit != null ? hit : floor ? furniture.FlatAt(p) : null;
            Refresh(null);
        }

        // ---------- 칸 표시 ----------

        private void Refresh(string notice)
        {
            Notice = notice;
            Draw();
            if (StateChanged != null) StateChanged();
        }

        private void Draw()
        {
            if (overlay == null)
            {
                overlay = new GameObject("DecorCells");
                overlay.transform.SetParent(transform, false);
                mesh = new Mesh();
                mesh.name = "DecorCells";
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

            ShopItem item = Picked != null ? Picked : Selected != null ? Selected.item : null;
            if (item != null)
            {
                int t = Picked != null ? turn : Selected.entry.turn;
                PlacedFurniture self = Picked != null ? null : Selected.entry;
                Vector2Int f = PlayerShop.FootprintOf(item, t);
                RectInt g = furniture.Grid;
                HashSet<Vector2Int> free = new HashSet<Vector2Int>(), mine = new HashSet<Vector2Int>();
                for (int x = g.xMin; x <= g.xMax - f.x; x++)
                    for (int y = g.yMin; y <= g.yMax - f.y; y++)
                    {
                        if (!furniture.CanPlace(item, x, y, t, self)) continue;
                        for (int i = 0; i < f.x * f.y; i++) free.Add(new Vector2Int(x + i % f.x, y + i / f.x));
                    }
                if (self != null)
                    for (int i = 0; i < f.x * f.y; i++) mine.Add(new Vector2Int(self.gx + i % f.x, self.gy + i / f.x));
                float half = furniture.CellSize * 0.5f;
                foreach (Vector2Int c in mine) Quad(v, uv, col, tris, furniture.CellCenter(c.x, c.y), half, CellHeight + 0.01f, selectedColor);
                foreach (Vector2Int c in free)
                    if (!mine.Contains(c)) Quad(v, uv, col, tris, furniture.CellCenter(c.x, c.y), half * 0.9f, CellHeight, freeColor);
            }

            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetColors(col);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        private static void Quad(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tris, Vector3 c, float half, float y, Color color)
        {
            c.y = y;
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
