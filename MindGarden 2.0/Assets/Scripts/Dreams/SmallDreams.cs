using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 작은 꿈이 이뤄진 것을 알아채요
    //  - 꿈 수첩을 찾은 뒤부터 살펴봐요. 그 전에 이미 해 본 일은 기록이 남아 있으면 조용히 넣어 줘요.
    //  - 몽이의 바람은 지금 할 수 있는 것만 보여요. 비나 눈이 필요한 꿈은 그런 날에만 나와요.
    public class SmallDreams : MonoBehaviour
    {
        [SerializeField] private HomeController home;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private MemoryTree tree;
        [SerializeField] private SmallDreamUI note;

        private const string LocalKey = "small_";
        private const float SeaNear = 9f, RainSeconds = 12f, StillSeconds = 60f;

        private float tick, wet, sat;
        private bool lookDiary = true;

        // ---------- 기록 ----------

        private static ProgressData Data { get { return ProgressStore.Data; } }

        /// <summary>이룬 날 (yyyy-MM-dd). 예전에 이룬 꿈은 빈 글자, 아직이면 null</summary>
        public static string DayOf(SmallInfo s)
        {
            if (s.local) return PlayerPrefs.HasKey(LocalKey + s.id) ? PlayerPrefs.GetString(LocalKey + s.id, "") : null;
            SmallSave found = Data.smallDreams == null ? null : Data.smallDreams.Find(x => x != null && x.id == s.id);
            return found != null ? found.day ?? "" : null;
        }

        public static bool Done(SmallInfo s) { return DayOf(s) != null; }

        /// <summary>이룬 작은 꿈. 요즘 이룬 것이 앞에 와요</summary>
        public static List<SmallInfo> Kept()
        {
            List<SmallInfo> list = new List<SmallInfo>();
            foreach (SmallInfo s in SmallBook.All) if (Done(s)) list.Add(s);
            list.Sort((a, b) =>
            {
                int k = string.CompareOrdinal(DayOf(b), DayOf(a));
                return k != 0 ? k : SmallBook.IndexOf(a.id).CompareTo(SmallBook.IndexOf(b.id));
            });
            return list;
        }

        private static void Keep(SmallInfo s, string day)
        {
            if (s.local) { PlayerPrefs.SetString(LocalKey + s.id, day); return; }
            if (Data.smallDreams == null) Data.smallDreams = new List<SmallSave>();
            Data.smallDreams.Add(new SmallSave { id = s.id, day = day });
        }

        /// <summary>마음 기록을 모두 지울 때: 일기와 이어진 꿈도 같이 지워요</summary>
        public static void ForgetMind()
        {
            foreach (SmallInfo s in SmallBook.All) if (s.local) PlayerPrefs.DeleteKey(LocalKey + s.id);
            PlayerPrefs.Save();
        }

        /// <summary>시험용: 모두 처음으로</summary>
        public static void Clear()
        {
            ForgetMind();
            Data.smallDreams = new List<SmallSave>();
            Data.smallSeeded = false;
        }

        // ---------- 몽이의 바람 ----------

        /// <summary>몽이가 요즘 바라는 것 (most까지). 오늘만 할 수 있는 일이 먼저예요</summary>
        public static List<SmallInfo> Hopes(int most)
        {
            List<SmallInfo> now = new List<SmallInfo>(), rest = new List<SmallInfo>();
            foreach (SmallInfo s in SmallBook.All)
            {
                if (Done(s) || !Can(s.id)) continue;
                (s.id == "rain" || s.id == "snow" ? now : rest).Add(s);
            }
            int from = rest.Count > 0 ? DateTime.Now.DayOfYear % rest.Count : 0;
            for (int i = 0; i < rest.Count; i++) now.Add(rest[(from + i) % rest.Count]);
            if (now.Count > most) now.RemoveRange(most, now.Count - most);
            return now;
        }

        private static bool Can(string id)
        {
            switch (id)
            {
                case "rain": return GardenWeather.Raining;
                case "snow": return GardenWeather.Id == EnvironmentId.Snow;
                case "fish": return MongiDreams.Of(DreamBook.Pond).stage >= 2;
                case "tea": return MongiDreams.Done(DreamBook.Find(DreamBook.Tea));
                case "mix": return MongiDreams.Done(DreamBook.Find(DreamBook.Green));
                case "guest": return Data.metGuests.Count > 0;
                case "treat": return Data.shop != null && Data.shop.pets != null && Data.shop.pets.Count > 0;
                case "flower": return Data.pressed.Count > 0;
                default: return true;
            }
        }

        // ---------- 알아채기 ----------

        private void OnEnable()
        {
            WishNotes.Told += OnTold;
            DiaryStore.Changed += OnDiary;
            pets.Fed += OnFed;
        }

        private void OnDisable()
        {
            WishNotes.Told -= OnTold;
            DiaryStore.Changed -= OnDiary;
            pets.Fed -= OnFed;
        }

        private static bool Watching { get { return MongiDreams.Found && !TutorialState.Running; } }

        private void OnTold(string what)
        {
            if (what == "tea_me") Fulfil("tea");
            else if (what == "photo_guest") Fulfil("guest");
            else if (what == "breathe") Fulfil("breath");
        }

        private void OnFed(Pet p) { Fulfil("treat"); }
        private void OnDiary() { lookDiary = true; }

        private void Fulfil(string id)
        {
            if (!Watching || !Data.smallSeeded) return;
            SmallInfo s = SmallBook.Find(id);
            if (s == null || Done(s)) return;
            Keep(s, DateTime.Now.ToString("yyyy-MM-dd"));
            PlayerPrefs.Save();
            ProgressStore.Save();
            note.Tell(s);
        }

        private bool Outside { get { return !home.Inside && !home.IsMoving && !MeadowController.Active && !VisitController.Active && !TitleUI.Showing && !LoadingScreen.Covering; } }

        private void Update()
        {
            tick -= Time.unscaledDeltaTime;
            if (tick > 0f) return;
            const float step = 1f;
            tick = step;
            if (!Watching) return;
            if (!Data.smallSeeded) { Seed(); return; }

            bool walking = MeadowController.Active && !MeadowController.Instance.IsMoving && !LoadingScreen.Covering;
            wet = walking && GardenWeather.Raining ? wet + step : 0f;
            sat = WalkRest.Resting && !DreamStory.Running && !GardenUIBase.AnyWindowOpen ? sat + step : 0f;
            if (wet >= RainSeconds) Fulfil("rain");
            if (sat >= StillSeconds) Fulfil("still");
            if (sat >= 3f && RareSeeds.IsNight) Fulfil("night");
            if (walking && MeadowController.Instance.SeaDistance < SeaNear) Fulfil("sea");
            if (Outside && GardenWeather.Id == EnvironmentId.Snow) Fulfil("snow");
            if (Outside && TimeOfDay.Hour >= 5f && TimeOfDay.Hour < 8f) Fulfil("dawn");
            foreach (string id in new[] { "fish", "tree", "mix", "leaf" }) if (Seen(id)) Fulfil(id);
            if (!lookDiary) return;
            lookDiary = false;
            if (Seen("flower")) Fulfil("flower");
        }

        // 저장된 기록에서 알 수 있는 것
        private bool Seen(string id)
        {
            switch (id)
            {
                case "fish": return Data.metFish != null && Data.metFish.Count > 0;
                case "tree": return Data.trees != null && Data.trees.Count > 0;
                case "mix": return Data.metMix != null && Data.metMix.Count > 0;
                case "leaf": return tree.Days.Count > 0;
                case "flower":
                    if (!DiaryStore.Ready) { lookDiary = true; return false; }
                    return DiaryStore.All.pages.Exists(p => p != null && p.items != null && p.items.Exists(i => i.kind == DiaryItem.Flower));
                default: return false;
            }
        }

        // 수첩을 찾기 전부터 해 온 일: 알리지 않고 조용히 넣어요
        private void Seed()
        {
            if (!DiaryStore.Ready) return;
            foreach (SmallInfo s in SmallBook.All) if (!Done(s) && Seen(s.id)) Keep(s, "");
            Data.smallSeeded = true;
            PlayerPrefs.Save();
            ProgressStore.Save();
        }
    }
}
