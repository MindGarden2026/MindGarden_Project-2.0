using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 특별한 씨앗: 거둘 때 드물게 나와요
    //  - 거둘 때마다 8%. 못 만나도 열다섯 번째에는 꼭 나오고, 첫 씨앗은 세 번 안에 나와요.
    //  - 거둔 식물의 특별한 짝이 나와요 (튤립 → 하늘 튤립). 짝이 없거나 때가 아니면 언제든 만나는 것 가운데 하나가 나와요.
    //  - 특별한 식물과 온실 꽃을 거둘 때는 새로 나오지 않아요. 대신 그 씨앗을 돌려받아요.
    public static class RareSeeds
    {
        private const float Chance = 0.08f;
        private const int Most = 15, FirstWithin = 3;

        /// <summary>이번 수확에 나온 특별한 씨앗. 없으면 null</summary>
        public static PlantData Roll(PlantData[] types, PlantData reaped)
        {
            if (reaped == null || reaped.IsSpecial || !reaped.IsHarvestable || TutorialState.Running) return null;
            ProgressData d = ProgressStore.Data;
            d.rareMisses++;
            int most = d.metRare.Count == 0 ? FirstWithin : Most;
            if (d.rareMisses < most && Random.value >= Chance) return null;
            PlantData got = PartnerOf(types, reaped);
            if (got == null) got = AnyTime(types);
            if (got != null) d.rareMisses = 0;
            return got;
        }

        /// <summary>씨앗을 넣어요. 처음 만난 것이면 true</summary>
        public static bool Keep(Inventory seeds, PlantData rare)
        {
            seeds.AddSeeds(rare.id, 1);
            List<string> met = ProgressStore.Data.metRare;
            if (met.Contains(rare.id)) return false;
            met.Add(rare.id);
            return true;
        }

        public static bool Met(PlantData p) { return ProgressStore.Data.metRare.Contains(p.id) || ProgressStore.Data.metPlants.Contains(p.id); }

        private static PlantData PartnerOf(PlantData[] types, PlantData reaped)
        {
            foreach (PlantData p in types) if (p != null && p.rareOf == reaped.id && IsTime(p.rareWhen)) return p;
            return null;
        }

        // 아직 못 만난 것이 먼저예요
        private static PlantData AnyTime(PlantData[] types)
        {
            List<PlantData> fresh = new List<PlantData>(), all = new List<PlantData>();
            foreach (PlantData p in types)
            {
                if (p == null || !p.IsRare || p.rareWhen != RareWhen.Always) continue;
                all.Add(p);
                if (!Met(p)) fresh.Add(p);
            }
            List<PlantData> from = fresh.Count > 0 ? fresh : all;
            return from.Count > 0 ? from[Random.Range(0, from.Count)] : null;
        }

        /// <summary>몽이가 아껴 둔 씨앗: 비, 눈처럼 만나기 어려운 것부터 줘요</summary>
        public static PlantData ForGift(PlantData[] types)
        {
            PlantData best = null;
            int rank = -1;
            foreach (PlantData p in types)
            {
                if (p == null || !p.IsRare) continue;
                int r = (Met(p) ? 0 : 10) + (p.rareWhen == RareWhen.Snow ? 4 : p.rareWhen == RareWhen.Rain ? 3 : p.rareWhen == RareWhen.Always ? 0 : 2);
                if (r < rank || r == rank && Random.value < 0.5f) continue;
                rank = r;
                best = p;
            }
            return best;
        }

        public static bool IsNight { get { float h = TimeOfDay.Hour; return h >= 20f || h < 5f; } }

        public static bool IsTime(RareWhen when)
        {
            float h = TimeOfDay.Hour;
            switch (when)
            {
                case RareWhen.Night: return IsNight;
                case RareWhen.Dawn: return h >= 5f && h < 9f;
                case RareWhen.Rain: return GardenWeather.Raining;
                case RareWhen.Snow: return GardenWeather.Id == EnvironmentId.Snow;
                case RareWhen.Sunny: return h >= 10f && h < 17f && !GardenWeather.Falling && GardenWeather.Id != EnvironmentId.Overcast;
                default: return true;
            }
        }
    }
}
