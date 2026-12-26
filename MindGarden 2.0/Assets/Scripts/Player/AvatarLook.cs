using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 내 캐릭터의 겉모습. 모델 안에 머리·옷·모자가 모두 들어 있고, 고른 것만 켜요.
    //  - 조각 이름: "Top_Coat", "Hair_Bob"처럼 상점 아이템의 Model Part와 같아요.
    //  - 이름 뒤의 "__Skin"은 피부색, "__Hair"는 머리 색을 따라가요.
    //  - "Hair_Bob_Hat"은 큰 모자를 썼을 때 쓰는, 모자 안에 쏙 들어가는 머리예요.
    //  - 정원 캐릭터는 저장된 모습을 스스로 따라가고(Follow Shop), 꾸미기 화면의 캐릭터는 AvatarUI가 정해 줘요.
    public class AvatarLook : MonoBehaviour
    {
        [SerializeField] private ShopKeeper keeper;
        [Tooltip("켜면 저장된 모습을 자동으로 따라가요")]
        [SerializeField] private bool followShop = true;

        private class Part
        {
            public GameObject go;
            public string key;
        }

        private List<Part> parts;
        private readonly List<Renderer> skins = new List<Renderer>();
        private readonly List<Renderer> hairs = new List<Renderer>();
        private readonly HashSet<string> on = new HashSet<string>();
        private PlayerShop shop;
        private bool handHidden;

        /// <summary>물을 주거나 수확하는 동안 손에 든 것을 잠깐 치워요</summary>
        public bool HandHidden
        {
            get { return handHidden; }
            set
            {
                if (handHidden == value) return;
                handHidden = value;
                if (followShop) FollowShop();
            }
        }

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
            if (shop != null) Show(shop.GetEquipped);
        }

        /// <summary>부위마다 무엇을 보여 줄지 정해요 (null이면 비워요)</summary>
        public void Show(Func<AvatarSlot, ShopItem> pick)
        {
            Collect();
            ShopItem hat = pick(AvatarSlot.Hat);
            bool tuck = hat != null && hat.coversHair;

            on.Clear();
            on.Add("Base");
            Add(pick(AvatarSlot.Top), "");
            Add(pick(AvatarSlot.Hair), tuck ? "_Hat" : "");
            Add(pick(AvatarSlot.Face), "");
            Add(hat, "");
            if (!handHidden) Add(pick(AvatarSlot.Hand), "");
            foreach (Part p in parts) p.go.SetActive(on.Contains(p.key));

            Paint(skins, pick(AvatarSlot.Skin));
            Paint(hairs, pick(AvatarSlot.HairColor));
        }

        private void Add(ShopItem item, string tail)
        {
            if (item != null && !string.IsNullOrEmpty(item.modelPart)) on.Add(item.modelPart + tail);
        }

        private static void Paint(List<Renderer> list, ShopItem item)
        {
            if (item == null || item.colorMaterial == null) return;
            foreach (Renderer r in list) r.sharedMaterial = item.colorMaterial;
        }

        private void Collect()
        {
            if (parts != null) return;
            parts = new List<Part>();
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string name = r.gameObject.name;
                int cut = name.IndexOf("__");
                parts.Add(new Part { go = r.gameObject, key = cut < 0 ? name : name.Substring(0, cut) });
                if (name.EndsWith("__Skin")) skins.Add(r);
                else if (name.EndsWith("__Hair")) hairs.Add(r);
            }
        }
    }
}
