// =============================================================
// PublicGardenBuilder.cs
// 내 정원에서 "공개해도 되는 것만" 골라 PublicGardenData를 만들어요.
//  - 감정 기록과 날씨는 이 파일에서 아예 쓰지 않아요.
//  - 상점 목록에 실제로 있는 물건만 담아요.
// =============================================================
namespace MindGarden
{
    public static class PublicGardenBuilder
    {
        private const int MaxPets = 6, MaxTrees = 60, MaxFurniture = 120;      // 서버 규칙의 크기 제한을 넘지 않게

        public static PublicGardenData Build(PlayerShop shop, GardenHouse house, GardenTrees trees)
        {
            PublicGardenData d = new PublicGardenData { landLevel = ProgressStore.Data.landLevel };
            if (house != null && house.Placed)
            {
                d.hasHouse = true;
                d.houseGx = house.Cell.x;
                d.houseGy = house.Cell.y;
            }
            if (trees != null)
                foreach (GardenTrees.Tree t in trees.All)
                {
                    if (d.trees.Count >= MaxTrees) break;
                    if (trees.PlantOf(t) != null) d.trees.Add(new PublicTreeEntry { id = t.save.plantId, gx = t.save.gx, gy = t.save.gy });
                }
            if (shop == null || shop.Data == null) return d;

            foreach (EquippedEntry e in shop.Data.equipped)
                if (e != null && shop.Catalog_Find(e.id) != null) d.look.items.Add(new PublicAppearanceEntry { slot = e.slot, id = e.id });
            foreach (PlacedFurniture p in shop.Data.placed)
            {
                if (d.furniture.Count >= MaxFurniture) break;
                if (p != null && shop.Catalog_Find(p.id) != null) d.furniture.Add(new PublicFurnitureEntry { id = p.id, gx = p.gx, gy = p.gy, turn = p.turn });
            }
            foreach (PetEntry p in shop.Data.pets)
            {
                if (d.pets.Count >= MaxPets) break;
                if (p != null && !string.IsNullOrEmpty(p.defId)) d.pets.Add(new PublicPetEntry { defId = p.defId, color = p.color });
            }
            return d;
        }
    }
}
