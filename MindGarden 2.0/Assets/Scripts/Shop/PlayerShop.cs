// =============================================================
// PlayerShop.cs
// "내가 가진 것 / 입고 있는 것"을 관리하는 도우미입니다. (GardenManager가 만들어 가지고 있어요)
//  - 처음 지급 아이템 주기, 입기/벗기, 가졌는지 확인
//  - 구매(햇살 쓰기)는 GardenManager.TryBuy가 맡고, 이 클래스는 "가졌다"만 기록해요.
//  - 피부·옷·머리·머리 색은 필수 부위라서 벗을 수 없고 다른 것으로만 바꿀 수 있어요.
// =============================================================
using System;
using System.Collections.Generic;

namespace MindGarden
{
    public class PlayerShop
    {
        /// <summary>방의 한 변 칸 수 (8x8)</summary>
        public const int RoomSize = 8;

        public ShopData Data { get; private set; }
        private readonly ShopCatalog catalog;

        /// <summary>가진 것 / 입은 것이 바뀔 때마다 알려 줍니다.</summary>
        public event Action Changed;

        public PlayerShop(ShopData data, ShopCatalog shopCatalog)
        {
            Data = data ?? new ShopData();
            if (Data.owned == null) Data.owned = new System.Collections.Generic.List<string>();
            if (Data.equipped == null) Data.equipped = new System.Collections.Generic.List<EquippedEntry>();
            if (Data.furniture == null) Data.furniture = new System.Collections.Generic.List<FurnitureCount>();
            if (Data.placed == null) Data.placed = new System.Collections.Generic.List<PlacedFurniture>();
            if (Data.roomPlaced == null) Data.roomPlaced = new System.Collections.Generic.List<PlacedFurniture>();
            if (Data.pets == null) Data.pets = new System.Collections.Generic.List<PetEntry>();
            catalog = shopCatalog;

            GrantStarterItems();
        }

        public static bool IsRequired(AvatarSlot slot)
        {
            return slot == AvatarSlot.Skin || slot == AvatarSlot.Top || slot == AvatarSlot.Hair || slot == AvatarSlot.HairColor;
        }

        /// <summary>id로 아이템 파일 찾기 (목록에 없으면 null)</summary>
        public ShopItem Catalog_Find(string id)
        {
            return catalog != null ? catalog.Find(id) : null;
        }

        /// <summary>함께 지내는 반려동물 마릿수</summary>
        public int PetCount { get { return Data.pets.Count; } }

        /// <summary>반려동물을 한 마리 데려옵니다. (한 번 데려오면 영구, 사라지지 않아요)</summary>
        public PetEntry AddPet(string defId, int nameIndex, int color)
        {
            PetEntry e = new PetEntry { defId = defId, nameIndex = nameIndex, color = color };
            Data.pets.Add(e);
            Changed?.Invoke();
            return e;
        }

        public bool IsOwned(string id)
        {
            return Data.owned.Contains(id);
        }

        public bool AddOwned(ShopItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.id) || IsOwned(item.id)) return false;
            Data.owned.Add(item.id);
            Changed?.Invoke();
            return true;
        }

        public ShopItem GetEquipped(AvatarSlot slot)
        {
            if (catalog == null) return null;
            foreach (EquippedEntry e in Data.equipped)
                if (e.slot == (int)slot) return catalog.Find(e.id);
            return null;
        }

        public bool IsEquipped(ShopItem item)
        {
            return item != null && GetEquipped(item.slot) == item;
        }

        /// <summary>가진 아이템을 입습니다. 같은 부위에 입고 있던 것은 자동으로 벗어요.</summary>
        public bool Equip(ShopItem item)
        {
            if (item == null || item.kind != ShopItemKind.Avatar || !IsOwned(item.id)) return false;
            SetEquipped(item.slot, item.id);
            Changed?.Invoke();
            return true;
        }

        /// <summary>벗습니다. 필수 부위(피부·옷·머리)는 벗을 수 없어요.</summary>
        public bool Unequip(AvatarSlot slot)
        {
            if (IsRequired(slot)) return false;
            int removed = Data.equipped.RemoveAll(e => e.slot == (int)slot);
            if (removed > 0) Changed?.Invoke();
            return removed > 0;
        }

        // =========================================================
        // 가구: 가진 개수 / 놓은 개수 / 놓기·옮기기·창고에 넣기
        //  - 같은 가구를 여러 개 살 수 있고, 가진 개수 중 놓지 않은 것은 창고에 있는 셈이에요.
        // =========================================================
        public int FurnitureOwnedCount(string id)
        {
            foreach (FurnitureCount f in Data.furniture)
                if (f.id == id) return f.count;
            return 0;
        }

        public int FurniturePlacedCount(string id)
        {
            int n = 0;
            foreach (PlacedFurniture p in Data.placed)
                if (p.id == id) n++;
            foreach (PlacedFurniture p in Data.roomPlaced)
                if (p.id == id) n++;
            return n;
        }

        /// <summary>창고에 있는(아직 놓지 않은) 개수</summary>
        public int FurnitureAvailable(string id)
        {
            ShopItem it = Catalog_Find(id);
            if (it != null && it.unlimited) return 9999;     // 개수 제한 없음 (돌길)
            return FurnitureOwnedCount(id) - FurniturePlacedCount(id);
        }

        public void AddFurniture(ShopItem item, int amount)
        {
            if (item == null || string.IsNullOrEmpty(item.id) || amount <= 0) return;
            foreach (FurnitureCount f in Data.furniture)
            {
                if (f.id == item.id) { f.count += amount; Changed?.Invoke(); return; }
            }
            Data.furniture.Add(new FurnitureCount { id = item.id, count = amount });
            Changed?.Invoke();
        }

        /// <summary>창고에 있는 가구를 칸 (gx, gy)에 놓습니다. (칸이 비었는지는 GardenFurniture가 확인해요)</summary>
        public PlacedFurniture Place(ShopItem item, int gx, int gy, int turn)
        {
            if (item == null || FurnitureAvailable(item.id) <= 0) return null;
            PlacedFurniture entry = new PlacedFurniture { id = item.id, gx = gx, gy = gy, turn = turn };
            Data.placed.Add(entry);
            Changed?.Invoke();
            return entry;
        }

        public void MovePlaced(PlacedFurniture entry, int gx, int gy, int turn)
        {
            if (entry == null || !Data.placed.Contains(entry)) return;
            entry.gx = gx;
            entry.gy = gy;
            entry.turn = turn;
            Changed?.Invoke();
        }

        /// <summary>정원에서 빼서 창고로 돌려보냅니다. (사라지지 않아요)</summary>
        public bool Stow(PlacedFurniture entry)
        {
            bool ok = Data.placed.Remove(entry);
            if (ok) Changed?.Invoke();
            return ok;
        }

        // =========================================================
        // 방(집 안) 가구: 놓기 / 옮기기 / 창고에 넣기
        //  - 가진 개수는 정원 가구와 같은 목록(Data.furniture)을 쓰고, 놓은 곳만 달라요.
        // =========================================================
        /// <summary>방의 그 자리에 놓을 수 있는지. ignore가 있으면 그 가구가 지금 차지한 칸은 비어 있는 것으로 봐요.</summary>
        /// <summary>방 출구(문 앞) 칸인지. 2.0의 문은 뒤쪽 벽 오른쪽에 있어요. (칸 (0, 0)은 왼쪽 뒤)</summary>
        public static bool IsRoomExitZone(int x, int y)
        {
            return (x == 5 || x == 6) && (y == 0 || y == 1);
        }

        /// <summary>90도씩 turn번 돌렸을 때 차지하는 칸 수</summary>
        public static UnityEngine.Vector2Int FootprintOf(ShopItem item, int turn)
        {
            int w = UnityEngine.Mathf.Max(1, item.footprint.x), h = UnityEngine.Mathf.Max(1, item.footprint.y);
            return turn % 2 == 0 ? new UnityEngine.Vector2Int(w, h) : new UnityEngine.Vector2Int(h, w);
        }

        public bool CanPlaceInRoom(ShopItem item, int gx, int gy, int turn, PlacedFurniture ignore)
        {
            if (item == null) return false;
            UnityEngine.Vector2Int size = FootprintOf(item, turn);
            int w = size.x, h = size.y;
            if (gx < 0 || gy < 0 || gx + w > RoomSize || gy + h > RoomSize) return false;

            // 문 앞 칸은 비워 둬요 (러그처럼 바닥에 까는 것만 놓을 수 있어요)
            if (!item.flat)
                for (int x = gx; x < gx + w; x++)
                    for (int y = gy; y < gy + h; y++)
                        if (IsRoomExitZone(x, y)) return false;

            foreach (PlacedFurniture p in Data.roomPlaced)
            {
                if (p == ignore) continue;
                ShopItem other = Catalog_Find(p.id);
                if (other == null) continue;
                // 러그(flat)는 다른 가구와 겹쳐도 되고, 러그끼리만 겹치지 않아요
                if (item.flat != other.flat) continue;

                UnityEngine.Vector2Int o = FootprintOf(other, p.turn);
                int ow = o.x, oh = o.y;
                bool overlap = gx < p.gx + ow && gx + w > p.gx && gy < p.gy + oh && gy + h > p.gy;
                if (overlap) return false;
            }
            return true;
        }

        /// <summary>창고에 있는 가구를 방에 놓습니다. 놓은 가구를 돌려주고, 못 놓으면 null.</summary>
        public PlacedFurniture PlaceInRoom(ShopItem item, int gx, int gy, int turn)
        {
            if (item == null || FurnitureAvailable(item.id) <= 0 || !CanPlaceInRoom(item, gx, gy, turn, null)) return null;
            PlacedFurniture entry = new PlacedFurniture { id = item.id, gx = gx, gy = gy, turn = turn };
            Data.roomPlaced.Add(entry);
            Changed?.Invoke();
            return entry;
        }

        public bool MoveInRoom(PlacedFurniture entry, int gx, int gy, int turn)
        {
            if (entry == null || !Data.roomPlaced.Contains(entry)) return false;
            ShopItem item = Catalog_Find(entry.id);
            if (item == null || !CanPlaceInRoom(item, gx, gy, turn, entry)) return false;
            entry.gx = gx;
            entry.gy = gy;
            entry.turn = turn;
            Changed?.Invoke();
            return true;
        }

        /// <summary>방에서 빼서 창고로 돌려보냅니다. (사라지지 않아요)</summary>
        public bool StowFromRoom(PlacedFurniture entry)
        {
            bool ok = Data.roomPlaced.Remove(entry);
            if (ok) Changed?.Invoke();
            return ok;
        }

        // =========================================================
        // 벽지와 바닥: 한 번 사면 언제든 바꿀 수 있어요. 처음 벽과 처음 마루(가격 0)는 늘 가지고 있어요
        // =========================================================
        public bool HasSurface(ShopItem item)
        {
            return item != null && (item.price <= 0 || IsOwned(item.id));
        }

        /// <summary>지금 방에 쓰는 벽지나 바닥. 고른 적이 없으면 처음 것 (목록에 없으면 null)</summary>
        public ShopItem GetSurface(ShopItemKind kind)
        {
            ShopItem item = Catalog_Find(kind == ShopItemKind.Wallpaper ? Data.roomWall : Data.roomFloor);
            if (item != null && item.kind == kind && HasSurface(item)) return item;
            if (catalog != null)
                foreach (ShopItem first in catalog.GetSurfaces(kind))
                    if (first.price <= 0) return first;
            return null;
        }

        public bool SetSurface(ShopItem item)
        {
            if (!HasSurface(item) || GetSurface(item.kind) == item) return false;
            if (item.kind == ShopItemKind.Wallpaper) Data.roomWall = item.id;
            else if (item.kind == ShopItemKind.Floor) Data.roomFloor = item.id;
            else return false;
            Changed?.Invoke();
            return true;
        }

        // 방 기본 가구: 딱 한 번 받고 정해진 자리에 놓아 줘요. (방 가구 아이템이 아직 없으면 다음 실행 때 해요)
        private void GrantRoomStarters()
        {
            if (Data.roomStarterDone || catalog == null || catalog.items == null) return;

            bool any = false;
            foreach (ShopItem item in catalog.items)
            {
                if (item == null || item.kind != ShopItemKind.RoomFurniture) continue;
                any = true;
                if (!item.freeAtStart) continue;

                if (FurnitureOwnedCount(item.id) == 0) Data.furniture.Add(new FurnitureCount { id = item.id, count = 1 });
                if (FurnitureAvailable(item.id) > 0 && CanPlaceInRoom(item, item.roomStartCell.x, item.roomStartCell.y, 0, null))
                    Data.roomPlaced.Add(new PlacedFurniture { id = item.id, gx = item.roomStartCell.x, gy = item.roomStartCell.y });
            }
            if (any) Data.roomStarterDone = true;
        }

        private bool IsPlacedInGarden(string id)
        {
            foreach (PlacedFurniture p in Data.placed) if (p.id == id) return true;
            return false;
        }

        private void SetEquipped(AvatarSlot slot, string id)
        {
            foreach (EquippedEntry e in Data.equipped)
            {
                if (e.slot == (int)slot) { e.id = id; return; }
            }
            Data.equipped.Add(new EquippedEntry { slot = (int)slot, id = id });
        }

        // 처음 지급 아이템을 주고, 필수 부위가 비어 있지 않게 채워요.
        // (디자이너가 나중에 새 "처음 지급" 아이템을 추가해도 다음 실행 때 받아요)
        private void GrantStarterItems()
        {
            if (catalog == null || catalog.items == null) return;

            // 아직 목록에 없는 종류(캐릭터 옷, 정원 가구)는 "받았다"고 적지 않아요. 나중에 생기면 그때 받아요
            bool hasAvatar = false, hasGarden = false;
            foreach (ShopItem item in catalog.items)
            {
                if (item == null) continue;
                hasAvatar |= item.kind == ShopItemKind.Avatar;
                hasGarden |= item.kind == ShopItemKind.Furniture;
            }

            bool firstTime = !Data.starterGranted;

            foreach (ShopItem item in catalog.items)
            {
                if (item == null || item.kind != ShopItemKind.Avatar || string.IsNullOrEmpty(item.id)) continue;

                if (item.freeAtStart && !IsOwned(item.id)) Data.owned.Add(item.id);
                if (firstTime && item.equipAtStart && IsOwned(item.id)) SetEquipped(item.slot, item.id);
            }

            // 필수 부위가 비었으면 가진 것 중 첫 번째로 채움
            foreach (AvatarSlot slot in new[] { AvatarSlot.Skin, AvatarSlot.Top, AvatarSlot.Hair, AvatarSlot.HairColor })
            {
                if (GetEquipped(slot) != null) continue;
                foreach (ShopItem item in catalog.GetAvatarItems(slot))
                {
                    if (IsOwned(item.id)) { SetEquipped(slot, item.id); break; }
                }
            }

            if (hasAvatar) Data.starterGranted = true;

            // 처음 지급 가구 (딱 한 번, 1개씩)
            if (Data.furnitureStarterIds == null) Data.furnitureStarterIds = new List<string>();
            bool legacy = Data.furnitureStarterGranted && Data.furnitureStarterIds.Count == 0;   // 옛 저장: 이미 받은 것들을 기록으로 옮겨요
            foreach (ShopItem item in catalog.items)
            {
                if (item == null || item.kind != ShopItemKind.Furniture || !item.freeAtStart || string.IsNullOrEmpty(item.id)) continue;
                if (Data.furnitureStarterIds.Contains(item.id)) continue;

                // 새로 생긴 처음 지급 가구는 옛 저장에서도 한 번 받아요 (가로등)
                bool receivedBefore = legacy && item.id != "furn_streetlamp";
                if (!receivedBefore && FurnitureOwnedCount(item.id) == 0 && !IsPlacedInGarden(item.id))
                    Data.furniture.Add(new FurnitureCount { id = item.id, count = 1 });
                Data.furnitureStarterIds.Add(item.id);
            }
            if (hasGarden) Data.furnitureStarterGranted = true;

            GrantRoomStarters();
        }
    }
}
