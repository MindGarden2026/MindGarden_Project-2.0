using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 몽이의 겉모습. 모자와 옷은 뼈대에 붙어 있고, 고른 것만 켜요 (장면 만들기의 DressMongi).
    //  - 조각 이름은 상점 아이템의 Model Part와 같아요: "Hat_Straw", "Neck_Check".
    //  - 스카프는 매듭이 따로 흔들려서 "Neck_Check__Knot"처럼 나뉘어 있어요.
    //  - 처음 노란 스카프는 몽이 모델에 들어 있는 것을 그대로 써요 ("Neck_Scarf").
    public class MongiLook : MonoBehaviour
    {
        [SerializeField] private ShopKeeper keeper;
        [Tooltip("켜면 저장된 모습을 자동으로 따라가요")]
        [SerializeField] private bool followShop = true;

        private const string FirstScarf = "Neck_Scarf";

        private class Part
        {
            public GameObject go;
            public string key;
        }

        private List<Part> parts;
        private readonly HashSet<string> on = new HashSet<string>();
        private PlayerShop shop;

        private void Start()
        {
            if (!followShop || keeper == null) return;
            shop = keeper.Shop;
            shop.Changed += FollowShop;
            FollowShop();
        }

        private void OnDestroy()
        {
            if (shop != null) shop.Changed -= FollowShop;
        }

        private void FollowShop()
        {
            if (shop != null) Show(shop.GetMongi);
        }

        /// <summary>부위마다 무엇을 보여 줄지 정해요 (null이면 비워요)</summary>
        public void Show(Func<MongiSlot, ShopItem> pick)
        {
            Collect();
            on.Clear();
            foreach (MongiSlot s in PlayerShop.MongiSlots)
            {
                ShopItem item = pick(s);
                if (item != null && !string.IsNullOrEmpty(item.modelPart)) on.Add(item.modelPart);
            }
            foreach (Part p in parts)
            {
                bool show = on.Contains(p.key);
                if (p.go.activeSelf != show) p.go.SetActive(show);
            }
        }

        private void Collect()
        {
            if (parts != null) return;
            parts = new List<Part>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                string name = r.gameObject.name;
                if (name == "Scarf") { parts.Add(new Part { go = r.gameObject, key = FirstScarf }); continue; }
                if (!IsWear(name)) continue;
                int cut = name.IndexOf("__");
                parts.Add(new Part { go = r.gameObject, key = cut < 0 ? name : name.Substring(0, cut) });
            }
        }

        private static bool IsWear(string name)
        {
            foreach (MongiSlot s in PlayerShop.MongiSlots) if (name.StartsWith(s + "_")) return true;
            return false;
        }
    }
}
