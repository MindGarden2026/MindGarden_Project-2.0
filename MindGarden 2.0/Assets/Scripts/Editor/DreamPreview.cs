using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MindGarden
{
    // 몽이의 꿈을 PC에서 바로 시험해요 (▶ 누른 상태에서만)
    public static class DreamPreview
    {
        private const string Tea = "MindGarden/몽이의 꿈 보기/찻집 모습만 보기 (저장은 그대로)/";
        private const string Green = "MindGarden/몽이의 꿈 보기/온실 모습만 보기 (저장은 그대로)/";
        private const string Pier = "MindGarden/몽이의 꿈 보기/선착장 모습만 보기 (저장은 그대로)/";
        private const string Diner = "MindGarden/몽이의 꿈 보기/식당 모습만 보기 (저장은 그대로)/";
        private const string Root = "MindGarden/몽이의 꿈 보기/", Pond = Root + "연못 모습만 보기 (저장은 그대로)/", Fish = Root + "물고기 부르기 (데크에 앉은 뒤)/";

        [MenuItem(Root + "수첩을 찾은 날 장면", false, 1)]
        private static void Story()
        {
            DreamStory s = Object.FindAnyObjectByType<DreamStory>();
            if (Ready(s)) s.PlayFound();
        }

        [MenuItem(Root + "꿈 수첩 펼치기", false, 2)]
        private static void Open()
        {
            DreamUI ui = Object.FindAnyObjectByType<DreamUI>();
            if (Ready(ui)) ui.Open();
        }

        [MenuItem(Root + "연못: 지금 단계 재료 모두 채우기", false, 3)] private static void FillPond() { Fill(DreamBook.Pond); }
        [MenuItem(Root + "찻집: 지금 단계 재료 모두 채우기", false, 4)] private static void FillTea() { Fill(DreamBook.Tea); }
        [MenuItem(Root + "온실: 지금 단계 재료 모두 채우기", false, 4)] private static void FillGreen() { Fill(DreamBook.Green); }
        [MenuItem(Root + "선착장: 지금 단계 재료 모두 채우기", false, 4)] private static void FillPier() { Fill(DreamBook.Pier); }
        [MenuItem(Root + "식당: 지금 단계 재료 모두 채우기", false, 4)] private static void FillDiner() { Fill(DreamBook.Diner); }

        [MenuItem(Root + "식당: 바구니에 물고기 두 마리씩 넣기", false, 6)]
        private static void SeaBasket()
        {
            GardenPlants g = GardenPlants.Instance;
            if (!Application.isPlaying || g == null) { Ready(null); return; }
            foreach (string id in new[] { "jack", "mackerel", "crab", "shrimp", "squid", "octopus", "seabream" }) if (CatchBook.Find(id) != null) g.Seeds.AddItem(CatchBook.ItemOf(CatchBook.Find(id)), 2);
            ProgressStore.Save();
            Debug.Log("[몽이의 꿈] 바구니에 물고기를 두 마리씩 넣었어요.");
        }

        [MenuItem(Root + "식당: 오늘의 손님 셋 다시 부르기 (만난 손님으로 적어요)", false, 6)]
        private static void Guests()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            ProgressData d = ProgressStore.Data;
            for (int i = 0; i < 3 && i < GardenGuests.Book.Length; i++) if (!d.metGuests.Contains(GardenGuests.Book[i].id)) d.metGuests.Add(GardenGuests.Book[i].id);
            d.dinerDay = "";
            ProgressStore.Save();
            Debug.Log("[몽이의 꿈] 오늘의 손님을 다시 불렀어요. 식당에서 [요리하기]를 눌러 보세요.");
        }

        [MenuItem(Root + "온실: 하루 지난 것으로 하기 (씨앗이 맺혀요)", false, 6)]
        private static void Tomorrow()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            Debug.Log(GreenBook.SkipDay() ? "[몽이의 꿈] 하루가 지났어요. 온실에서 [씨앗 받기]를 눌러 보세요." : "[몽이의 꿈] 먼저 온실에 꽃 두 송이를 나란히 심어 주세요.");
        }

        [MenuItem(Root + "바구니에 꽃과 채소 다섯 개씩 넣기", false, 5)]
        private static void Harvest()
        {
            GardenPlants g = GardenPlants.Instance;
            if (!Application.isPlaying || g == null) { Ready(null); return; }
            foreach (PlantData p in g.Types) if (p != null && p.IsHarvestable && !p.IsSpecial) g.Seeds.AddItem(p.harvestItemId, 5);
            ProgressStore.Save();
            Debug.Log("[몽이의 꿈] 바구니에 다섯 개씩 넣었어요.");
        }

        private static void Fill(string id)
        {
            if (!Application.isPlaying) { Ready(null); return; }
            DreamInfo i = DreamBook.Find(id);
            DreamStep p = MongiDreams.Step(i);
            if (p == null) { Debug.Log("[몽이의 꿈] " + i.name + "은(는) 이미 다 이뤘어요."); return; }
            DreamSave s = MongiDreams.Of(i.id);
            s.sun = p.sun;
            s.flower = p.flower;
            s.crop = p.crop;
            ProgressStore.Data.dreamFound = true;
            ProgressStore.Save();
            MongiDreams.Tell();
            Debug.Log("[몽이의 꿈] 재료를 채웠어요. 초원의 그 자리에서 [꿈 수첩]을 열고 [함께 돌보기]를 눌러 보세요.");
        }

        private const string Party = "MindGarden/몽이의 꿈 보기/잔치와 생일/";

        [MenuItem(Party + "오늘을 내 생일로 하기 (카드가 와요)", false, 1)] private static void BirthToday() { Birth(0); }
        [MenuItem(Party + "사흘 전을 내 생일로 하기 (늦은 카드가 와요)", false, 2)] private static void BirthLate() { Birth(3); }

        private static void Birth(int ago)
        {
            if (!Application.isPlaying) { Ready(null); return; }
            Birthday.Clear();
            System.DateTime d = System.DateTime.Now.AddDays(-ago);
            Birthday.Set(d.Month, d.Day);
            if (MeadowParty.Instance != null) MeadowParty.Instance.Show();
            Debug.Log("[몽이의 꿈] 창을 모두 닫고 정원이나 초원에서 몇 초 기다리면 카드가 와요.");
        }

        [MenuItem(Party + "몽이가 생일을 다시 물어보게 하기", false, 3)]
        private static void BirthAsk()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            Birthday.Clear();
            Debug.Log("[몽이의 꿈] 생일 기록을 지웠어요. 정원에서 창을 닫고 45초쯤 있으면 물어봐요.");
        }

        [MenuItem(Party + "초원 잔치 다시 열기 (큰 꿈 셋을 이룬 것으로 해요)", false, 20)]
        private static void Three()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            if (!EditorUtility.DisplayDialog("몽이의 꿈", "연못, 찻집, 온실을 모두 이룬 것으로 저장하고\n잔치를 아직 안 한 것으로 되돌려요.", "하기", "취소")) return;
            foreach (string id in new[] { DreamBook.Pond, DreamBook.Tea, DreamBook.Green })
            {
                DreamSave s = MongiDreams.Of(id);
                if (s.stage >= 3) continue;
                s.stage = 3;
                s.day = System.DateTime.Now.ToString("yyyy-MM-dd");
            }
            ProgressStore.Data.dreamFound = true;
            MeadowParty.Forget();
            PlayerPrefs.Save();
            ProgressStore.Save();
            MongiDreams.Tell();
            Debug.Log("[몽이의 꿈] 창을 모두 닫고 몇 초 기다리면 초대장이 와요. 초원에 있었다면 정원에 다녀와야 찻집과 온실이 보여요.");
        }

        [MenuItem(Party + "작은 꿈 모두 처음으로", false, 21)]
        private static void SmallClear()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            SmallDreams.Clear();
            ProgressStore.Save();
            Debug.Log("[몽이의 꿈] 작은 꿈을 처음으로 되돌렸어요. 기록으로 알 수 있는 일은 곧 다시 들어와요.");
        }

        [MenuItem(Root + "처음부터 다시 (꿈 기록을 지워요)", false, 40)]
        private static void Clear()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            if (!EditorUtility.DisplayDialog("몽이의 꿈", "수첩과 연못, 찻집, 온실, 선착장, 식당, 만난 물고기와 차, 요리, 온실 꽃, 작은 꿈과 잔치 기록을 처음으로 되돌려요.\n담은 재료는 돌아오지 않아요.", "되돌리기", "취소")) return;
            ProgressData d = ProgressStore.Data;
            d.dreamFound = false;
            d.dreams = new List<DreamSave>();
            d.metFish = new List<string>();
            d.metDishes = new List<string>();
            d.metMeals = new List<string>();
            d.meal = new MealSave();
            d.dinerDay = "";
            d.green = new GreenSave();
            d.metMix = new List<MixSave>();
            SmallDreams.Clear();
            MeadowParty.Forget();
            foreach (DreamInfo i in DreamBook.Big) if (System.IO.File.Exists(MongiDreams.PhotoPath(i.id))) System.IO.File.Delete(MongiDreams.PhotoPath(i.id));
            ProgressStore.Save();
            MongiDreams.Tell();
            if (PondDream.Instance != null) PondDream.Instance.Preview(-1);
            if (TeaHouse.Instance != null) TeaHouse.Instance.Preview(-1);
            if (GreenHouse.Instance != null) GreenHouse.Instance.Preview(-1);
            if (PierDream.Instance != null) PierDream.Instance.Preview(-1);
            if (SeaDiner.Instance != null) SeaDiner.Instance.Preview(-1);
        }

        [MenuItem(Diner + "헌 배와 팻말", false, 1)] private static void Diner0() { Cook(0); }
        [MenuItem(Diner + "1단계 화덕과 터", false, 2)] private static void Diner1() { Cook(1); }
        [MenuItem(Diner + "2단계 뼈대와 마루", false, 3)] private static void Diner2() { Cook(2); }
        [MenuItem(Diner + "3단계 몽이네 식당", false, 4)] private static void Diner3() { Cook(3); }
        [MenuItem(Diner + "내 식당으로 되돌리기", false, 30)] private static void DinerMine() { Cook(-1); }

        private static void Cook(int s)
        {
            if (!Application.isPlaying || SeaDiner.Instance == null) { Debug.Log("[몽이의 꿈] ▶를 누르고 초원으로 산책을 나간 뒤에 골라 주세요."); return; }
            SeaDiner.Instance.Preview(s);
        }

        [MenuItem(Tea + "빈 풀밭", false, 1)] private static void Tea0() { House(0); }
        [MenuItem(Tea + "1단계 터 닦기", false, 2)] private static void Tea1() { House(1); }
        [MenuItem(Tea + "2단계 뼈대 세우기", false, 3)] private static void Tea2() { House(2); }
        [MenuItem(Tea + "3단계 몽이네 찻집", false, 4)] private static void Tea3() { House(3); }
        [MenuItem(Tea + "내 찻집으로 되돌리기", false, 30)] private static void TeaMine() { House(-1); }

        private static void House(int s)
        {
            if (!Application.isPlaying || TeaHouse.Instance == null) { Debug.Log("[몽이의 꿈] ▶를 누르고 초원으로 산책을 나간 뒤에 골라 주세요."); return; }
            TeaHouse.Instance.Preview(s);
        }

        [MenuItem(Green + "빈 풀밭", false, 1)] private static void Green0() { Glass(0); }
        [MenuItem(Green + "1단계 터 닦기", false, 2)] private static void Green1() { Glass(1); }
        [MenuItem(Green + "2단계 뼈대 세우기", false, 3)] private static void Green2() { Glass(2); }
        [MenuItem(Green + "3단계 유리 온실", false, 4)] private static void Green3() { Glass(3); }
        [MenuItem(Green + "내 온실로 되돌리기", false, 30)] private static void GreenMine() { Glass(-1); }

        private static void Glass(int s)
        {
            if (!Application.isPlaying || GreenHouse.Instance == null) { Debug.Log("[몽이의 꿈] ▶를 누르고 초원으로 산책을 나간 뒤에 골라 주세요."); return; }
            GreenHouse.Instance.Preview(s);
        }

        private const string Catch = Root + "낚시 (선착장이나 배에 앉은 뒤)/";
        [MenuItem(Catch + "바로 오게 하기 (켜고 끄기)", false, 1)]
        private static void Hurry()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            Fishing.Hurry = !Fishing.Hurry;
            Debug.Log(Fishing.Hurry ? "[낚시] 이제 금방금방 와요." : "[낚시] 평소처럼 기다려요.");
        }

        [MenuItem(Catch + "마흔 가지를 차례로 만나기 (켜고 끄기)", false, 2)]
        private static void Parade()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            Fishing.Parade = Fishing.Parade < 0 ? 0 : -1;
            Fishing.Hurry = Fishing.Parade >= 0;
            Debug.Log(Fishing.Parade >= 0 ? "[낚시] 고등어부터 차례로 와요." : "[낚시] 평소처럼 와요.");
        }

        [MenuItem(Catch + "다음은 별빛 물고기", false, 10)] private static void Star() { Next("starlight"); }
        [MenuItem(Catch + "다음은 무지개 물고기", false, 11)] private static void Rainbow() { Next("rainbow"); }
        [MenuItem(Catch + "다음은 구름 물고기", false, 12)] private static void Cloud() { Next("cloud"); }
        [MenuItem(Catch + "다음은 등불 물고기", false, 13)] private static void Lantern() { Next("lantern"); }

        private static void Next(string id)
        {
            if (!Application.isPlaying) { Ready(null); return; }
            Fishing.NextId = id;
            Debug.Log("[낚시] 다음에 " + CatchBook.Find(id).name + "가 와요.");
        }

        [MenuItem(Catch + "낚시 수첩 처음부터 (기록을 지워요)", false, 40)]
        private static void ForgetFish()
        {
            if (!Application.isPlaying) { Ready(null); return; }
            if (!EditorUtility.DisplayDialog("낚시 수첩", "만난 친구와 적어 둔 한 줄, 사진을 모두 지워요.", "지우기", "취소")) return;
            FishLog.Clear();
            PlayerPrefs.DeleteKey("fish_hint_seen");
        }

        private const string Sea = Root + "먼 바다 (초원에 나간 뒤)/";
        [MenuItem(Sea + "배 타고 나가기 (선착장이 없어도)", false, 1)]
        private static void Sail()
        {
            if (!Application.isPlaying || SeaTrip.Instance == null || PierDream.Instance == null) { Debug.Log("[몽이의 꿈] ▶를 누르고 초원으로 산책을 나간 뒤에 골라 주세요."); return; }
            if (PierDream.Instance.Stage < 3) PierDream.Instance.Preview(3);
            SeaTrip.Instance.Go();
        }

        [MenuItem(Sea + "돌고래 부르기", false, 20)] private static void Dolphins() { if (AtSea()) SeaTrip.Instance.CallDolphins(); }
        [MenuItem(Sea + "고래 부르기", false, 21)] private static void Whale() { if (AtSea()) SeaTrip.Instance.CallWhale(); }

        private static bool AtSea()
        {
            if (Application.isPlaying && SeaTrip.Out && SeaTrip.Instance != null) return true;
            Debug.Log("[몽이의 꿈] 배를 타고 바다에 나간 뒤에 골라 주세요.");
            return false;
        }

        [MenuItem(Pier + "낡은 말뚝", false, 1)] private static void Pier0() { Dock(0); }
        [MenuItem(Pier + "1단계 말뚝 세우기", false, 2)] private static void Pier1() { Dock(1); }
        [MenuItem(Pier + "2단계 마루 깔기", false, 3)] private static void Pier2() { Dock(2); }
        [MenuItem(Pier + "3단계 작은 선착장", false, 4)] private static void Pier3() { Dock(3); }
        [MenuItem(Pier + "내 선착장으로 되돌리기", false, 30)] private static void PierMine() { Dock(-1); }

        private static void Dock(int s)
        {
            if (!Application.isPlaying || PierDream.Instance == null) { Debug.Log("[몽이의 꿈] ▶를 누르고 초원으로 산책을 나간 뒤에 골라 주세요."); return; }
            PierDream.Instance.Preview(s);
        }

        [MenuItem(Pond + "풀이 우거진 물가", false, 1)] private static void Stage0() { Stage(0); }
        [MenuItem(Pond + "1단계 물가 치우기", false, 2)] private static void Stage1() { Stage(1); }
        [MenuItem(Pond + "2단계 나무 데크", false, 3)] private static void Stage2() { Stage(2); }
        [MenuItem(Pond + "3단계 연꽃과 등불", false, 4)] private static void Stage3() { Stage(3); }
        [MenuItem(Pond + "내 연못으로 되돌리기", false, 30)] private static void Mine() { Stage(-1); }

        [MenuItem(Fish + "금붕어", false, 1)] private static void F0() { Call(0); }
        [MenuItem(Fish + "비단잉어", false, 2)] private static void F1() { Call(1); }
        [MenuItem(Fish + "송사리", false, 3)] private static void F2() { Call(2); }
        [MenuItem(Fish + "각시붕어", false, 4)] private static void F3() { Call(3); }
        [MenuItem(Fish + "버들붕어", false, 5)] private static void F4() { Call(4); }
        [MenuItem(Fish + "미꾸라지", false, 6)] private static void F5() { Call(5); }
        [MenuItem(Fish + "아기 메기", false, 7)] private static void F6() { Call(6); }
        [MenuItem(Fish + "달빛 물고기", false, 8)] private static void F7() { Call(7); }

        private static void Stage(int s)
        {
            if (!Application.isPlaying || PondDream.Instance == null) { Debug.Log("[몽이의 꿈] ▶를 누르고 초원으로 산책을 나간 뒤에 골라 주세요."); return; }
            PondDream.Instance.Preview(s);
        }

        private static void Call(int kind)
        {
            if (!Application.isPlaying || PondDream.Instance == null || !PondDream.Seated) { Debug.Log("[몽이의 꿈] 초원 연못의 데크에 앉은 뒤에 골라 주세요."); return; }
            PondDream.Instance.Fish.Call(kind);
        }

        private static bool Ready(Object found)
        {
            if (Application.isPlaying && found != null) return true;
            Debug.Log("[몽이의 꿈] 장면을 새로 만들고 ▶를 누른 뒤에 골라 주세요.");
            return false;
        }
    }
}
