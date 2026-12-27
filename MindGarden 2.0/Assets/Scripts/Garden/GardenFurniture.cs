using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 정원에 놓인 가구들
    //  - 밭과 같은 1m 칸을 써요. 칸 번호는 GardenPlots와 같아요 (X가 오른쪽, Y가 뒤쪽).
    //  - 밭·나무·집·바위가 있는 칸에는 놓을 수 없어요. 돌길은 집 문 앞까지 놓을 수 있어요.
    //  - 가구를 놓은 자리는 풀을 비워요.
    public class GardenFurniture : FurnitureField
    {
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenHouse house;

        private readonly Dictionary<Piece, Rect> cut = new Dictionary<Piece, Rect>();
        private bool started;

        public override float CellSize { get { return 1f; } }
        public override RectInt Grid { get { return new RectInt(-GardenPlots.HalfCells, -GardenPlots.HalfCells, GardenPlots.HalfCells * 2, GardenPlots.HalfCells * 2); } }
        public override List<ShopItem> Items { get { return Keeper.Catalog.GetFurniture(); } }
        protected override List<PlacedFurniture> Entries { get { return Shop.Data.placed; } }

        private void Awake() { plots.FurnitureAt = At; }

        // 풀은 모든 준비가 끝난 뒤에 비워요
        private void Start()
        {
            started = true;
            foreach (Piece p in All) OnSpot(p, false);
        }

        public override Vector3 CellCenter(int gx, int gy) { return GardenPlots.CellCenter(new Vector2Int(gx, gy)); }

        public override Vector2Int CellFor(ShopItem item, Vector3 world, int turn)
        {
            Vector2Int f = PlayerShop.FootprintOf(item, turn);
            return new Vector2Int(Mathf.RoundToInt(world.x - f.x * 0.5f), Mathf.RoundToInt(world.z - f.y * 0.5f));
        }

        public override bool Contains(Vector3 world)
        {
            return new Vector2(world.x, world.z).magnitude < GardenPlots.HalfCells;
        }

        /// <summary>이 칸에 놓인 가구. 없으면 null.</summary>
        public ShopItem At(Vector2Int cell)
        {
            foreach (PlacedFurniture p in Entries)
            {
                ShopItem item = Shop.Catalog_Find(p.id);
                if (item != null && Covers(p, item, cell)) return item;
            }
            return null;
        }

        private static bool Covers(PlacedFurniture p, ShopItem item, Vector2Int cell)
        {
            Vector2Int f = PlayerShop.FootprintOf(item, p.turn);
            return cell.x >= p.gx && cell.x < p.gx + f.x && cell.y >= p.gy && cell.y < p.gy + f.y;
        }

        public override bool CanPlace(ShopItem item, int gx, int gy, int turn, PlacedFurniture self)
        {
            Vector2Int f = PlayerShop.FootprintOf(item, turn);
            for (int i = 0; i < f.x * f.y; i++)
            {
                Vector2Int c = new Vector2Int(gx + i % f.x, gy + i / f.x);
                if (!plots.IsEmptyGround(c)) return false;
                if (house.Occupies(c) && !(item.walkable && house.IsDoorCell(c))) return false;
                foreach (PlacedFurniture p in Entries)
                {
                    if (p == self) continue;
                    ShopItem other = Shop.Catalog_Find(p.id);
                    if (other != null && Covers(p, other, c)) return false;
                }
            }
            return true;
        }

        protected override PlacedFurniture Add(ShopItem item, int gx, int gy, int turn) { return Shop.Place(item, gx, gy, turn); }
        protected override void Move(PlacedFurniture entry, int gx, int gy, int turn) { Shop.MovePlaced(entry, gx, gy, turn); }
        protected override void Remove(PlacedFurniture entry) { Shop.Stow(entry); }

        protected override void OnSpot(Piece p, bool cleared)
        {
            if (!started) return;
            Rect r;
            if (cut.TryGetValue(p, out r))
            {
                GrassMask.RemoveArea(r);
                cut.Remove(p);
            }
            if (cleared) return;
            r = AreaOf(p);
            cut[p] = r;
            GrassMask.AddArea(r);
        }

        /// <summary>이 가구 자리에서 풀을 비우는 곳</summary>
        public Rect AreaOf(Piece p)
        {
            Vector3 c = p.view.position;
            Vector2 h = p.item.walkable ? Vector2.one * 0.5f : SolidHalf(p);
            return new Rect(c.x - h.x, c.z - h.y, h.x * 2f, h.y * 2f);
        }
    }
}
