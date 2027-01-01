using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 반려동물 돌보미: 데려오기, 먹이 주기, 정원과 방 사이 옮기기
    //  - 첫 친구는 무료, 그다음부터는 햇살이 들어요. 한 번 데려오면 떠나지 않아요.
    //  - 먹이를 주지 않아도, 오래 안 와도 친해진 만큼은 줄지 않아요.
    //  - 집에 들어가면 같이 들어오고, 나오면 문 앞으로 같이 나와요.
    //  - 산책에는 고른 한 친구만 같이 가고, 나머지는 정원에서 쉬어요.
    public class PetKeeper : MonoBehaviour
    {
        [Header("연결")]
        [SerializeField] private ShopKeeper keeper;
        [SerializeField] private PetCatalog catalog;
        [SerializeField] private HomeController home;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private WalkMap gardenMap;
        [SerializeField] private WalkMap roomMap;
        [SerializeField] private RoomFurniture furniture;
        [SerializeField] private Transform player;
        [SerializeField] private Transform room;

        private readonly List<Pet> pets = new List<Pet>();
        private readonly List<FurnitureField.Piece> found = new List<FurnitureField.Piece>();

        public PetCatalog Catalog { get { return catalog; } }
        public IList<Pet> Pets { get { return pets; } }
        public WalkMap Map { get { return strollMap != null ? strollMap : home.Inside ? roomMap : gardenMap; } }
        public Vector3 PlayerAt { get { return new Vector3(player.position.x, 0f, player.position.z); } }

        private WalkMap strollMap;          // 산책하는 동안의 지도

        /// <summary>산책할 때 따라 걷는 자리 (내 캐릭터의 왼쪽 앞)</summary>
        public Vector3 StrollSpot { get { return RestSpot ?? player.position - player.right * 0.62f + player.forward * 0.22f; } }

        /// <summary>앉아서 쉬는 동안 반려동물이 있을 자리 (쉬지 않으면 null)</summary>
        public Vector3? RestSpot { get; set; }

        /// <summary>산책 시작. buddy가 null이면 반려동물은 모두 정원에 남아요.</summary>
        public void BeginWalk(Pet buddy, WalkMap map, Vector3 at)
        {
            strollMap = map;
            foreach (Pet p in pets)
            {
                if (p == buddy) p.Stroll(true, at, 0f);
                else p.gameObject.SetActive(false);
            }
        }

        /// <summary>산책을 마치고 정원으로. 모두 문 둘레에서 맞아 줘요.</summary>
        public void EndWalk(Vector3 at)
        {
            strollMap = null;
            for (int i = 0; i < pets.Count; i++)
            {
                pets[i].gameObject.SetActive(true);
                float a = (150f + i * 55f) * Mathf.Deg2Rad;
                pets[i].Stroll(false, gardenMap.NearestFree(gardenMap.Clamp(at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.95f)), UnityEngine.Random.Range(0f, 360f));
            }
        }

        // ---------- 친구 정원 ----------

        private readonly List<Pet> guests = new List<Pet>();    // 친구의 반려동물 (저장하지 않아요)
        private bool visiting;
        private Vector3? guestDoor;

        /// <summary>친구 정원에 놀러 가요. 내 친구들은 정원을 지키고, 친구의 반려동물이 맞아 줘요. door는 비를 피할 집 문 앞이에요.</summary>
        public void BeginVisit(List<PublicPetEntry> list, int most, WalkMap map, Vector3 around, Vector3? door)
        {
            visiting = true;
            strollMap = map;
            guestDoor = door;
            foreach (Pet p in pets) p.gameObject.SetActive(false);
            foreach (PublicPetEntry e in list)
            {
                if (e == null || guests.Count >= most) continue;
                Pet g = Make(new PetEntry { defId = e.defId, color = e.color });
                if (g == null) continue;
                float a = (200f + guests.Count * 67f) * Mathf.Deg2Rad;
                g.Warp(map.NearestFree(map.Clamp(around + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.15f)), UnityEngine.Random.Range(130f, 230f));
                guests.Add(g);
            }
        }

        /// <summary>내 정원으로. 내 친구들이 문 둘레에서 맞아 줘요.</summary>
        public void EndVisit(Vector3 at)
        {
            foreach (Pet g in guests) if (g != null) { g.gameObject.SetActive(false); Destroy(g.gameObject); }
            guests.Clear();
            visiting = false;
            guestDoor = null;
            EndWalk(at);
        }

        /// <summary>놀러 간 정원에 반려동물이 있는지</summary>
        public bool HasGuests { get { return guests.Count > 0; } }

        /// <summary>친구의 반려동물 쓰다듬기</summary>
        public void Greet(Pet p)
        {
            AudioManager.Play(GardenSounds.VoiceOf(p));
            p.Cheer(catalog.heartSprite);
        }

        /// <summary>밭이나 가구를 놓는 중 (반려동물은 가만히 기다려요)</summary>
        public bool Quiet { get { return home.Decorating || editor.IsBusy; } }

        /// <summary>새 친구가 왔을 때</summary>
        public event Action<Pet> Adopted;
        /// <summary>먹이를 먹었을 때</summary>
        public event Action<Pet> Fed;

        private void OnEnable() { home.InsideChanged += OnHome; }
        private void OnDisable() { home.InsideChanged -= OnHome; }

        private void Start()
        {
            foreach (PetEntry e in keeper.Shop.Data.pets) Spawn(e);
            for (int i = 0; i < pets.Count; i++) pets[i].Warp(GardenSpot(i), UnityEngine.Random.Range(130f, 230f));
        }

        private Pet Spawn(PetEntry e)
        {
            Pet p = Make(e);
            if (p != null) pets.Add(p);
            return p;
        }

        /// <summary>정원 손님 한 마리를 만들어요 (GardenGuests). 내 반려동물이 아니라서 저장하지 않아요</summary>
        public Pet Host(PetDefinition def)
        {
            Pet p = Make(new PetEntry { defId = def.id }, def);
            if (p != null) p.Visitor = true;
            return p;
        }

        /// <summary>내 반려동물과 똑같은 모습을 하나 더 만들어요 (초원의 생일상). 저장하지 않아요</summary>
        public Pet Copy(PetEntry e)
        {
            Pet p = Make(new PetEntry { defId = e.defId, color = e.color });
            if (p != null) p.Visitor = true;
            return p;
        }

        private Pet Make(PetEntry e) { return Make(e, catalog.Find(e.defId)); }

        private Pet Make(PetEntry e, PetDefinition def)
        {
            if (def == null || def.model == null) return null;      // 목록에서 빠진 종류는 건너뛰어요 (저장은 그대로 남아요)
            Pet p = new GameObject("Pet_" + e.defId).AddComponent<Pet>();
            p.transform.SetParent(transform, false);
            p.Init(this, def, e, catalog.feedIcon);
            return p;
        }

        // ---------- 자리 ----------

        // 게임을 켰을 때: 내 캐릭터 둘레에 흩어져 있어요
        private Vector3 GardenSpot(int i)
        {
            float a = (100f + i * 75f) * Mathf.Deg2Rad;
            return gardenMap.NearestFree(gardenMap.Clamp(PlayerAt + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.3f));
        }

        private void OnHome()
        {
            for (int i = 0; i < pets.Count; i++)
            {
                Vector3 want = home.Inside
                    ? room.position + new Vector3(-0.9f + i * 0.75f, 0f, -0.2f - (i % 2) * 0.55f)
                    : home.House.DoorStand + new Vector3(-0.75f - i * 0.45f, 0f, -0.45f - (i % 2) * 0.35f);
                pets[i].Warp(Map.NearestFree(Map.Clamp(want)), home.Inside ? 135f : 180f);
            }
        }

        /// <summary>정원에 비가 와서 집 앞으로 피해야 하는지. door는 문 앞자리예요.</summary>
        public bool NeedsShelter(out Vector3 door)
        {
            if (visiting)
            {
                door = guestDoor ?? Vector3.zero;
                return GardenWeather.Raining && guestDoor.HasValue;
            }
            door = home.House.DoorStand;
            return GardenWeather.Raining && !home.Inside && home.House.Placed;
        }

        /// <summary>방에 놓인 침대·방석이나 장난감 중에서 다른 친구가 쓰지 않는 것</summary>
        public bool FindSpot(PetUse use, Pet who, out FurnitureField.Piece piece)
        {
            piece = null;
            if (!home.Inside) return false;
            found.Clear();
            foreach (FurnitureField.Piece p in furniture.All)
            {
                if (p.item.petUse != use) continue;
                bool taken = false;
                foreach (Pet o in pets) taken |= o != who && o.Spot == p;
                if (!taken) found.Add(p);
            }
            if (found.Count == 0) return false;
            piece = found[UnityEngine.Random.Range(0, found.Count)];
            return true;
        }

        // ---------- 누르기 ----------

        /// <summary>이 자리에서 눌리는 가장 앞의 친구</summary>
        public Pet Hit(Ray ray, out float distance)
        {
            Pet best = null;
            distance = float.MaxValue;
            foreach (Pet p in visiting ? guests : pets)
            {
                float d;
                if (p.Hit(ray, out d) && d < distance) { distance = d; best = p; }
            }
            return best;
        }

        // ---------- 이름 ----------

        /// <summary>직접 지은 이름. 없으면 "졸린 고양이" 같은 꾸밈말 이름</summary>
        public string NameOf(PetEntry e)
        {
            string mine = PetNames.Get(IndexOf(e), e.defId);
            return mine.Length > 0 ? mine : catalog.DisplayName(e);
        }

        /// <summary>이름을 바꿔요. 비워 두면 꾸밈말 이름으로 돌아가요.</summary>
        public void Rename(PetEntry e, string raw) { PetNames.Set(IndexOf(e), e.defId, raw); }

        private int IndexOf(PetEntry e) { return keeper.Shop.Data.pets.IndexOf(e); }

        // ---------- 데려오기 ----------

        public bool IsFull { get { return keeper.Shop.PetCount >= catalog.maxPets; } }
        public int CostOf(PetDefinition def) { return catalog.CostFor(def, keeper.Shop.PetCount); }

        /// <summary>새 친구를 데려와요. myName은 직접 지은 이름 (없으면 null). 자리가 없거나 햇살이 모자라면 아무것도 줄지 않고 null.</summary>
        public Pet TryAdopt(PetDefinition def, int color, int nameIndex, string myName)
        {
            if (def == null || IsFull) return null;
            int cost = CostOf(def);
            if (cost > 0 && !Sunshine.TrySpend(cost)) return null;
            PetEntry e = keeper.Shop.AddPet(def.id, nameIndex, color);
            Rename(e, myName);
            List<string> met = ProgressStore.Data.metPets;
            if (met != null && !met.Contains(def.id)) met.Add(def.id);      // 도감
            ProgressStore.Save();

            Pet p = Spawn(e);
            if (p == null) return null;
            Vector3 at = PlayerAt + new Vector3(0.7f, 0f, -0.35f);
            p.Warp(Map.NearestFree(Map.Clamp(at)), 180f);
            if (Adopted != null) Adopted(p);
            return p;
        }

        // ---------- 먹이 ----------

        public bool IsHungry(PetEntry e) { return catalog.IsFeedReady(e); }

        /// <summary>머리 위에 밥그릇을 띄울지 (쉬어 가는 중이거나 무언가 놓는 중에는 숨겨요)</summary>
        public bool ShowsHunger(PetEntry e) { return !RestMode.On && !Quiet && !visiting && IsHungry(e); }

        /// <summary>얼마나 친한지 (0~1)</summary>
        public float Closeness(PetEntry e) { return Mathf.Clamp01((float)e.affinity / Mathf.Max(1, catalog.affinityMax)); }

        /// <summary>먹이 주기 (무료). reward는 가장 친해져서 처음 받은 햇살 선물이에요.</summary>
        public bool Feed(Pet p, out int reward)
        {
            reward = 0;
            PetEntry e = p.Entry;
            if (!IsHungry(e)) return false;
            e.lastFedTicks = DateTime.UtcNow.Ticks;
            reward = Closer(e, catalog.feedGain);
            Enjoy(p);
            return true;
        }

        // 조금 더 친해져요. 가장 친해지는 순간에는 햇살 선물을 돌려줘요 (친구마다 한 번)
        private int Closer(PetEntry e, int gain)
        {
            e.affinity = Mathf.Clamp(e.affinity + Mathf.Max(0, gain), 0, Mathf.Max(1, catalog.affinityMax));
            if (e.affinity < catalog.affinityMax || e.rewarded) return 0;
            e.rewarded = true;
            Sunshine.Add(catalog.affinityReward);
            return catalog.affinityReward;
        }

        private void Enjoy(Pet p)
        {
            ProgressStore.Save();
            p.Eat();
            p.Cheer(catalog.heartSprite);
            if (Fed != null) Fed(p);
        }

        // ---------- 수확물 간식 ----------

        private static string Today { get { return DateTime.Now.ToString("yyyy-MM-dd"); } }

        /// <summary>오늘 수확물 간식을 아직 안 먹었는지</summary>
        public bool WantsTreat(PetEntry e) { return e.treatDay != Today; }

        /// <summary>이 친구가 아주 좋아하는 간식인지</summary>
        public static bool Loves(string petId, string itemId)
        {
            switch (petId)
            {
                case "cat": return itemId == "pumpkin";
                case "dog": return itemId == "strawberry";
                case "rabbit": return itemId == "carrot";
                case "duck": return itemId == "corn";
                default: return false;
            }
        }

        /// <summary>수확물 하나를 간식으로 줘요 (친구마다 하루 한 번). 수확물은 부른 쪽에서 써요. 돌려주는 값은 Feed의 reward와 같아요.</summary>
        public int Treat(Pet p, string itemId)
        {
            p.Entry.treatDay = Today;
            int reward = Closer(p.Entry, Loves(p.Definition.id, itemId) ? catalog.favoriteGain : catalog.treatGain);
            Enjoy(p);
            WishNotes.Tell("treat");
            return reward;
        }
    }
}
