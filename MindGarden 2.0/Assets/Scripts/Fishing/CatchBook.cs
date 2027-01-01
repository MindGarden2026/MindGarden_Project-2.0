using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    [Flags] public enum Season { Spring = 1, Summer = 2, Autumn = 4, Winter = 8, All = 15 }
    public enum CatchTime { Any, Day, Night }
    public enum CatchSky { Any, Clear, AfterRain, Mist, Snow }
    /// <summary>낚았을 때 매달린 모양: 옆모습, 등을 보인 모습(납작한 물고기), 바로 선 옆모습, 바로 서서 마주 보는 모습</summary>
    public enum CatchHang { Side, Back, Stand, Front }

    /// <summary>바다에서 만나는 친구 한 가지</summary>
    public class CatchInfo
    {
        public string id, name, say, hint;      // say: 만났을 때 몽이의 말, hint: 아직 못 만났을 때의 귀띔
        public bool pier, sea;                  // 선착장, 먼 바다
        public Season season;
        public CatchTime time;
        public CatchSky sky;
        public int small, big;                  // 크기 (cm)
        public CatchHang hang;
        public bool letGo;                      // 놓아주기만 하는 친구
        public bool tale;                       // 이야기 속 물고기
    }

    // 바다 물고기 마흔 가지와, 지금 만날 수 있는 친구 고르기
    //  - 철이 아니어도 아주 가끔 만나요. 아직 못 만난 친구가 조금 더 잘 와요.
    //  - 이야기 속 물고기는 그 하늘일 때만 와요. 언제인지는 몽이의 귀띔에 있어요.
    //  - 철은 해양수산부 [이달의 수산물]과 낚시 기사를 보고 느슨하게 정했어요.
    //  - 더할 때는 맨 아래에 한 줄을 더하고, 같은 이름의 모델(MG_Catch.fbx 안)과 그림(Catch/MG_Catch_이름.png)을 넣으면 돼요.
    // ※ 몽이의 말과 귀띔은 AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요
    public static class CatchBook
    {
        public static readonly CatchInfo[] All =
        {
            new CatchInfo { id = "mackerel", name = "고등어", pier = true, sea = true, season = Season.Autumn | Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 22, big = 42, hang = CatchHang.Side, letGo = false, tale = false,
                say = "등에 물결무늬가 있어요. 바다가 그려 줬나 봐요.", hint = "찬 바람이 불기 시작하면\n등에 물결을 그린 친구가 와요." },
            new CatchInfo { id = "jack", name = "전갱이", pier = true, sea = false, season = Season.Summer | Season.Autumn, time = CatchTime.Any, sky = CatchSky.Any, small = 15, big = 32, hang = CatchHang.Side, letGo = false, tale = false,
                say = "옆구리에 반짝이는 단추를 달고 다녀요.", hint = "더운 날 선착장 아래에\n단추 단 친구들이 모인대요." },
            new CatchInfo { id = "sardine", name = "정어리", pier = true, sea = true, season = Season.All, time = CatchTime.Day, sky = CatchSky.Any, small = 12, big = 22, hang = CatchHang.Side, letGo = false, tale = false,
                say = "혼자보다 여럿이 좋대요. 친구가 정말 많아요.", hint = "혼자는 안 다닌대요.\n낮에 우르르 지나가요." },
            new CatchInfo { id = "yellowtail", name = "방어", pier = false, sea = true, season = Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 50, big = 95, hang = CatchHang.Side, letGo = false, tale = false,
                say = "노란 띠를 둘렀어요. 제 스카프랑 비슷해요!", hint = "찬 바람이 불면 노란 띠를\n두른 친구가 온대요." },
            new CatchInfo { id = "tuna", name = "참다랑어", pier = false, sea = true, season = Season.Spring | Season.Summer, time = CatchTime.Day, sky = CatchSky.Any, small = 80, big = 180, hang = CatchHang.Side, letGo = false, tale = false,
                say = "멈추지 않고 헤엄친대요. 저는 상상만 해도 숨차요.", hint = "먼 바다에는 한 번도\n안 쉬는 친구가 있대요." },
            new CatchInfo { id = "spanish", name = "삼치", pier = false, sea = true, season = Season.Autumn | Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 45, big = 95, hang = CatchHang.Side, letGo = false, tale = false,
                say = "쌩 지나가서 인사를 못 할 뻔했어요.", hint = "가을 먼 바다에서는\n눈을 깜빡이면 안 돼요." },
            new CatchInfo { id = "anchovy", name = "멸치", pier = true, sea = false, season = Season.Spring | Season.Summer, time = CatchTime.Any, sky = CatchSky.Any, small = 6, big = 14, hang = CatchHang.Side, letGo = false, tale = false,
                say = "작아도 바다에서 꼭 필요한 친구예요.", hint = "날이 풀리면 아주 작은 친구가\n선착장까지 와요." },
            new CatchInfo { id = "seabream", name = "참돔", pier = true, sea = true, season = Season.Spring | Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 25, big = 75, hang = CatchHang.Side, letGo = false, tale = false,
                say = "분홍 옷에 파란 별을 뿌렸어요.", hint = "분홍 옷에 별을 뿌린\n친구를 본 적 있어요?" },
            new CatchInfo { id = "blackbream", name = "감성돔", pier = true, sea = false, season = Season.Spring | Season.Autumn | Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 22, big = 50, hang = CatchHang.Side, letGo = false, tale = false,
                say = "조심성이 많대요. 기다려 주면 와요.", hint = "조심성 많은 친구는\n조용히 기다리면 온대요." },
            new CatchInfo { id = "knifejaw", name = "돌돔", pier = false, sea = true, season = Season.Summer, time = CatchTime.Any, sky = CatchSky.Any, small = 22, big = 50, hang = CatchHang.Side, letGo = false, tale = false,
                say = "줄무늬가 일곱 개예요. 세다가 놓칠 뻔했어요.", hint = "여름 먼 바다에\n줄무늬 옷을 입은 친구가 살아요." },
            new CatchInfo { id = "rockfish", name = "볼락", pier = true, sea = false, season = Season.All, time = CatchTime.Night, sky = CatchSky.Any, small = 14, big = 28, hang = CatchHang.Side, letGo = false, tale = false,
                say = "눈이 커서 밤에도 잘 보인대요.", hint = "밤에는 눈 큰 친구들이\n마실을 나온대요." },
            new CatchInfo { id = "blackrock", name = "우럭", pier = true, sea = false, season = Season.All, time = CatchTime.Any, sky = CatchSky.Any, small = 20, big = 45, hang = CatchHang.Side, letGo = false, tale = false,
                say = "돌 옆에 있으면 돌인 줄 알겠어요.", hint = "선착장 말뚝 옆의 돌이\n가끔 움직인대요." },
            new CatchInfo { id = "seabass", name = "농어", pier = true, sea = true, season = Season.Summer, time = CatchTime.Any, sky = CatchSky.Any, small = 40, big = 90, hang = CatchHang.Side, letGo = false, tale = false,
                say = "늘씬해요. 물살을 좋아한대요.", hint = "여름 물살을 타고\n늘씬한 친구가 와요." },
            new CatchInfo { id = "mullet", name = "숭어", pier = true, sea = false, season = Season.Spring | Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 30, big = 65, hang = CatchHang.Side, letGo = false, tale = false,
                say = "갑자기 폴짝! 하늘이 궁금했나 봐요.", hint = "바다에서 폴짝!\n하늘이 궁금한 친구래요." },
            new CatchInfo { id = "damsel", name = "자리돔", pier = true, sea = false, season = Season.Spring | Season.Summer, time = CatchTime.Any, sky = CatchSky.Any, small = 8, big = 16, hang = CatchHang.Side, letGo = false, tale = false,
                say = "멀리 가지 않고 제자리에 산대요. 저랑 닮았어요.", hint = "멀리 안 가고 늘 그 자리에 사는\n작은 친구가 있대요." },
            new CatchInfo { id = "clown", name = "흰동가리", pier = false, sea = true, season = Season.All, time = CatchTime.Day, sky = CatchSky.Any, small = 6, big = 13, hang = CatchHang.Side, letGo = true, tale = false,
                say = "말미잘 집에 산대요. 집이 푹신하겠다.", hint = "먼 바다의 낮에는\n주황색 꼬마가 산책을 나와요." },
            new CatchInfo { id = "halibut", name = "넙치", pier = true, sea = true, season = Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 30, big = 75, hang = CatchHang.Back, letGo = false, tale = false,
                say = "모래 이불을 덮고 쉬는 걸 좋아해요.", hint = "겨울 바다 바닥에서\n모래 이불이 들썩였대요." },
            new CatchInfo { id = "flounder", name = "가자미", pier = true, sea = false, season = Season.Spring, time = CatchTime.Any, sky = CatchSky.Any, small = 18, big = 38, hang = CatchHang.Back, letGo = false, tale = false,
                say = "눈이 둘 다 오른쪽에 있어요. 넙치랑은 반대예요.", hint = "봄에는 눈이 오른쪽에 모인\n납작한 친구가 와요." },
            new CatchInfo { id = "ray", name = "가오리", pier = false, sea = true, season = Season.All, time = CatchTime.Any, sky = CatchSky.Any, small = 35, big = 80, hang = CatchHang.Back, letGo = false, tale = false,
                say = "날개로 바닷속을 날아다녀요.", hint = "먼 바다 밑에\n연처럼 나는 친구가 있어요." },
            new CatchInfo { id = "hairtail", name = "갈치", pier = true, sea = true, season = Season.All, time = CatchTime.Night, sky = CatchSky.Any, small = 50, big = 110, hang = CatchHang.Side, letGo = false, tale = false,
                say = "은빛 리본 같아요. 서서 헤엄친대요.", hint = "밤바다에 은빛 리본이\n서서 지나간대요." },
            new CatchInfo { id = "eel", name = "붕장어", pier = true, sea = false, season = Season.All, time = CatchTime.Night, sky = CatchSky.Any, small = 35, big = 85, hang = CatchHang.Side, letGo = false, tale = false,
                say = "옆구리에 하얀 점이 줄지어 있어요.", hint = "깜깜해지면 길쭉한 친구가\n선착장 밑을 지나가요." },
            new CatchInfo { id = "halfbeak", name = "학꽁치", pier = true, sea = false, season = Season.Autumn | Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 20, big = 38, hang = CatchHang.Side, letGo = false, tale = false,
                say = "턱이 뾰족해요. 끝에 빨간 점을 찍었네요.", hint = "코끝에 빨간 점을 찍은\n친구가 있대요. 찬 바람 불 때요." },
            new CatchInfo { id = "saury", name = "꽁치", pier = false, sea = true, season = Season.Autumn, time = CatchTime.Any, sky = CatchSky.Any, small = 22, big = 35, hang = CatchHang.Side, letGo = false, tale = false,
                say = "가을 바다 냄새가 나요.", hint = "가을이 깊으면\n먼 바다에서 반짝반짝해요." },
            new CatchInfo { id = "flying", name = "날치", pier = false, sea = true, season = Season.Summer, time = CatchTime.Day, sky = CatchSky.Any, small = 20, big = 35, hang = CatchHang.Side, letGo = false, tale = false,
                say = "바다에도 새가 있었네요!", hint = "여름 바다에서는\n물고기가 날기도 한대요!" },
            new CatchInfo { id = "puffer", name = "복어", pier = true, sea = true, season = Season.Spring | Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 15, big = 40, hang = CatchHang.Side, letGo = true, tale = false,
                say = "볼을 빵빵하게 부풀렸어요. 놀랐다면 미안해요.", hint = "놀라면 볼이 빵빵해지는\n친구가 있어요. 살살요." },
            new CatchInfo { id = "porcupine", name = "가시복", pier = false, sea = true, season = Season.Summer, time = CatchTime.Any, sky = CatchSky.Any, small = 15, big = 32, hang = CatchHang.Side, letGo = true, tale = false,
                say = "가시가 있지만 마음은 동그래요.", hint = "가시가 잔뜩인데\n마음은 동그란 친구가 있대요." },
            new CatchInfo { id = "sunfish", name = "개복치", pier = false, sea = true, season = Season.Spring | Season.Summer | Season.Autumn, time = CatchTime.Day, sky = CatchSky.Clear, small = 90, big = 210, hang = CatchHang.Side, letGo = true, tale = false,
                say = "물 위에 누워 해를 쬐는 걸 좋아한대요.", hint = "먼 바다에는 해를 쬐며\n누워 있는 친구가 있대요." },
            new CatchInfo { id = "filefish", name = "쥐치", pier = true, sea = true, season = Season.Summer, time = CatchTime.Any, sky = CatchSky.Any, small = 14, big = 28, hang = CatchHang.Side, letGo = false, tale = false,
                say = "머리에 작은 뿔이 있어요. 콕!", hint = "머리에 작은 뿔이 난\n친구를 조심해요. 콕!" },
            new CatchInfo { id = "johndory", name = "달고기", pier = false, sea = true, season = Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 22, big = 45, hang = CatchHang.Side, letGo = false, tale = false,
                say = "옆구리에 보름달이 떴어요.", hint = "겨울 먼 바다에서\n옆구리에 달이 뜬대요." },
            new CatchInfo { id = "monkfish", name = "아귀", pier = false, sea = true, season = Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 35, big = 80, hang = CatchHang.Side, letGo = false, tale = false,
                say = "무섭게 생겼는데, 웃고 있는 거래요.", hint = "무섭게 웃는 친구가 있대요.\n사실은 반가운 거래요." },
            new CatchInfo { id = "gurnard", name = "성대", pier = true, sea = true, season = Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 20, big = 38, hang = CatchHang.Side, letGo = false, tale = false,
                say = "나비 날개로 바다 바닥을 걸어 다녀요.", hint = "바다 바닥을 걸어 다니는\n나비가 있대요." },
            new CatchInfo { id = "seahorse", name = "해마", pier = true, sea = false, season = Season.Summer, time = CatchTime.Any, sky = CatchSky.Any, small = 6, big = 12, hang = CatchHang.Stand, letGo = true, tale = false,
                say = "꼬리로 풀을 꼭 잡고 있어요. 손잡는 것 같아요.", hint = "여름 선착장 밑에\n아주 작은 말이 산대요." },
            new CatchInfo { id = "squid", name = "오징어", pier = true, sea = true, season = Season.Summer | Season.Autumn, time = CatchTime.Night, sky = CatchSky.Any, small = 15, big = 32, hang = CatchHang.Side, letGo = false, tale = false,
                say = "불빛을 좋아해요. 우리 등불 보고 왔나 봐요.", hint = "밤에 등불을 켜 두면\n불빛을 보고 오는 친구가 있어요." },
            new CatchInfo { id = "octopus", name = "문어", pier = true, sea = true, season = Season.Summer | Season.Winter, time = CatchTime.Any, sky = CatchSky.Any, small = 30, big = 80, hang = CatchHang.Front, letGo = false, tale = false,
                say = "악수를 여덟 번이나 했어요.", hint = "악수를 여덟 번 하는\n친구를 만나 보고 싶어요." },
            new CatchInfo { id = "crab", name = "꽃게", pier = true, sea = false, season = Season.Spring | Season.Autumn, time = CatchTime.Any, sky = CatchSky.Any, small = 10, big = 20, hang = CatchHang.Front, letGo = false, tale = false,
                say = "옆으로 걸어도 가고 싶은 데로 가요.", hint = "봄가을에는 옆으로 걷는\n친구가 선착장에 놀러 와요." },
            new CatchInfo { id = "shrimp", name = "대하", pier = true, sea = false, season = Season.Autumn, time = CatchTime.Any, sky = CatchSky.Any, small = 12, big = 24, hang = CatchHang.Side, letGo = false, tale = false,
                say = "수염이 저보다 길어요!", hint = "가을이면 수염이 아주 긴\n친구가 온대요." },
            new CatchInfo { id = "starlight", name = "별빛 물고기", pier = false, sea = true, season = Season.All, time = CatchTime.Night, sky = CatchSky.Clear, small = 18, big = 30, hang = CatchHang.Side, letGo = true, tale = true,
                say = "밤하늘이 비친 줄 알았는데, 물고기였어요.", hint = "별이 많은 밤, 먼 바다에는\n별이 헤엄친대요." },
            new CatchInfo { id = "rainbow", name = "무지개 물고기", pier = true, sea = true, season = Season.All, time = CatchTime.Any, sky = CatchSky.AfterRain, small = 18, big = 30, hang = CatchHang.Side, letGo = true, tale = true,
                say = "비가 그치면 색을 나눠 주러 온대요.", hint = "비가 그친 뒤에\n바다를 본 적 있어요?" },
            new CatchInfo { id = "cloud", name = "구름 물고기", pier = true, sea = true, season = Season.All, time = CatchTime.Any, sky = CatchSky.Mist, small = 18, big = 30, hang = CatchHang.Side, letGo = true, tale = true,
                say = "만져 보고 싶었는데, 몽글몽글 흩어졌어요.", hint = "새벽이나 안개 낀 날에는\n바다에도 구름이 산대요." },
            new CatchInfo { id = "lantern", name = "등불 물고기", pier = true, sea = false, season = Season.All, time = CatchTime.Night, sky = CatchSky.Snow, small = 18, big = 30, hang = CatchHang.Side, letGo = true, tale = true,
                say = "바닷속에도 따뜻한 집이 있나 봐요.", hint = "눈 오는 밤, 바닷속에\n불 켜진 창문이 있대요." },
        };

        public static CatchInfo Find(string id) { return Array.Find(All, c => c.id == id); }

        /// <summary>바구니에 담긴 물고기의 이름표 (InventoryData.items)</summary>
        public static string ItemOf(CatchInfo c) { return "fish_" + c.id; }

        // ---------- 지금의 바다 ----------

        public static Season Now
        {
            get
            {
                int m = DateTime.Now.Month;
                return m >= 3 && m <= 5 ? Season.Spring : m >= 6 && m <= 8 ? Season.Summer : m >= 9 && m <= 11 ? Season.Autumn : Season.Winter;
            }
        }

        private const string RainKey = "fish_last_rain";

        /// <summary>비가 오는 동안 가끔 불러 주세요. 비 갠 뒤를 알려고 마지막으로 비가 온 때를 적어 둬요</summary>
        public static void NoteRain() { PlayerPrefs.SetString(RainKey, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString()); }

        /// <summary>비가 그치고 하루가 지나지 않았는지</summary>
        public static bool AfterRain
        {
            get
            {
                long at;
                if (GardenWeather.Falling || !long.TryParse(PlayerPrefs.GetString(RainKey, ""), out at)) return false;
                long gone = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - at;
                return gone >= 0 && gone < 86400;
            }
        }

        private static bool Sky(CatchSky s, float night, float dawn)
        {
            switch (s)
            {
                case CatchSky.Clear: return !GardenWeather.Falling && GardenWeather.Now.overcast < 0.55f;
                case CatchSky.AfterRain: return AfterRain;
                case CatchSky.Mist: return dawn > 0.2f || GardenWeather.Id == EnvironmentId.LightMist || GardenWeather.Id == EnvironmentId.QuietMorning;
                case CatchSky.Snow: return GardenWeather.Id == EnvironmentId.Snow;
                default: return true;
            }
        }

        /// <summary>지금 얼마나 잘 오는지. 0이면 오지 않아요</summary>
        public static float Chance(CatchInfo c, bool atSea)
        {
            if (!(atSea ? c.sea : c.pier)) return 0f;
            float night, dusk, dawn;
            TimeOfDay.Get(out night, out dusk, out dawn);
            bool dark = night > 0.5f, time = c.time == CatchTime.Any || (c.time == CatchTime.Night) == dark, sky = Sky(c.sky, night, dawn);
            if (c.tale) return time && sky ? 12f : 0f;
            float w = (c.season & Now) != 0 ? 10f : 0.7f;
            if (c.season == Season.All) w = 6f;
            if (!time) w *= 0.06f; else if (c.time == CatchTime.Night) w *= 1.6f;
            if (!sky) w *= 0.15f;
            if (!FishLog.Met(c)) w *= 1.7f;
            return w;
        }

        /// <summary>이번에 올 친구를 골라요. 방금 만난 친구(last)는 잘 나오지 않아요</summary>
        public static CatchInfo Pick(bool atSea, string last)
        {
            float sum = 0f;
            foreach (CatchInfo c in All) sum += Weight(c, atSea, last);
            float at = UnityEngine.Random.value * sum;
            foreach (CatchInfo c in All)
            {
                float w = Weight(c, atSea, last);
                if (w <= 0f) continue;
                at -= w;
                if (at <= 0f) return c;
            }
            return All[1];
        }

        private static float Weight(CatchInfo c, bool atSea, string last) { return Chance(c, atSea) * (c.id == last ? 0.15f : 1f); }

        /// <summary>크기 (cm). 가운데쯤이 가장 흔하고, 아주 작거나 큰 친구는 드물어요</summary>
        public static float SizeOf(CatchInfo c)
        {
            float k = (UnityEngine.Random.value + UnityEngine.Random.value + UnityEngine.Random.value) / 3f;
            if (UnityEngine.Random.value < 0.06f) k = UnityEngine.Random.Range(0.85f, 1f);
            float cm = Mathf.Lerp(c.small, c.big, k);
            return cm < 20f ? Mathf.Round(cm * 2f) * 0.5f : Mathf.Round(cm);
        }

        public static string SizeText(float cm) { return cm.ToString(cm % 1f > 0.01f ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + "cm"; }

        /// <summary>그날의 모습: "가을 저녁", "비 오는 낮"</summary>
        public static string Scene()
        {
            float h = TimeOfDay.Hour;
            string time = h < 5f || h >= 21f ? "밤" : h < 7f ? "새벽" : h < 11f ? "아침" : h < 17f ? "낮" : h < 19f ? "해 질 무렵" : "저녁";
            if (GardenWeather.Raining) return "비 오는 " + time;
            if (GardenWeather.Id == EnvironmentId.Snow) return "눈 오는 " + time;
            Season s = Now;
            return (s == Season.Spring ? "봄 " : s == Season.Summer ? "여름 " : s == Season.Autumn ? "가을 " : "겨울 ") + time;
        }

        /// <summary>아직 못 만난 친구의 귀띔. 지금 만날 수 있는 친구를 먼저, 날마다 조금씩 바뀌어요</summary>
        public static List<CatchInfo> Hints(int most)
        {
            List<CatchInfo> left = new List<CatchInfo>();
            foreach (CatchInfo c in All) if (!FishLog.Met(c)) left.Add(c);
            int day = DateTime.Now.DayOfYear;
            left.Sort((a, b) =>
            {
                int x = Mathf.Max(Chance(a, false), Chance(a, true)) > 5f ? 0 : 1, y = Mathf.Max(Chance(b, false), Chance(b, true)) > 5f ? 0 : 1;
                return x != y ? x - y : Mix(a.id, day).CompareTo(Mix(b.id, day));
            });
            if (left.Count > most) left.RemoveRange(most, left.Count - most);
            return left;
        }

        private static int Mix(string id, int day)
        {
            int h = day * 7919;
            foreach (char c in id) h = (h * 31 + c) & 0xffffff;
            return (h * 1103 + 12345) & 0xffff;
        }
    }
}
