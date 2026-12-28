using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 방에 놓인 가구들
    //  - 방은 8x8칸, 한 칸은 50cm예요. 칸 (0, 0)은 왼쪽 뒤 모서리, 오른쪽이 +X, 앞쪽이 +Y예요.
    //  - 놓을 수 있는지는 PlayerShop.CanPlaceInRoom이 정해요 (문 앞은 비워 두고, 러그 위에는 올릴 수 있어요).
    public class RoomFurniture : FurnitureField
    {
        private const float Size = 0.5f;
        private const float Half = PlayerShop.RoomSize * Size * 0.5f;

        [Tooltip("방 가운데 바닥")]
        [SerializeField] private Transform room;

        public override float CellSize { get { return Size; } }
        public override RectInt Grid { get { return new RectInt(0, 0, PlayerShop.RoomSize, PlayerShop.RoomSize); } }
        public override List<ShopItem> Items { get { return Keeper.Catalog.GetRoomFurniture(); } }
        protected override List<PlacedFurniture> Entries { get { return Shop.Data.roomPlaced; } }
        protected override Transform Parent { get { return room; } }

        public override Vector3 CellCenter(int gx, int gy)
        {
            return room.position + new Vector3((gx + 0.5f) * Size - Half, 0f, Half - (gy + 0.5f) * Size);
        }

        public override Vector2Int CellFor(ShopItem item, Vector3 world, int turn)
        {
            Vector3 p = world - room.position;
            Vector2Int f = PlayerShop.FootprintOf(item, turn);
            return new Vector2Int(
                Mathf.Clamp(Mathf.RoundToInt((p.x + Half) / Size - f.x * 0.5f), 0, PlayerShop.RoomSize - f.x),
                Mathf.Clamp(Mathf.RoundToInt((Half - p.z) / Size - f.y * 0.5f), 0, PlayerShop.RoomSize - f.y));
        }

        public override bool Contains(Vector3 world)
        {
            Vector3 p = world - room.position;
            return Mathf.Abs(p.x) <= Half && Mathf.Abs(p.z) <= Half;
        }

        public override bool CanPlace(ShopItem item, int gx, int gy, int turn, PlacedFurniture self)
        {
            if (item.tall && UnderShelf(gx, gy, PlayerShop.FootprintOf(item, turn))) return false;
            return Shop.CanPlaceInRoom(item, gx, gy, turn, self);
        }

        // 왼쪽 벽 선반이 걸린 칸 (0, 4)와 (0, 5)
        private static bool UnderShelf(int gx, int gy, Vector2Int f)
        {
            return gx == 0 && gy <= 5 && gy + f.y > 4;
        }

        protected override PlacedFurniture Add(ShopItem item, int gx, int gy, int turn) { return Shop.PlaceInRoom(item, gx, gy, turn); }
        protected override void Move(PlacedFurniture entry, int gx, int gy, int turn) { Shop.MoveInRoom(entry, gx, gy, turn); }
        protected override void Remove(PlacedFurniture entry) { Shop.StowFromRoom(entry); }
    }
}
