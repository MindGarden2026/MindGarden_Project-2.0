using UnityEngine;

namespace MindGarden
{
    // 상점 목록과 "내가 가진 것"을 이어 주는 창구. 방 가구가 먼저 쓰고, 정원 가구와 캐릭터 꾸미기도 같이 쓸 거예요.
    public class ShopKeeper : MonoBehaviour
    {
        [SerializeField] private ShopCatalog catalog;

        private PlayerShop shop;

        public ShopCatalog Catalog { get { return catalog; } }

        /// <summary>내가 가진 것. 처음 부를 때 기본 지급도 같이 해요.</summary>
        public PlayerShop Shop
        {
            get
            {
                if (shop == null)
                {
                    shop = new PlayerShop(ProgressStore.Data.shop, catalog);
                    ProgressStore.Data.shop = shop.Data;
                }
                return shop;
            }
        }

        /// <summary>햇살로 가구를 1개 사요. 햇살이 모자라면 아무것도 줄지 않고 false.</summary>
        public bool TryBuyFurniture(ShopItem item)
        {
            if (item == null || item.price <= 0 || !Sunshine.TrySpend(item.price)) return false;
            Shop.AddFurniture(item, 1);
            ProgressStore.Save();
            return true;
        }
    }
}
