using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    /// <summary>정원지기(운영자)가 주는 선물 한 가지. type은 sun(햇살), seed(씨앗), item(수확물), shop(가구와 옷)</summary>
    [Serializable]
    public class GiftPart
    {
        public string type, id;
        public int count;
    }

    // 정원지기의 선물을 정원에 넣는 곳
    //  - 소식에 붙은 선물(모두에게)과 우편함으로 온 선물(한 사람에게)이 같이 써요.
    //  - 받은 기록은 정원 저장(ProgressData.takenGifts)에 함께 남아서, 같은 정원에서는 한 번만 받아요.
    //  - 개수의 한도는 여기서도 한 번 더 지켜요 (server/web/news/gifts.js, server/firestore.rules와 같아요).
    public class GiftBox : MonoBehaviour
    {
        [SerializeField] private ShopKeeper keeper;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private Sprite sunSprite;

        public const int MostParts = 3;
        private const int MostSun = 500, MostItems = 20, MostFurniture = 5;

        // ---------- 받은 기록 ----------

        public static string NewsKey(string id) { return "news:" + id; }
        public static string CareKey(string id) { return "care:" + id; }
        public static bool Taken(string key) { return ProgressStore.Data.takenGifts.Contains(key); }

        // ---------- 무엇인지 ----------

        /// <summary>지금 게임이 모두 아는 선물인지. 새 버전에서 생긴 물건이 있으면 게임을 새로 받은 뒤에 열 수 있어요</summary>
        public bool Knows(GiftPart[] parts)
        {
            if (parts == null || parts.Length == 0) return false;
            foreach (GiftPart g in parts) if (g == null || PictureOf(g) == null) return false;
            return true;
        }

        public Sprite PictureOf(GiftPart g)
        {
            PlantData p;
            ShopItem s;
            switch (g.type)
            {
                case "sun": return sunSprite;
                case "seed": p = plants.TypeOf(g.id); return p != null ? p.GetSeedSprite() : null;
                case "item": p = plants.TypeOfItem(g.id); return p != null ? p.GetHarvestSprite() : null;
                case "shop": s = keeper.Catalog.Find(g.id); return s != null ? s.IconOrLayer : null;
                default: return null;
            }
        }

        public string NameOf(GiftPart g)
        {
            int n = CountOf(g);
            switch (g.type)
            {
                case "sun": return "햇살 " + n;
                case "seed": return plants.TypeOf(g.id).displayName + " 씨앗 " + n;
                case "item": return plants.TypeOfItem(g.id).harvestItemName + " " + n;
                default: return keeper.Catalog.Find(g.id).displayName + (n > 1 ? " " + n : "");
            }
        }

        private int CountOf(GiftPart g)
        {
            if (g.type == "sun") return Mathf.Clamp(g.count, 1, MostSun);
            if (g.type != "shop") return Mathf.Clamp(g.count, 1, MostItems);
            return IsFurniture(keeper.Catalog.Find(g.id)) ? Mathf.Clamp(g.count, 1, MostFurniture) : 1;
        }

        private static bool IsFurniture(ShopItem s) { return s.kind == ShopItemKind.Furniture || s.kind == ShopItemKind.RoomFurniture; }

        // ---------- 넣기 ----------

        /// <summary>선물을 정원에 넣고 받은 기록과 함께 한 번에 저장해요. 어디에 넣었는지 적은 글을 돌려줘요. 이미 받았거나 모르는 선물이면 null</summary>
        public string Give(string key, GiftPart[] parts)
        {
            if (!Knows(parts) || Taken(key)) return null;
            bool sun = false, seed = false, item = false, wear = false, outside = false, inside = false;
            int swapped = 0;
            for (int i = 0; i < Mathf.Min(parts.Length, MostParts); i++)
            {
                GiftPart g = parts[i];
                int n = CountOf(g);
                if (g.type == "sun") { Sunshine.Add(n); sun = true; continue; }
                if (g.type == "seed") { plants.Seeds.AddSeeds(g.id, n); seed = true; continue; }
                if (g.type == "item") { plants.Seeds.AddItem(g.id, n); item = true; continue; }
                ShopItem s = keeper.Catalog.Find(g.id);
                if (IsFurniture(s))
                {
                    keeper.Shop.AddFurniture(s, n);
                    if (s.kind == ShopItemKind.Furniture) outside = true; else inside = true;
                }
                else if (keeper.Shop.AddOwned(s))
                {
                    if (s.kind == ShopItemKind.Avatar || s.kind == ShopItemKind.Mongi) wear = true; else inside = true;
                }
                else
                {
                    // 이미 가진 옷이나 벽지는 같은 값의 햇살로 바꿔 줘요
                    Sunshine.Add(s.price);
                    swapped += s.price;
                }
            }
            ProgressStore.Data.takenGifts.Add(key);
            ProgressStore.Save();
            AudioManager.Play(SfxId.Harvest);

            List<string> lines = new List<string>();
            if (sun) lines.Add("햇살은 바로 더했어요.");
            if (seed) lines.Add("씨앗은 밭에 심을 때 고를 수 있어요.");
            if (item) lines.Add("수확물은 [바구니]에 넣었어요.");
            if (wear) lines.Add("옷과 소품은 [꾸미기]에서 입어 봐요.");
            if (outside) lines.Add("정원 가구는 [정원 가꾸기]에서 놓아 봐요.");
            if (inside) lines.Add("방에 쓰는 것은 집 안의 [방 꾸미기]에 있어요.");
            if (swapped > 0) lines.Add("이미 가진 것은 햇살 " + swapped + "만큼으로 바꿔 드렸어요.");
            return string.Join("\n", lines);
        }
    }
}
