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
    //  - 품이 넓은 옷을 입으면 팔이 옷 속에 묻히지 않게, 동작 위에 팔만 조금 벌려 줘요 (LateUpdate).
    //    물 주기, 앉기, 손 흔들기보다 먼저 해야 해서 실행 순서를 앞당겼어요.
    [DefaultExecutionOrder(-50)]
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
        private Transform body, upperL, lowerL, upperR, lowerR;
        private float armRoom = 20f;        // 팔과 몸 사이의 가장 좁은 각도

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
            ShopItem top = pick(AvatarSlot.Top);
            armRoom = ArmRoom(top != null ? top.modelPart : null);
            Add(top, "");
            Add(pick(AvatarSlot.Hair), tuck ? "_Hat" : "");
            Add(pick(AvatarSlot.Face), "");
            Add(hat, "");
            if (!handHidden) Add(pick(AvatarSlot.Hand), "");
            foreach (Part p in parts) p.go.SetActive(on.Contains(p.key));

            Paint(skins, pick(AvatarSlot.Skin));
            Paint(hairs, pick(AvatarSlot.HairColor));
        }

        // 옷의 품에 맞춘 각도예요. 새 옷을 넣을 때 품이 넓으면 여기에 더해 주세요
        private static float ArmRoom(string part)
        {
            switch (part)
            {
                case "Top_Coat":
                case "Top_Rain": return 37f;
                case "Top_Hanbok":
                case "Top_Hoodie": return 33f;
                case "Top_Knit":
                case "Top_Mongi": return 32f;
                case "Top_Dress":
                case "Top_Pajama": return 31f;
                case "Top_Apron": return 30f;
                case "Top_Overalls": return 27f;
                default: return 21f;
            }
        }

        private void LateUpdate()
        {
            if (parts == null) return;
            if (body == null)
            {
                Animator a = GetComponentInChildren<Animator>();
                if (a == null || !a.isHuman) return;
                body = a.transform;
                upperL = a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                lowerL = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                upperR = a.GetBoneTransform(HumanBodyBones.RightUpperArm);
                lowerR = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
            }
            Open(upperL, lowerL, -1f);
            Open(upperR, lowerR, 1f);
        }

        // 팔이 정한 각도보다 몸에 붙어 있을 때만, 모자란 만큼 바깥으로 돌려요. side: 왼팔 -1, 오른팔 1
        private void Open(Transform upper, Transform lower, float side)
        {
            if (upper == null || lower == null) return;
            Vector3 d = body.InverseTransformDirection(lower.position - upper.position).normalized;
            float down = Mathf.Clamp01(-d.y * 2f);      // 팔을 들수록 덜 벌려요
            float now = Mathf.Atan2(d.x * side, Mathf.Max(0.01f, -d.y)) * Mathf.Rad2Deg;
            float more = Mathf.Min(armRoom - now, 40f) * down;
            if (more > 0.1f) upper.Rotate(body.forward, more * side, Space.World);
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
