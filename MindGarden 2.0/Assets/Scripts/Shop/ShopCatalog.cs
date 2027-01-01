// =============================================================
// ShopCatalog.cs
// 상점에 올라간 모든 아이템 목록입니다. (ScriptableObject, Assets/Data/Shop/ShopCatalog)
// 새 아이템을 추가하려면 Items 목록에 새 ShopItem 파일을 끌어다 넣으세요.
// =============================================================
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    [CreateAssetMenu(menuName = "MindGarden/상점 목록", fileName = "ShopCatalog")]
    public class ShopCatalog : ScriptableObject
    {
        public ShopItem[] items;

        public ShopItem Find(string id)
        {
            if (items == null || string.IsNullOrEmpty(id)) return null;
            foreach (ShopItem item in items)
                if (item != null && item.id == id) return item;
            return null;
        }

        /// <summary>한 부위의 캐릭터 아이템들을 순서대로 돌려줍니다.</summary>
        public List<ShopItem> GetAvatarItems(AvatarSlot slot)
        {
            List<ShopItem> list = new List<ShopItem>();
            if (items == null) return list;

            foreach (ShopItem item in items)
                if (item != null && item.kind == ShopItemKind.Avatar && item.slot == slot) list.Add(item);

            list.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            return list;
        }

        /// <summary>한 부위의 몽이 아이템들을 순서대로 돌려줍니다.</summary>
        public List<ShopItem> GetMongiItems(MongiSlot slot)
        {
            List<ShopItem> list = new List<ShopItem>();
            if (items == null) return list;

            foreach (ShopItem item in items)
                if (item != null && item.kind == ShopItemKind.Mongi && item.mongiSlot == slot) list.Add(item);

            list.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            return list;
        }

        /// <summary>방(집 안) 가구 아이템들을 순서대로 돌려줍니다.</summary>
        public List<ShopItem> GetRoomFurniture()
        {
            List<ShopItem> list = new List<ShopItem>();
            if (items == null) return list;

            foreach (ShopItem item in items)
                if (item != null && item.kind == ShopItemKind.RoomFurniture) list.Add(item);

            list.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            return list;
        }

        /// <summary>벽지나 바닥을 순서대로 돌려줍니다.</summary>
        public List<ShopItem> GetSurfaces(ShopItemKind kind)
        {
            List<ShopItem> list = new List<ShopItem>();
            if (items == null) return list;

            foreach (ShopItem item in items)
                if (item != null && item.kind == kind) list.Add(item);

            list.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            return list;
        }

        /// <summary>가구 아이템들을 순서대로 돌려줍니다.</summary>
        public List<ShopItem> GetFurniture()
        {
            List<ShopItem> list = new List<ShopItem>();
            if (items == null) return list;

            foreach (ShopItem item in items)
                if (item != null && item.kind == ShopItemKind.Furniture) list.Add(item);

            list.Sort((a, b) => a.sortOrder.CompareTo(b.sortOrder));
            return list;
        }
    }
}
