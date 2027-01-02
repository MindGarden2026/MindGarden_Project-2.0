using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 가구를 칸에 맞춰 놓는 곳의 공통 부분. 방(RoomFurniture)과 정원(GardenFurniture)이 같이 써요.
    //  - 칸을 어떻게 세는지, 어디에 놓을 수 있는지는 각자 정하고, 여기서는 모델을 보여 주고 고르기를 도와요.
    //  - turn은 90도씩 돌린 횟수예요. 0이면 앞(-Z)을 보고, 1이면 오른쪽(+X)을 봐요.
    public abstract class FurnitureField : MonoBehaviour
    {
        [SerializeField] private ShopKeeper keeper;

        public class Piece
        {
            public PlacedFurniture entry;
            public ShopItem item;
            public Transform view;
            public Renderer[] parts;
        }

        private readonly List<Piece> pieces = new List<Piece>();
        private bool built;

        public event Action Changed;
        public PlayerShop Shop { get { return keeper.Shop; } }
        public ShopKeeper Keeper { get { return keeper; } }

        // 처음 필요할 때 한 번만 만들어요
        public IList<Piece> All
        {
            get
            {
                if (!built)
                {
                    built = true;
                    foreach (PlacedFurniture p in Entries) Create(p);
                }
                return pieces;
            }
        }

        // ---------- 놓는 곳마다 다른 부분 ----------

        /// <summary>칸 하나의 크기 (미터)</summary>
        public abstract float CellSize { get; }
        /// <summary>쓸 수 있는 칸 번호 범위 (가장 작은 칸, 칸 수)</summary>
        public abstract RectInt Grid { get; }
        /// <summary>이 칸의 가운데 (월드)</summary>
        public abstract Vector3 CellCenter(int gx, int gy);
        /// <summary>누른 자리가 가구 가운데에 오도록 고른 칸</summary>
        public abstract Vector2Int CellFor(ShopItem item, Vector3 world, int turn);
        /// <summary>이 자리가 놓는 곳 안쪽인지</summary>
        public abstract bool Contains(Vector3 world);
        public abstract bool CanPlace(ShopItem item, int gx, int gy, int turn, PlacedFurniture self);
        /// <summary>이곳에 놓는 종류의 가구 목록</summary>
        public abstract List<ShopItem> Items { get; }

        protected abstract List<PlacedFurniture> Entries { get; }
        protected abstract PlacedFurniture Add(ShopItem item, int gx, int gy, int turn);
        protected abstract void Move(PlacedFurniture entry, int gx, int gy, int turn);
        protected abstract void Remove(PlacedFurniture entry);
        protected virtual Transform Parent { get { return transform; } }

        /// <summary>가구의 자리가 정해졌을 때 (cleared: 그 자리를 떠날 때)</summary>
        protected virtual void OnSpot(Piece p, bool cleared) { }

        private const float PostWidth = 0.15f;      // 아치 기둥의 굵기

        // ---------- 자리 ----------

        /// <summary>러그나 돌길처럼 밟고 지나가는 가구인지</summary>
        public static bool IsFlat(ShopItem item) { return item.flat || item.walkable; }

        /// <summary>밭처럼 밟고 넘어가는 낮은 화단인지 (고르기와 놓기는 다른 가구와 같아요)</summary>
        public static bool IsBed(ShopItem item) { return item.id == "furn_flowerbed"; }

        /// <summary>화단이 차지한 자리 (월드의 X, Z)</summary>
        public Rect BedOf(Piece p)
        {
            Vector2 h = SolidHalf(p);
            return new Rect(p.view.position.x - h.x, p.view.position.z - h.y, h.x * 2f, h.y * 2f);
        }

        /// <summary>차지하는 칸들의 가운데 (월드)</summary>
        public Vector3 CenterOf(ShopItem item, int gx, int gy, int turn)
        {
            Vector2Int f = PlayerShop.FootprintOf(item, turn);
            return (CellCenter(gx, gy) + CellCenter(gx + f.x - 1, gy + f.y - 1)) * 0.5f;
        }

        /// <summary>실제로 부딪히는 크기의 절반 (미터)</summary>
        protected Vector2 SolidHalf(Piece p)
        {
            Vector2Int f = PlayerShop.FootprintOf(p.item, 0);
            Vector2 s = p.item.solid.x > 0f ? p.item.solid : new Vector2(f.x, f.y) * CellSize - Vector2.one * 0.1f;
            return (p.entry.turn % 2 == 0 ? s : new Vector2(s.y, s.x)) * 0.5f;
        }

        /// <summary>돌아가야 하는 가구가 이 자리를 막는지 (margin: 몸 반지름)</summary>
        public bool Blocks(Vector3 world, float margin)
        {
            foreach (Piece k in All) if (BlockedBy(k, world, margin)) return true;
            return false;
        }

        /// <summary>이 가구 하나가 자리를 막는지</summary>
        public bool BlockedBy(Piece k, Vector3 world, float margin)
        {
            if (IsFlat(k.item) || IsBed(k.item)) return false;
            Vector3 c = k.view.position;
            Vector2 h = SolidHalf(k);
            float dx = Mathf.Abs(world.x - c.x), dz = Mathf.Abs(world.z - c.z);
            if (k.item.passUnder)       // 아치: 기둥 사이로 지나가요
            {
                bool along = k.entry.turn % 2 == 0;
                if ((along ? dx : dz) + margin < (along ? h.x : h.y) - PostWidth) return false;
            }
            return dx < h.x + margin && dz < h.y + margin;
        }

        // ---------- 찾기 ----------

        /// <summary>화면에서 누른 가구 (바닥에 까는 것은 빼고, 가장 앞의 것)</summary>
        public Piece Hit(Ray ray)
        {
            Piece found = null;
            float best = float.MaxValue, d;
            foreach (Piece p in All)
            {
                if (IsFlat(p.item)) continue;
                foreach (Renderer r in p.parts)
                    if (r.bounds.IntersectRay(ray, out d) && d < best) { best = d; found = p; }
            }
            return found;
        }

        /// <summary>이 자리에 깔린 것 (러그, 돌길)</summary>
        public Piece FlatAt(Vector3 world)
        {
            foreach (Piece k in All)
            {
                if (!IsFlat(k.item)) continue;
                Vector3 c = k.view.position;
                Vector2Int f = PlayerShop.FootprintOf(k.item, k.entry.turn);
                if (Mathf.Abs(world.x - c.x) <= f.x * CellSize * 0.5f && Mathf.Abs(world.z - c.z) <= f.y * CellSize * 0.5f) return k;
            }
            return null;
        }

        // ---------- 놓기 · 옮기기 · 창고에 넣기 ----------

        public Piece TryPlace(ShopItem item, int gx, int gy, int turn)
        {
            if (All == null || !CanPlace(item, gx, gy, turn, null)) return null;
            PlacedFurniture e = Add(item, gx, gy, turn);
            if (e == null) return null;
            Piece p = Create(e);
            Done(p);
            AudioManager.Play(SfxId.FurniturePlace);
            return p;
        }

        public bool TryMove(Piece p, int gx, int gy, int turn)
        {
            if (p == null || !CanPlace(p.item, gx, gy, turn, p.entry)) return false;
            OnSpot(p, true);
            Move(p.entry, gx, gy, turn);
            Put(p);
            OnSpot(p, false);
            Done(p);
            AudioManager.Play(SfxId.FurniturePlace);
            return true;
        }

        public void Stow(Piece p)
        {
            if (p == null || !pieces.Remove(p)) return;
            OnSpot(p, true);
            Remove(p.entry);
            Destroy(p.view.gameObject);
            Done(null);
            AudioManager.Play(SfxId.FurniturePick);
        }

        private Piece Create(PlacedFurniture entry)
        {
            ShopItem item = Shop.Catalog_Find(entry.id);
            if (item == null || item.model == null) return null;
            Piece piece = Make(entry, item, Parent);
            pieces.Add(piece);
            OnSpot(piece, false);
            return piece;
        }

        /// <summary>가구의 모습만 세워요 (저장하지 않아요. 친구 정원의 가구를 보여 줄 때 써요)</summary>
        public Piece Show(ShopItem item, int gx, int gy, int turn, Transform parent)
        {
            return Make(new PlacedFurniture { id = item.id, gx = gx, gy = gy, turn = turn }, item, parent);
        }

        private Piece Make(PlacedFurniture entry, ShopItem item, Transform parent)
        {
            Piece piece = new Piece { entry = entry, item = item };
            piece.view = new GameObject("Furniture_" + entry.id).transform;
            piece.view.SetParent(parent, false);
            Instantiate(item.model, piece.view, false);
            piece.parts = piece.view.GetComponentsInChildren<Renderer>();
            Put(piece);
            return piece;
        }

        private void Put(Piece p)
        {
            p.view.position = CenterOf(p.item, p.entry.gx, p.entry.gy, p.entry.turn);
            p.view.rotation = Quaternion.Euler(0f, -90f * p.entry.turn, 0f);
        }

        private void Done(Piece p)
        {
            ProgressStore.Save();
            if (p != null) StartCoroutine(Pop(p.view));
            if (Changed != null) Changed();
        }

        private static IEnumerator Pop(Transform t)
        {
            const float time = 0.28f;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                if (t == null) yield break;
                float k = e / time, s = Mathf.Lerp(0.8f, 1f, k) + Mathf.Sin(k * Mathf.PI) * 0.08f;
                t.localScale = new Vector3(s, s, s);
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }
    }
}
