// =============================================================
// Inventory.cs
// 씨앗과 수확물의 수량을 더하고 빼는 "창고 관리자"입니다. (화면 없음)
//
// 수량이 바뀔 때마다 Changed 이벤트로 알려 주니, 화면(UI)은 그걸 보고 다시 그리면 돼요.
// =============================================================
using System;
using System.Collections.Generic;

namespace MindGarden
{
    public class Inventory
    {
        private readonly InventoryData data;

        /// <summary>수량이 바뀔 때마다 알려 줍니다.</summary>
        public event Action Changed;

        public InventoryData Data { get { return data; } }
        public IReadOnlyList<ItemCount> Seeds { get { return data.seeds; } }
        public IReadOnlyList<ItemCount> Items { get { return data.items; } }

        public Inventory(InventoryData source)
        {
            data = source ?? new InventoryData();
            if (data.seeds == null) data.seeds = new List<ItemCount>();
            if (data.items == null) data.items = new List<ItemCount>();
        }

        // ---------- 씨앗 ----------
        public int GetSeeds(string plantId) { return Get(data.seeds, plantId); }

        public void AddSeeds(string plantId, int amount)
        {
            if (Add(data.seeds, plantId, amount)) Changed?.Invoke();
        }

        /// <summary>씨앗 1개를 씁니다. 없으면 false.</summary>
        public bool TrySpendSeed(string plantId)
        {
            if (Get(data.seeds, plantId) <= 0) return false;
            Add(data.seeds, plantId, -1);
            Changed?.Invoke();
            return true;
        }

        public int TotalSeeds()
        {
            int sum = 0;
            foreach (ItemCount c in data.seeds) sum += Math.Max(0, c.count);
            return sum;
        }

        // ---------- 수확물 ----------
        public int GetItem(string itemId) { return Get(data.items, itemId); }

        public void AddItem(string itemId, int amount)
        {
            if (Add(data.items, itemId, amount)) Changed?.Invoke();
        }

        /// <summary>수확물을 amount개 씁니다. 모자라면 아무것도 줄지 않고 false.</summary>
        public bool TrySpendItem(string itemId, int amount)
        {
            if (amount <= 0 || Get(data.items, itemId) < amount) return false;
            Add(data.items, itemId, -amount);
            Changed?.Invoke();
            return true;
        }

        // ---------- 내부 도우미 ----------
        private static int Get(List<ItemCount> list, string id)
        {
            foreach (ItemCount c in list)
                if (c.id == id) return c.count;
            return 0;
        }

        private static bool Add(List<ItemCount> list, string id, int amount)
        {
            if (string.IsNullOrEmpty(id) || amount == 0) return false;

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].id != id) continue;
                list[i].count += amount;
                if (list[i].count <= 0) list.RemoveAt(i);   // 0개가 되면 목록에서 뺍니다
                return true;
            }

            if (amount > 0) list.Add(new ItemCount { id = id, count = amount });
            return true;
        }
    }
}
