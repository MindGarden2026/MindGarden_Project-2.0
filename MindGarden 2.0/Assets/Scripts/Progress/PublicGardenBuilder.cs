// =============================================================
// PublicGardenBuilder.cs
// 내 진행 상황(ProgressData)에서 "공개해도 되는 것만" 골라 PublicGardenData를 만듭니다.
//
// 감정 저장소(IEmotionStore)·EmotionEntry는 이 파일에서 아예 사용하지 않습니다.
// 상점 카탈로그에 실제로 있는 id만 담아서, 이상한 값이 밖으로 나가지 않게 합니다.
// =============================================================
using System;

namespace MindGarden
{
    public static class PublicGardenBuilder
    {
        private const int MaxPets = 5;

        public static PublicGardenData Build(PlayerShop shop, ShopCatalog catalog, int expansionLevel, EnvironmentId environment, bool guestbookClosed = false, bool visitClosed = false)
        {
            PublicGardenData result = new PublicGardenData
            {
                expansionLevel = Math.Max(0, expansionLevel),
                environmentId = (int)environment,
                guestbookClosed = guestbookClosed,
                visitClosed = visitClosed
            };

            if (shop == null || shop.Data == null) return result;

            // 1) 입고 있는 옷차림
            foreach (EquippedEntry e in shop.Data.equipped)
            {
                if (e == null || string.IsNullOrEmpty(e.id)) continue;
                if (shop.Catalog_Find(e.id) == null) continue;
                result.appearance.Add(new PublicAppearanceEntry { slot = e.slot, id = e.id });
            }

            // 2) 정원에 놓은 가구
            foreach (PlacedFurniture p in shop.Data.placed)
            {
                if (p == null || string.IsNullOrEmpty(p.id)) continue;
                if (shop.Catalog_Find(p.id) == null) continue;
                result.furniture.Add(new PublicFurnitureEntry { id = p.id, gx = p.gx, gy = p.gy });
            }

            // 3) 정원에서 지내는 반려동물 (종류만. 호감도·이름·먹이 정보는 담지 않아요)
            if (shop.Data.pets != null)
                foreach (PetEntry pet in shop.Data.pets)
                {
                    if (pet == null || string.IsNullOrEmpty(pet.defId)) continue;
                    if (result.pets.Count >= MaxPets) break;
                    result.pets.Add(new PublicPetEntry { defId = pet.defId });
                }

            return result;
        }
    }
}
