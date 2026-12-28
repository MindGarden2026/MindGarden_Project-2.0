using UnityEngine;

namespace MindGarden
{
    // 상점 목록과 "내가 가진 것"을 이어 주는 창구. 방 가구, 정원 가구, 캐릭터 꾸미기가 같이 써요.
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
            AudioManager.Play(SfxId.Buy);
            ProgressStore.Save();
            return true;
        }

        /// <summary>햇살로 옷·머리·모자를 사요. 햇살이 모자라거나 이미 있으면 아무것도 줄지 않고 false.</summary>
        public bool TryBuyAvatar(ShopItem item)
        {
            if (item == null || Shop.IsOwned(item.id) || item.price <= 0 || !Sunshine.TrySpend(item.price)) return false;
            Shop.AddOwned(item);
            AudioManager.Play(SfxId.Buy);
            ProgressStore.Save();
            return true;
        }

        /// <summary>햇살로 벽지나 바닥을 사서 바로 써요. 햇살이 모자라거나 이미 있으면 아무것도 줄지 않고 false.</summary>
        public bool TryBuySurface(ShopItem item)
        {
            if (item == null || Shop.HasSurface(item) || !Sunshine.TrySpend(item.price)) return false;
            Shop.AddOwned(item);
            Shop.SetSurface(item);
            AudioManager.Play(SfxId.Buy);
            ProgressStore.Save();
            return true;
        }

        /// <summary>가진 벽지나 바닥으로 바꿔요</summary>
        public bool UseSurface(ShopItem item)
        {
            if (!Shop.SetSurface(item)) return false;
            ProgressStore.Save();
            AudioManager.Play(SfxId.FurniturePlace);
            return true;
        }

        /// <summary>가진 것을 입어요</summary>
        public void Wear(ShopItem item)
        {
            if (!Shop.Equip(item)) return;
            ProgressStore.Save();
            AudioManager.Play(SfxId.Equip);
        }

        /// <summary>벗어요 (얼굴·모자·손에 든 것만)</summary>
        public void TakeOff(AvatarSlot slot)
        {
            if (!Shop.Unequip(slot)) return;
            ProgressStore.Save();
            AudioManager.Play(SfxId.Equip);
        }
    }
}
