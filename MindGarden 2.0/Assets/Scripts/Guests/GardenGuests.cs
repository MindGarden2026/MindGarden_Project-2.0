using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    /// <summary>정원에 들르는 손님 한 종류의 이야기</summary>
    public class GuestInfo
    {
        public string id;           // PetDefinition.id, 도감에 적히는 이름표
        public string[] plants;     // 좋아하는 식물 (PlantData.id). 특별한 식물은 원래 식물과 같게 봐요
        public bool rain;           // 비 오는 날에도 와요
        public string come;         // 왔을 때 ({plant}는 이끌린 식물 이름)
        public string likes;        // 도감과 창에 보이는 한 줄
        public string[] greet;      // 인사했을 때
    }

    // 정원 손님: 좋아하는 식물이 꽤 자라 있으면 가끔 한 마리가 들러서 곁에서 쉬다 가요.
    //  - 해 줄 일은 없어요. 인사하거나 같이 사진을 찍을 수 있고, 놓쳐도 잃는 것이 없고 놓쳤다고 알리지도 않아요.
    //  - 만난 손님은 도감 [친구들]에 남아요 (ProgressData.metGuests). 못 만난 손님은 어디에도 보이지 않아요.
    //  - 움직임은 반려동물(Pet)과 같고, 식물 둘레를 벗어나지 않아요. 집 안, 산책, 친구 정원에서는 보이지 않아요.
    public class GardenGuests : MonoBehaviour
    {
        public static readonly GuestInfo[] Book =
        {
            new GuestInfo { id = "hedgehog", plants = new[] { "apple", "strawberry", "blueberry" }, come = "{plant} 냄새를 맡고 고슴도치가 놀러 왔어요.", likes = "사과나무, 딸기, 블루베리를 좋아해요.",
                greet = new[] { "코를 킁킁거리며 인사했어요.", "가시를 살며시 눕혀 주었어요.", "작은 발로 한 걸음 다가왔어요." } },
            new GuestInfo { id = "squirrel", plants = new[] { "maple", "pumpkin", "corn" }, come = "{plant} 곁에 다람쥐가 놀러 왔어요.", likes = "단풍나무, 호박, 옥수수를 좋아해요.",
                greet = new[] { "꼬리를 살랑 흔들었어요.", "귀를 쫑긋 세우고 바라봤어요.", "볼을 오물오물 움직였어요." } },
            new GuestInfo { id = "bluebird", plants = new[] { "sunflower", "cherry", "dandelion" }, come = "{plant} 곁에 파랑새가 내려앉았어요.", likes = "해바라기, 벚나무, 민들레를 좋아해요.",
                greet = new[] { "날개를 파닥이며 반겨 주었어요.", "고개를 갸웃하며 바라봤어요.", "짧은 노래를 불러 주었어요." } },
            new GuestInfo { id = "frog", plants = new[] { "hydrangea", "tomato" }, rain = true, come = "{plant} 그늘에 개구리가 놀러 왔어요.", likes = "수국과 토마토, 비 오는 날을 좋아해요.",
                greet = new[] { "폴짝 뛰며 인사했어요.", "잎 모자를 살짝 들썩였어요.", "눈을 끔뻑이며 웃었어요." } },
            new GuestInfo { id = "fox", plants = new[] { "lavender", "rose", "cosmos" }, come = "{plant} 향기를 따라 여우가 놀러 왔어요.", likes = "라벤더, 장미, 코스모스를 좋아해요.",
                greet = new[] { "꼬리를 살랑 흔들었어요.", "조심조심 한 걸음 다가왔어요.", "눈을 가늘게 뜨고 웃었어요." } },
        };
        private const string RainLine = "빗소리를 듣고 개구리가 놀러 왔어요.";

        [Tooltip("손님 종류 (모델과 그림). 이야기는 위의 Book에서 id로 찾아요")]
        [SerializeField] private PetDefinition[] kinds = new PetDefinition[0];
        [SerializeField] private PetKeeper pets;
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private GardenTrees trees;
        [SerializeField] private HomeController home;
        [SerializeField] private WalkMap map;
        [SerializeField] private SeedPickerUI messages;
        [Header("들르는 때 (초)")]
        [Tooltip("게임을 켜고 처음 손님이 오기까지")]
        [SerializeField] private Vector2 firstWait = new Vector2(20f, 60f);
        [Tooltip("손님이 가고 다음 손님이 오기까지")]
        [SerializeField] private Vector2 wait = new Vector2(240f, 540f);
        [Tooltip("머무는 시간")]
        [SerializeField] private Vector2 stay = new Vector2(300f, 480f);

        private struct Call { public GuestInfo info; public Vector3 at; public string line; }

        private Pet guest;
        private GuestInfo now;
        private string last = "";
        private float clock;            // 정원에 있는 동안만 흘러요
        private bool leaving;

        public Pet Here { get { return guest != null && !leaving && guest.gameObject.activeSelf ? guest : null; } }
        /// <summary>지금 온 손님의 이야기</summary>
        public GuestInfo Info { get { return now; } }

        public static GuestInfo InfoOf(string id)
        {
            foreach (GuestInfo g in Book) if (g.id == id) return g;
            return null;
        }

        /// <summary>도감에 보일 손님 (만난 것만)</summary>
        public List<PetDefinition> Met()
        {
            List<PetDefinition> list = new List<PetDefinition>();
            foreach (PetDefinition d in kinds) if (d != null && ProgressStore.Data.metGuests.Contains(d.id)) list.Add(d);
            return list;
        }

        private const string DayKey = "guest_day", WhoKey = "guest_who";

        /// <summary>찻집에 부를 손님: 오늘 정원에 들른 손님. 없으면 만난 적 있는 손님 가운데 날마다 하나, 아무도 못 만났으면 null</summary>
        public PetDefinition ForTea()
        {
            List<PetDefinition> met = Met();
            if (met.Count == 0) return null;
            if (PlayerPrefs.GetString(DayKey, "") == DateTime.Now.ToString("yyyy-MM-dd"))
            {
                PetDefinition d = met.Find(x => x.id == PlayerPrefs.GetString(WhoKey, ""));
                if (d != null) return d;
            }
            return met[DateTime.Now.DayOfYear % met.Count];
        }

        public PetDefinition DefinitionOf(string id) { return Array.Find(kinds, k => k != null && k.id == id); }

        private void Start() { clock = UnityEngine.Random.Range(firstWait.x, firstWait.y); }

        private bool InGarden { get { return !home.Inside && !MeadowController.Active && !VisitController.Active; } }

        private bool Calm { get { return InGarden && !home.IsMoving && !pets.Quiet && !TitleUI.Showing && !TutorialState.Running && !GardenUIBase.AnyWindowOpen; } }

        private void Update()
        {
            if (guest != null && guest.gameObject.activeSelf != InGarden) guest.gameObject.SetActive(InGarden);
            if (!Calm || leaving) return;
            clock -= Time.deltaTime;
            if (clock > 0f) return;
            if (guest != null) { Leave(); return; }
            clock = UnityEngine.Random.Range(wait.x, wait.y) * 0.4f;       // 올 손님이 없으면 조금 뒤에 다시 봐요
            Call call;
            if (Choose(out call)) Come(call);
        }

        // ---------- 누가 올지 ----------

        private bool Choose(out Call call)
        {
            call = new Call();
            List<Call> calls = new List<Call>();
            foreach (GardenPlots.Plot p in plots.All)
            {
                int stage;
                PlantData plant = plants.PlantAt(p, out stage);
                if (plant != null && stage >= 2) Ask(calls, plant, GardenPlots.CellCenter(p.cell));
            }
            foreach (GardenTrees.Tree t in trees.All)
            {
                PlantData plant = trees.PlantOf(t);
                if (plant != null) Ask(calls, plant, GardenPlots.CellCenter(t.Cell));
            }
            GuestInfo frog = InfoOf("frog");
            if (GardenWeather.Raining)
            {
                calls.RemoveAll(c => !c.info.rain);         // 비가 오면 개구리만 와요
                if (calls.Count == 0) calls.Add(new Call { info = frog, at = pets.PlayerAt, line = RainLine });
            }
            if (calls.Count == 0) return false;

            // 종류마다 한 번씩만 견줘요. 아직 못 만난 손님이 조금 더 자주 오고, 방금 다녀간 손님은 쉬어요
            List<string> met = ProgressStore.Data.metGuests;
            float sum = 0f;
            Dictionary<string, float> weight = new Dictionary<string, float>();
            foreach (Call c in calls)
            {
                if (weight.ContainsKey(c.info.id)) continue;
                float w = (met.Contains(c.info.id) ? 1f : 3f) * (c.info.id == last ? 0.2f : 1f);
                weight[c.info.id] = w;
                sum += w;
            }
            float r = UnityEngine.Random.value * sum;
            string pick = calls[0].info.id;
            foreach (KeyValuePair<string, float> k in weight)
            {
                pick = k.Key;
                r -= k.Value;
                if (r <= 0f) break;
            }
            List<Call> mine = calls.FindAll(c => c.info.id == pick);
            call = mine[UnityEngine.Random.Range(0, mine.Count)];
            return true;
        }

        private static void Ask(List<Call> calls, PlantData plant, Vector3 at)
        {
            string id = plant.IsRare ? plant.rareOf : plant.IsMix ? plant.mixOf : plant.id;
            foreach (GuestInfo g in Book)
                if (Array.IndexOf(g.plants, id) >= 0) calls.Add(new Call { info = g, at = at, line = g.come.Replace("{plant}", plant.displayName) });
        }

        // ---------- 오고 가기 ----------

        private void Come(Call call)
        {
            PetDefinition def = Array.Find(kinds, k => k != null && k.id == call.info.id);
            Vector3 near, from;
            if (def == null || !SpotAround(call.at, 0.65f, 1.3f, out near) || !SpotAround(near, 1.8f, 3.2f, out from)) return;
            Pet p = pets.Host(def);
            if (p == null) return;
            guest = p;
            now = call.info;
            last = now.id;
            PlayerPrefs.SetString(DayKey, DateTime.Now.ToString("yyyy-MM-dd"));
            PlayerPrefs.SetString(WhoKey, now.id);
            p.Warp(from, Yaw(near - from));
            p.Stay(near, 1.1f);
            StartCoroutine(Appear(p, true));
            clock = UnityEngine.Random.Range(stay.x, stay.y);

            List<string> met = ProgressStore.Data.metGuests;
            if (!met.Contains(now.id))
            {
                met.Add(now.id);
                ProgressStore.Save();
                AudioManager.Play(SfxId.Discover, 0.2f);
            }
            messages.Toast(call.line);
        }

        private void Leave()
        {
            leaving = true;
            Vector3 to;
            Pet p = guest;
            if (!SpotAround(p.transform.position, 1.8f, 3.2f, out to)) { StartCoroutine(Gone(p)); return; }
            p.Depart(to, () => StartCoroutine(Gone(p)));
        }

        private IEnumerator Gone(Pet p)
        {
            yield return Appear(p, false);
            if (p != null) Destroy(p.gameObject);
            guest = null;
            now = null;
            leaving = false;
            clock = UnityEngine.Random.Range(wait.x, wait.y);
        }

        private static IEnumerator Appear(Pet p, bool come)
        {
            const float time = 0.45f;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                if (p == null) yield break;
                float k = Mathf.SmoothStep(0f, 1f, t / time);
                p.transform.localScale = Vector3.one * Mathf.Max(0.02f, come ? k : 1f - k);
                yield return null;
            }
            if (p != null) p.transform.localScale = Vector3.one * (come ? 1f : 0.02f);
        }

        private bool SpotAround(Vector3 center, float from, float to, out Vector3 spot)
        {
            spot = center;
            for (int i = 0; i < 24; i++)
            {
                float a = UnityEngine.Random.value * Mathf.PI * 2f, far = UnityEngine.Random.Range(from, to);
                Vector3 want = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * far, p = map.Clamp(want);
                p.y = want.y = 0f;
                if ((p - want).sqrMagnitude > 0.01f || !map.CanRest(p)) continue;
                spot = p;
                return true;
            }
            return false;
        }

        private static float Yaw(Vector3 to)
        {
            to.y = 0f;
            return to.sqrMagnitude > 0.001f ? Quaternion.LookRotation(to).eulerAngles.y : 180f;
        }

        // ---------- 누르기 ----------

        public bool Hit(Ray ray, out float distance)
        {
            distance = float.MaxValue;
            return Here != null && guest.Hit(ray, out distance);
        }

        /// <summary>인사하기: 폴짝 반기고 하트가 떠올라요. 손님이 한 몸짓을 돌려줘요</summary>
        public string Greet()
        {
            if (Here == null) return "";
            pets.Greet(guest);
            return now.greet[UnityEngine.Random.Range(0, now.greet.Length)];
        }

#if UNITY_EDITOR
        /// <summary>손님을 바로 불러요 (시험용). null이면 지금 손님이 떠나요</summary>
        public void Preview(string id)
        {
            if (!Calm || leaving) { Debug.Log("[정원 손님] 정원에서 창을 모두 닫고, 앞 손님이 떠난 뒤에 불러 주세요."); return; }
            if (guest != null)
            {
                Leave();
                if (id != null) Debug.Log("[정원 손님] 지금 손님을 먼저 보냈어요. 잠시 뒤에 다시 불러 주세요.");
                return;
            }
            GuestInfo info = InfoOf(id);
            if (info != null) Come(new Call { info = info, at = pets.PlayerAt, line = info.rain ? RainLine : info.come.Replace("{plant}", "꽃") });
        }
#endif

        /// <summary>창을 보는 동안에는 떠나지 않아요</summary>
        public void KeepHere() { clock = Mathf.Max(clock, 60f); }
    }
}
