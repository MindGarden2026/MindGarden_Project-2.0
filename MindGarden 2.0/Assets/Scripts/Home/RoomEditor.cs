using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MindGarden
{
    // [방 꾸미기]
    //  - 목록에서 가구를 고르고 밝은 칸을 누르면 놓여요.
    //  - 놓인 가구를 누르면 골라지고, 다른 칸을 누르면 옮겨요. 돌리거나 창고에 넣을 수도 있어요.
    //  - 한 손가락으로 끌면 화면이 움직이고, 두 손가락으로 확대·축소해요.
    //  - 바꾼 것은 바로 저장돼요.
    public class RoomEditor : MonoBehaviour
    {
        [SerializeField] private RoomFurniture furniture;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private WalkMap roomMap;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [Tooltip("놓을 수 있는 칸을 칠하는 머티리얼 (MindGarden/CellOverlay)")]
        [SerializeField] private Material overlayMaterial;
        [SerializeField] private Color freeColor = new Color(1f, 0.99f, 0.86f, 0.55f);
        [SerializeField] private Color selectedColor = new Color(1f, 0.83f, 0.36f, 0.9f);

        public bool IsActive { get; private set; }
        /// <summary>목록에서 골라 놓으려는 가구</summary>
        public ShopItem Picked { get; private set; }
        /// <summary>방에서 고른 가구</summary>
        public RoomFurniture.Piece Selected { get; private set; }
        public RoomFurniture Furniture { get { return furniture; } }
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
            rig.BeginDecorate();
            Refresh(null);
        }

        public void Exit()
        {
            if (!IsActive) return;
            IsActive = false;
            Picked = null;
            Selected = null;
            mover.InputLocked = false;
            rig.EndDecorate();

            // 서 있던 자리에 가구를 놓았으면 옆으로 비켜서요
            Vector3 me = mover.transform.position, pal = mongi.transform.position;
            if (!roomMap.IsFree(me)) mover.Warp(roomMap.NearestFree(me), mover.transform.eulerAngles.y);
            if (!roomMap.IsFree(pal)) mongi.Warp(roomMap.NearestFree(pal), mongi.transform.eulerAngles.y);

            Refresh(null);
            if (Finished != null) Finished(touched);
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
                Refresh(null);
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
            Refresh("돌릴 자리가 부족해요. 조금 넓은 곳으로 옮겨 보세요.");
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
            RoomFurniture.Piece hit = furniture.Hit(cam.ScreenPointToRay(screenPos));
            Vector3 p;
            bool floor = Ground(screenPos, out p) && furniture.InRoom(p);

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
                RoomFurniture.Piece rug = floor ? furniture.FlatAt(p) : null;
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
                    RoomFurniture.Piece placed = furniture.TryPlace(Picked, c.x, c.y, turn);
                    if (placed != null)
                    {
                        touched = true;
                        Picked = null;
                        Selected = placed;      // 이어서 돌리거나 옮길 수 있게 골라 둬요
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
                overlay = new GameObject("RoomCells");
                overlay.transform.SetParent(transform, false);
                mesh = new Mesh();
                mesh.name = "RoomCells";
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
            const int n = PlayerShop.RoomSize;

            ShopItem item = Picked != null ? Picked : Selected != null ? Selected.item : null;
            if (item != null)
            {
                int t = Picked != null ? turn : Selected.entry.turn;
                PlacedFurniture self = Picked != null ? null : Selected.entry;
                Vector2Int f = PlayerShop.FootprintOf(item, t);
                bool[] free = new bool[n * n];
                for (int x = 0; x <= n - f.x; x++)
                    for (int y = 0; y <= n - f.y; y++)
                    {
                        if (!furniture.Shop.CanPlaceInRoom(item, x, y, t, self)) continue;
                        for (int i = 0; i < f.x * f.y; i++) free[(y + i / f.x) * n + x + i % f.x] = true;
                    }
                bool[] mine = new bool[n * n];
                if (self != null)
                    for (int i = 0; i < f.x * f.y; i++) mine[(self.gy + i / f.x) * n + self.gx + i % f.x] = true;
                for (int i = 0; i < n * n; i++)
                    if (mine[i]) Quad(v, uv, col, tris, furniture.CellCenter(i % n, i / n), 0.25f, 0.045f, selectedColor);
                    else if (free[i]) Quad(v, uv, col, tris, furniture.CellCenter(i % n, i / n), 0.225f, 0.035f, freeColor);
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
