using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 몽이의 부탁: 하루에 세 가지, 더 하고 싶으면 다섯 가지까지
    //  - 안 해도 잃는 것이 없어요. 날이 바뀌면 새 부탁이 와요. 하던 부탁은 다음 날에도 이어서 할 수 있어요.
    //  - 지금 할 수 있는 것만 부탁해요 (Can). 한 번 나온 부탁은 일주일 동안 다시 나오지 않아요.
    //  - 하루 셋을 모두 들어준 날이 세 번 모일 때마다 몽이가 아껴 둔 특별한 씨앗을 줘요 (비나 눈을 못 만나도 만날 수 있게).
    public class MongiWishes : MonoBehaviour
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private ShopKeeper keeper;
        [SerializeField] private HomeController home;
        [SerializeField] private GardenDecorEditor gardenDecor;
        [SerializeField] private AvatarUI avatar;
        [SerializeField] private GuestbookUI book;
        [SerializeField] private SeedPickerUI messages;

        private const int PerDay = 3, MostPerDay = 5, SetsForSeed = 3, RememberDays = 7;

        /// <summary>부탁이 바뀌었을 때 (새 날, 진행, 다 함)</summary>
        public event Action Changed;

        private float tick, tellIn;
        private string looks;       // 꾸미기 전후를 견줄 모습
        private int roomCount, gardenCount;
        private bool petCounted;

        public List<WishSave> Today { get { return ProgressStore.Data.wishes; } }
        /// <summary>몽이가 부탁할 수 있는 때인지 (튜토리얼을 마친 뒤)</summary>
        public bool CanTalk { get { return !TutorialState.Running && !TutorialState.Due; } }
        public bool Fresh { get { return ProgressStore.Data.wishFresh; } }

        public static string Day { get { return DateTime.Now.ToString("yyyy-MM-dd"); } }

        // ---------- 물어보기 ----------

        public static bool IsReady(WishSave w)
        {
            WishInfo i = WishBook.Find(w.id);
            return i != null && !w.done && i.group != WishGroup.Give && w.count >= i.count;
        }

        /// <summary>나눠 달라는 부탁에서 가진 개수</summary>
        public int Have(WishInfo i) { return plants.Seeds.GetItem(i.Item); }

        public bool AnyReady { get { return Today.Exists(IsReady); } }
        public bool AnyLeft { get { return Today.Exists(w => !w.done); } }
        public int DoneCount { get { return Today.FindAll(w => w.done).Count; } }
        /// <summary>오늘 부탁을 모두 들어줬고, 더 들어 볼 수 있는지</summary>
        public bool CanAsk { get { return Today.Count > 0 && !AnyLeft && Today.Count < MostPerDay; } }

        // ---------- 부탁 정하기 ----------

        private void Start() { Remember(); }

        private void CheckDay()
        {
            ProgressData d = ProgressStore.Data;
            string today = Day;
            if (d.wishDay == today || !CanTalk) return;
            // 휴대폰 시계를 뒤로 돌려도 새 부탁이 쏟아지지 않아요
            if (!string.IsNullOrEmpty(d.wishDay) && string.CompareOrdinal(today, d.wishDay) < 0) return;
            bool first = string.IsNullOrEmpty(d.wishDay);
            d.wishDay = today;
            d.wishes.RemoveAll(w => w == null || w.done || w.count <= 0 || WishBook.Find(w.id) == null);     // 하던 것만 남겨요
            if (d.wishes.Count > PerDay) d.wishes.RemoveRange(PerDay, d.wishes.Count - PerDay);
            string old = DateTime.Now.AddDays(-RememberDays).ToString("yyyy-MM-dd");
            d.wishSeen.RemoveAll(s => s == null || string.CompareOrdinal(s, old) <= 0);
            if (first) foreach (string id in WishBook.First) Add(WishBook.Find(id));
            while (d.wishes.Count < PerDay && Add(Pick())) { }
            d.wishFresh = true;
            ProgressStore.Save();
            if (Changed != null) Changed();
        }

        private bool Add(WishInfo i)
        {
            if (i == null) return false;
            ProgressData d = ProgressStore.Data;
            d.wishes.Add(new WishSave { id = i.id, say = UnityEngine.Random.Range(0, i.says.Length) });
            d.wishSeen.Add(Day + " " + i.id);
            return true;
        }

        // 오늘 나온 것과 다른 종류에서 골라요. 마땅한 것이 없으면 조금씩 너그럽게 골라요
        private WishInfo Pick()
        {
            ProgressData d = ProgressStore.Data;
            for (int loose = 0; loose < 3; loose++)
            {
                Dictionary<WishGroup, List<WishInfo>> by = new Dictionary<WishGroup, List<WishInfo>>();
                foreach (WishInfo i in WishBook.All)
                {
                    if (d.wishes.Exists(w => w.id == i.id)) continue;
                    if (loose < 1 && d.wishes.Exists(w => { WishInfo o = WishBook.Find(w.id); return o != null && !w.done && o.group == i.group; })) continue;
                    if (loose < 2 && d.wishSeen.Exists(s => s.EndsWith(" " + i.id, StringComparison.Ordinal))) continue;
                    if (!Can(i)) continue;
                    if (!by.ContainsKey(i.group)) by[i.group] = new List<WishInfo>();
                    by[i.group].Add(i);
                }
                if (by.Count == 0) continue;
                // 종류를 먼저 고르고 그 안에서 하나. 밭일과 산책, 나누기가 조금 더 자주 나와요
                float all = 0f;
                foreach (WishGroup g in by.Keys) all += Weight(g);
                float r = UnityEngine.Random.value * all;
                List<WishInfo> list = null;
                foreach (KeyValuePair<WishGroup, List<WishInfo>> kv in by)
                {
                    list = kv.Value;
                    r -= Weight(kv.Key);
                    if (r <= 0f) break;
                }
                return list[UnityEngine.Random.Range(0, list.Count)];
            }
            return null;
        }

        private static float Weight(WishGroup g)
        {
            return g == WishGroup.Garden || g == WishGroup.Give || g == WishGroup.Walk ? 1.6f : g == WishGroup.Friend ? 0.7f : 1f;
        }

        // 지금 할 수 있는 부탁인지
        private bool Can(WishInfo i)
        {
            string n = i.need;
            PlayerShop shop = keeper.Shop;
            if (n.StartsWith("Met:", StringComparison.Ordinal)) return ProgressStore.Data.metPlants.Contains(n.Substring(4));
            switch (n)
            {
                case "Pet": return pets.Pets.Count > 0;
                case "Pets": return pets.Pets.Count > 1;
                case "Friend": return ServerConfig.UseServer && FriendServer.Instance.GetFriends().Count > 0;
                case "Fresh": return Array.Exists(plants.Types, p => p != null && p.seedPrice > 0 && !ProgressStore.Data.metPlants.Contains(p.id));
                case "Rain": return GardenWeather.Raining;
                case "Snow": return GardenWeather.Id == EnvironmentId.Snow;
                case "SpareRoom": return Array.Exists(keeper.Catalog.items, x => x != null && x.kind == ShopItemKind.RoomFurniture && shop.FurnitureAvailable(x.id) > 0);
                case "SpareGarden": return Array.Exists(keeper.Catalog.items, x => x != null && x.kind == ShopItemKind.Furniture && shop.FurnitureAvailable(x.id) > 0);
                case "Walls": return Array.FindAll(keeper.Catalog.items, x => x != null && x.kind == ShopItemKind.Wallpaper && shop.HasSurface(x)).Length > 1;
                case "Floors": return Array.FindAll(keeper.Catalog.items, x => x != null && x.kind == ShopItemKind.Floor && shop.HasSurface(x)).Length > 1;
            }
            return true;
        }

        // ---------- 창에서 부르는 것 ----------

        public void Seen()
        {
            if (!ProgressStore.Data.wishFresh) return;
            ProgressStore.Data.wishFresh = false;
            ProgressStore.Save();
        }

        /// <summary>다른 부탁으로 바꿔요</summary>
        public void Swap(WishSave w)
        {
            int at = Today.IndexOf(w);
            WishInfo next = Pick();
            if (at < 0 || w.done || next == null || !Add(next)) return;
            WishSave added = Today[Today.Count - 1];
            Today.RemoveAt(Today.Count - 1);
            Today[at] = added;
            ProgressStore.Save();
            if (Changed != null) Changed();
        }

        /// <summary>하나 더 들어 봐요</summary>
        public void AskMore()
        {
            if (!CanAsk || !Add(Pick())) return;
            ProgressStore.Save();
            if (Changed != null) Changed();
        }

        /// <summary>다 들어준 부탁의 햇살을 받아요. 나눠 달라는 부탁이면 수확물을 먼저 건네요. seed: 몽이가 준 특별한 씨앗 (없으면 null)</summary>
        public bool Finish(WishSave w, out PlantData seed)
        {
            seed = null;
            WishInfo i = WishBook.Find(w.id);
            if (i == null || w.done) return false;
            if (i.group == WishGroup.Give ? !plants.Seeds.TrySpendItem(i.Item, i.count) : w.count < i.count) return false;
            w.done = true;
            Sunshine.Add(i.sun);
            ProgressData d = ProgressStore.Data;
            if (DoneCount == PerDay && ++d.wishSets % SetsForSeed == 0)
            {
                seed = RareSeeds.ForGift(plants.Types);
                if (seed != null) RareSeeds.Keep(plants.Seeds, seed);
            }
            ProgressStore.Save();
            AudioManager.Play(SfxId.Wish);
            if (Changed != null) Changed();
            return true;
        }

        // ---------- 세기 ----------

        private void Tell(string what) { Count(what, null); }

        private void Count(string what, string kind)
        {
            bool moved = false;
            foreach (WishSave w in Today)
            {
                if (w == null || w.done) continue;
                WishInfo i = WishBook.Find(w.id);
                if (i == null || i.watch != what || w.count >= i.count) continue;
                if (kind != null)
                {
                    if (w.kinds.Contains(kind)) continue;
                    w.kinds.Add(kind);
                }
                w.count++;
                if (w.count >= i.count)
                {
                    ProgressStore.Save();
                    AudioManager.Play(SfxId.Wish, 0.6f);
                    tellIn = 2.4f;
                    moved = true;
                }
                else if (!i.IsTime) moved = true;
            }
            if (moved && Changed != null) Changed();
        }

        private void Update()
        {
            // 거두기나 물주기 안내를 덮지 않게 조금 뒤에 알려요
            if (tellIn > 0f && (tellIn -= Time.unscaledDeltaTime) <= 0f) messages.Toast("몽이의 부탁을 들어줬어요!\n몽이를 만나면 햇살을 받을 수 있어요.");
            tick += Time.unscaledDeltaTime;
            if (tick < 1f) return;
            tick = 0f;
            CheckDay();
            if (!CanTalk || TitleUI.Showing || LoadingScreen.Covering) return;

            bool night = RareSeeds.IsNight;
            if (MeadowController.Active)
            {
                Tell("walk_time");
                if (MeadowController.Instance.SeaDistance < 4f) Tell("sea");
                if (night) Tell("walk_night");
                if (WalkRest.Resting) Tell("rest_time");
                if (!petCounted)
                    foreach (Pet p in pets.Pets)
                        if (p.gameObject.activeInHierarchy) { petCounted = true; Tell("walk_pet"); break; }
                return;
            }
            petCounted = false;
            if (VisitController.Active) return;
            if (home.Inside)
            {
                if (TimeOfDay.Hour >= 18f || TimeOfDay.Hour < 4f) Tell("home_evening");
                return;
            }
            Tell("garden_time");
            if (night) Tell("garden_night");
            if (GardenWeather.Raining) Tell("garden_rain");
            if (GardenWeather.Id == EnvironmentId.Snow) Tell("garden_snow");
        }

        private void OnEnable()
        {
            WishNotes.Told += Tell;
            plants.Cared += OnCared;
            MeadowController.Changed += OnWalk;
            VisitController.Changed += OnVisit;
            WalkRest.Sat += OnSat;
            WalkFinds.Picked += OnPicked;
            home.Decor.Finished += OnRoom;
            gardenDecor.Finished += OnGarden;
            avatar.Closed += OnDressed;
            pets.Fed += OnFed;
            book.Posted += OnPosted;
        }

        private void OnDisable()
        {
            WishNotes.Told -= Tell;
            plants.Cared -= OnCared;
            MeadowController.Changed -= OnWalk;
            VisitController.Changed -= OnVisit;
            WalkRest.Sat -= OnSat;
            WalkFinds.Picked -= OnPicked;
            home.Decor.Finished -= OnRoom;
            gardenDecor.Finished -= OnGarden;
            avatar.Closed -= OnDressed;
            pets.Fed -= OnFed;
            book.Posted -= OnPosted;
        }

        private void OnCared(GardenPlants.Care care, PlantData p, bool first)
        {
            switch (care)
            {
                case GardenPlants.Care.Plant:
                    Tell("plant");
                    Tell("plant_" + p.kind);
                    if (first) Tell("plant_new");
                    break;
                case GardenPlants.Care.Water:
                    Tell("water");
                    if (TimeOfDay.Hour >= 5f && TimeOfDay.Hour < 11f) Tell("water_morning");
                    break;
                default:
                    Tell("harvest");
                    Tell("harvest_" + p.kind);
                    Count("harvest_kinds", p.id);
                    if (p.hoursToComplete >= 16f) Tell("harvest_long");
                    break;
            }
        }

        private void OnWalk() { if (MeadowController.Active) Tell("walk"); }
        private void OnVisit() { if (VisitController.Active) Tell("visit"); }
        private void OnSat(WalkRest.Place place) { Tell("sit_" + place); }
        private void OnPicked(FindInfo info, bool first) { Tell("find"); if (info.beach) Tell("find_beach"); }
        private void OnFed(Pet p) { Tell("feed"); }
        private void OnPosted() { if (VisitController.Active) Tell("greet"); }

        // ---------- 꾸미기 ----------

        private string Look { get { ShopData s = keeper.Shop.Data; string t = s.roomWall + "|" + s.roomFloor; foreach (EquippedEntry e in s.equipped) if (e.slot == (int)AvatarSlot.Hair || e.slot == (int)AvatarSlot.Hat) t += "|" + e.slot + e.id; return t; } }

        private void Remember()
        {
            ShopData s = keeper.Shop.Data;
            looks = Look;
            roomCount = s.roomPlaced.Count;
            gardenCount = s.placed.Count;
        }

        private void OnRoom(bool changed)
        {
            ShopData s = keeper.Shop.Data;
            string[] was = looks.Split('|');
            if (changed) Tell("room");
            if (s.roomPlaced.Count > roomCount) Tell("room_add");
            if ((s.roomWall ?? "") != was[0]) Tell("wall");
            if ((s.roomFloor ?? "") != was[1]) Tell("floor");
            Remember();
        }

        private void OnGarden(bool changed)
        {
            if (changed) Tell("garden");
            if (keeper.Shop.Data.placed.Count > gardenCount) Tell("garden_add");
            Remember();
        }

        private void OnDressed(bool changed)
        {
            if (changed) Tell("dress");
            string before = looks;
            if (Look != before) Tell("dress_head");
            Remember();
        }
    }
}
