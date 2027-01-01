using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    /// <summary>온실에서 만나는 꽃 한 가지</summary>
    public class MixInfo
    {
        public string id;           // PlantData.id. 저장에 쓰여서 바꾸지 않아요
        public string of;           // 이 꽃에 새 색이 들어요
        public string[] with;       // 곁에 심으면 되는 꽃
        public string hint;         // 처음 보는 짝일 때 몽이의 귀띔
        public string note;         // 정원지기의 꽃 쪽지
    }

    // 유리 온실: 꽃 두 송이를 나란히 심으면 다음 날 새 색의 씨앗이 맺혀요
    //  - 보통 꽃 일곱 가지 가운데 서로 다른 둘이면 어떤 짝이든 여섯 색 가운데 하나가 나와요. 실패가 없어요.
    //  - 날짜가 바뀌면 씨앗이 맺히고, 늦게 와도 그대로 기다려요.
    //  - 짝을 바꾸려면 with만 고치면 돼요. 꽃 쪽지의 글도 같이 맞춰 주세요.
    // ※ 쪽지와 귀띔 글은 AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요
    public static class GreenBook
    {
        public const int SeedCount = 2;

        /// <summary>꽃 쪽지에 적힌 순서예요</summary>
        public static readonly MixInfo[] Mixes =
        {
            new MixInfo { id = "apricot_rose", of = "rose", with = new[] { "sunflower", "dandelion", "tulip", "cosmos" }, hint = "장미가 살구빛으로 물들 것 같아요.", note = "장미는 밝은 꽃들 곁에서\n살구색이 돼요." },
            new MixInfo { id = "sunset_tulip", of = "tulip", with = new[] { "sunflower", "dandelion", "cosmos" }, hint = "튤립이 노을빛으로 물들 것 같아요.", note = "튤립은 노란 꽃이나 코스모스\n곁에서 노을빛이 돼요." },
            new MixInfo { id = "lemon_cosmos", of = "cosmos", with = new[] { "sunflower", "dandelion" }, hint = "코스모스가 레몬빛으로 물들 것 같아요.", note = "코스모스는 노란 꽃 곁에서\n레몬빛이 돼요." },
            new MixInfo { id = "cream_sunflower", of = "sunflower", with = new[] { "dandelion", "lavender" }, hint = "해바라기가 순한 크림색이 될 것 같아요.", note = "해바라기는 민들레나 라벤더\n곁에서 크림색이 돼요." },
            new MixInfo { id = "pink_lavender", of = "lavender", with = new[] { "rose", "tulip", "cosmos", "dandelion" }, hint = "라벤더가 분홍빛으로 물들 것 같아요.", note = "라벤더는 장미처럼 고운 꽃\n곁에서 분홍빛이 돼요." },
            new MixInfo { id = "apple_hydrangea", of = "hydrangea", with = new[] { "rose", "tulip", "cosmos", "sunflower", "dandelion", "lavender" }, hint = "수국이 풋사과색으로 물들 것 같아요.", note = "수국은 누구 곁에서든\n풋사과색이 돼요." },
        };

        /// <summary>나란히 심을 수 있는 꽃인지 (특별한 꽃과 온실 꽃은 빼요)</summary>
        public static bool CanPlant(PlantData p) { return p != null && p.kind == PlantKind.Flower && p.IsHarvestable && !p.IsSpecial; }

        /// <summary>두 꽃에서 나오는 꽃</summary>
        public static MixInfo Of(string a, string b)
        {
            foreach (MixInfo m in Mixes)
                if ((m.of == a && Array.IndexOf(m.with, b) >= 0) || (m.of == b && Array.IndexOf(m.with, a) >= 0)) return m;
            return null;
        }

        public static PlantData Plant(PlantData[] types, string id) { return Array.Find(types, p => p != null && p.id == id); }

        // ---------- 만난 꽃 ----------

        /// <summary>처음 만난 짝. 아직 못 만났으면 null</summary>
        public static MixSave Met(string id)
        {
            List<MixSave> met = ProgressStore.Data.metMix;
            return met == null ? null : met.Find(m => m != null && m.id == id);
        }

        // ---------- 지금 심어 둔 꽃 ----------

        private static GreenSave Now
        {
            get
            {
                ProgressData d = ProgressStore.Data;
                if (d.green == null) d.green = new GreenSave();
                return d.green;
            }
        }

        private static string Today { get { return DateTime.Now.ToString("yyyy-MM-dd"); } }

        public static string First { get { return Now.a; } }
        public static string Second { get { return Now.b; } }
        public static bool Planted { get { return !string.IsNullOrEmpty(Now.a) && !string.IsNullOrEmpty(Now.b) && Of(Now.a, Now.b) != null; } }
        /// <summary>날짜가 바뀌어 씨앗이 맺혔는지</summary>
        public static bool Ready { get { return Planted && Now.day != Today; } }

        /// <summary>바구니의 꽃 두 송이를 나란히 심어요</summary>
        public static bool Put(PlantData a, PlantData b, Inventory from)
        {
            if (Planted || !CanPlant(a) || !CanPlant(b) || Of(a.id, b.id) == null) return false;
            if (from.GetItem(a.harvestItemId) < 1 || from.GetItem(b.harvestItemId) < 1) return false;
            from.TrySpendItem(a.harvestItemId, 1);
            from.TrySpendItem(b.harvestItemId, 1);
            GreenSave s = Now;
            s.a = a.id;
            s.b = b.id;
            s.day = Today;
            ProgressStore.Save();
            return true;
        }

        /// <summary>맺힌 씨앗을 받고 자리를 비워요. 처음 만난 꽃이면 first가 true</summary>
        public static MixInfo Take(Inventory seeds, out bool first)
        {
            first = false;
            if (!Ready) return null;
            GreenSave s = Now;
            MixInfo m = Of(s.a, s.b);
            seeds.AddSeeds(m.id, SeedCount);
            first = Met(m.id) == null;
            if (first)
            {
                ProgressData d = ProgressStore.Data;
                if (d.metMix == null) d.metMix = new List<MixSave>();
                bool same = m.of == s.a;
                d.metMix.Add(new MixSave { id = m.id, a = same ? s.a : s.b, b = same ? s.b : s.a });
            }
            s.a = s.b = s.day = "";
            ProgressStore.Save();
            return m;
        }

        /// <summary>시험용: 하루가 지난 것으로 해요</summary>
        public static bool SkipDay()
        {
            if (!Planted) return false;
            Now.day = "";
            ProgressStore.Save();
            return true;
        }
    }
}
