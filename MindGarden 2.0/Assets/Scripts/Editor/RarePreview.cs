using UnityEditor;
using UnityEngine;

namespace MindGarden
{
    // 특별한 씨앗 화면과 몽이의 부탁을 PC에서 바로 시험해요 (▶ 누른 상태에서만)
    public static class RarePreview
    {
        private const string Root = "MindGarden/특별한 씨앗 보기/";

        [MenuItem(Root + "01 하늘 튤립", false, 1)] private static void Rare1() { Show("sky_tulip"); }
        [MenuItem(Root + "02 분홍 민들레", false, 2)] private static void Rare2() { Show("pink_dandelion"); }
        [MenuItem(Root + "03 하얀 라벤더", false, 3)] private static void Rare3() { Show("white_lavender"); }
        [MenuItem(Root + "04 하얀 딸기", false, 4)] private static void Rare4() { Show("white_strawberry"); }
        [MenuItem(Root + "05 보라 당근", false, 5)] private static void Rare5() { Show("purple_carrot"); }
        [MenuItem(Root + "06 황금 호박", false, 6)] private static void Rare6() { Show("golden_pumpkin"); }
        [MenuItem(Root + "07 달빛 장미", false, 7)] private static void Rare7() { Show("moon_rose"); }
        [MenuItem(Root + "08 별빛 코스모스", false, 8)] private static void Rare8() { Show("star_cosmos"); }
        [MenuItem(Root + "09 이슬 블루베리", false, 9)] private static void Rare9() { Show("dew_blueberry"); }
        [MenuItem(Root + "10 물방울 수국", false, 10)] private static void Rare10() { Show("drop_hydrangea"); }
        [MenuItem(Root + "11 눈꽃 무", false, 11)] private static void Rare11() { Show("snow_radish"); }
        [MenuItem(Root + "12 햇님 해바라기", false, 12)] private static void Rare12() { Show("sun_sunflower"); }

        // 씨앗도 하나 받아서 [바로 심기]까지 해 볼 수 있어요
        private static void Show(string id)
        {
            GardenPlants plants = Object.FindAnyObjectByType<GardenPlants>();
            RareSeedUI ui = Object.FindAnyObjectByType<RareSeedUI>();
            if (!Application.isPlaying || plants == null || ui == null) { Debug.Log("[특별한 씨앗] ▶를 누른 뒤에 골라 주세요."); return; }
            PlantData p = plants.TypeOf(id);
            if (p == null) { Debug.LogWarning("[특별한 씨앗] 식물이 없어요. 장면을 새로 만들었는지 확인해 주세요: " + id); return; }
            RareSeeds.Keep(plants.Seeds, p);
            ProgressStore.Save();
            ui.Open(p, Vector3.zero, true, 0f);
        }

        [MenuItem("MindGarden/몽이의 부탁 새로 받기 (시험용)")]
        private static void NewWishes()
        {
            if (!Application.isPlaying) { Debug.Log("[몽이의 부탁] ▶를 누른 뒤에 골라 주세요."); return; }
            ProgressStore.Data.wishes.Clear();
            ProgressStore.Data.wishDay = "2000-01-01";      // 잠시 뒤 새 부탁이 와요
        }
    }
}
