using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    /// <summary>산책길에서 주울 수 있는 물건 한 가지 (이름과 글)</summary>
    public class FindInfo
    {
        public string id, name, about;
        public bool beach;          // 바닷가에서 나와요 (아니면 초원)
    }

    // 산책길의 작은 발견
    //  - 하루에 초원 두세 개, 바닷가 한두 개가 길 위와 모래사장에서 은은하게 반짝여요. 날이 바뀌면 새로 놓여요.
    //  - 몇 개 남았는지, 놓쳤는지는 알려 주지 않아요. 주우면 도감의 [발견]에 조용히 남아요.
    //  - 바람에 온 씨앗은 심을 수 있는 씨앗 하나를, 유리병 편지는 짧은 글을 줘요.
    //  - 종류를 더하려면: 아래 Book에 한 줄을 더하고, 장면 만들기의 FindFiles에 같은 순서로 모델 이름을 더해 주세요.
    public class WalkFinds : MonoBehaviour
    {
        public const string Seedbag = "seedbag", Bottle = "bottle";

        public static readonly FindInfo[] Book =
        {
            new FindInfo { id = "feather_blue", name = "파란 깃털", about = "하늘 한 조각이 내려앉은 것 같아요.\n어떤 새가 두고 갔을까요?" },
            new FindInfo { id = "feather_white", name = "하얀 깃털", about = "손바닥에 올려도 무게가 느껴지지 않아요.\n마음도 이만큼 가벼웠으면." },
            new FindInfo { id = "clover", name = "네잎클로버", about = "찾으려던 게 아니라 그냥 눈에 들어왔어요.\n행운은 가끔 그렇게 와요." },
            new FindInfo { id = "acorn", name = "도토리", about = "커다란 나무가 이 안에 웅크리고 있어요.\n서두르지 않고요." },
            new FindInfo { id = "pinecone", name = "솔방울", about = "맑은 날엔 활짝 열리고, 비 오는 날엔 꼭 닫아요.\n솔방울도 날씨를 타요." },
            new FindInfo { id = "stone_heart", name = "하트 조약돌", about = "오래 구르다 보니 이런 모양이 됐대요.\n모난 데가 하나도 없어요." },
            new FindInfo { id = Seedbag, name = "바람에 온 씨앗", about = "바람이 어디선가 데려온 작은 주머니예요.\n안에 심을 수 있는 씨앗이 들어 있어요." },
            new FindInfo { id = "shell", name = "조개껍데기", about = "파도가 남긴 부채예요.\n결마다 바다가 지나간 자국이 있어요.", beach = true },
            new FindInfo { id = "conch", name = "소라", about = "귀에 대면 바다 소리가 나요.\n멀리 가서도 들을 수 있는 바다예요.", beach = true },
            new FindInfo { id = "seaglass", name = "바다유리", about = "깨진 유리였는데 바다가 오래 어루만져 줬어요.\n이제는 하나도 날카롭지 않아요.", beach = true },
            new FindInfo { id = "stone_stripe", name = "줄무늬 조약돌", about = "하얀 줄은 돌이 한 번 갈라졌다 아문 자리래요.\n그래서 더 예뻐요.", beach = true },
            new FindInfo { id = Bottle, name = "유리병 편지", about = "누군가 띄워 보낸 짧은 편지예요.\n주울 때마다 다른 글이 들어 있어요.", beach = true },
        };

        // ※ AI가 쓴 초안이에요. 출시 전에 사람이 꼭 검수해 주세요
        private static readonly string[] Letters =
        {
            "이 편지를 줍는 분께.\n오늘 하루도 여기까지 오느라 애썼어요.",
            "바다는 매일 같은 자리인데\n매일 다르게 보여요. 당신도 그래요.",
            "답장은 안 해도 괜찮아요.\n그냥 누군가 당신을 생각했다는 것만요.",
            "저도 마음이 무거운 날 이 병을 띄웠어요.\n지금은 조금 나아졌어요.",
            "파도가 그래요. 왔다가도 가요.\n힘든 마음도 그럴 거예요.",
            "천천히 읽어도 되는 편지예요.\n짧지만요.",
            "여기 바람 좋지요?\n숨 한 번 크게 쉬고 가요.",
            "잘하지 않아도 되는 날도 있어요.\n오늘이 그런 날이면 좋겠어요.",
            "당신이 있는 쪽으로\n좋은 바람이 불기를 바라요.",
        };

        private class Item
        {
            public FindSave save;
            public int kind;
            public Transform view;
            public SpriteRenderer glint, second;
            public float phase;
        }

        private const float SpriteReach = 24f, PickDistance = 1.6f, Gap = 4f;

        [SerializeField] private MeadowNav nav;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private PlayerActions actions;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private WalkUI ui;
        [SerializeField] private FindUI card;
        [SerializeField] private Camera cam;
        [Tooltip("Book과 같은 순서의 모델과 도감 그림")]
        [SerializeField] private GameObject[] models = new GameObject[0];
        [SerializeField] private Sprite[] icons = new Sprite[0];
        [SerializeField] private Sprite sparkle;

        private readonly List<Item> items = new List<Item>();
        private string lastLetter;

        /// <summary>물건을 주웠을 때 (물건, 처음 주운 것인지)</summary>
        public static event Action<FindInfo, bool> Picked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Picked = null; }

        public Sprite IconOf(int kind) { return kind >= 0 && kind < icons.Length ? icons[kind] : null; }

        private void OnEnable() { Refresh(); }

        // ---------- 놓기 ----------

        private void Refresh()
        {
            ProgressData d = ProgressStore.Data;
            if (d.finds == null) d.finds = new List<FindSave>();
            if (d.metFinds == null) d.metFinds = new List<string>();
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (d.findDay != today)
            {
                d.findDay = today;
                Scatter(d);
                ProgressStore.Save();
            }
            Show(d);
        }

        /// <summary>시험용: 오늘 것을 새로 놓아요 (DEV 패널)</summary>
        public void Renew()
        {
            Scatter(ProgressStore.Data);
            ProgressStore.Save();
            Show(ProgressStore.Data);
        }

        private void Scatter(ProgressData d)
        {
            d.finds.Clear();
            Fill(d, false, UnityEngine.Random.Range(2, 4));
            Fill(d, true, d.finds.Count >= 3 ? 1 : UnityEngine.Random.Range(1, 3));
        }

        private void Fill(ProgressData d, bool beach, int count)
        {
            List<int> bag = new List<int>();
            for (int i = 0; i < Book.Length; i++)
            {
                if (Book[i].beach != beach) continue;
                bag.Add(i);
                if (!d.metFinds.Contains(Book[i].id)) bag.Add(i);       // 아직 못 만난 것이 조금 더 자주 나와요
            }
            for (int n = 0; n < count && bag.Count > 0; n++)
            {
                Vector3 at;
                if (!FindPlace(d, beach, out at)) return;
                int kind = bag[UnityEngine.Random.Range(0, bag.Count)];
                bag.RemoveAll(k => k == kind);          // 하루에 같은 것은 하나만
                d.finds.Add(new FindSave { id = Book[kind].id, x = at.x, z = at.z });
            }
        }

        // 풀에 가리지 않게 길 위나 모래 위에서 골라요. 자리는 초원 가운데에서 본 값이에요
        private bool FindPlace(ProgressData d, bool beach, out Vector3 at)
        {
            Vector3 o = transform.position;
            for (int i = 0; i < 600; i++)
            {
                at = beach ? new Vector3(UnityEngine.Random.Range(-16f, 16f), 0f, UnityEngine.Random.Range(18f, 27f))
                           : new Vector3(UnityEngine.Random.Range(-5f, 5f), 0f, UnityEngine.Random.Range(-12f, 17f));
                float sea = nav.ToSea(o + at);
                if (beach ? sea < 1.6f || sea > 6.4f : sea < 9.5f) continue;
                if (!nav.IsFree(o + at) || nav.GrassAt(at.x, at.z) > 0.05f) continue;
                bool far = true;
                foreach (FindSave f in d.finds) far &= (f.x - at.x) * (f.x - at.x) + (f.z - at.z) * (f.z - at.z) > Gap * Gap;
                foreach (Vector3 s in WalkRest.Stands) far &= new Vector2(s.x - at.x, s.z - at.z).magnitude > 1.2f;
                if (far) return true;
            }
            at = Vector3.zero;
            return false;
        }

        private void Show(ProgressData d)
        {
            foreach (Item i in items) if (i.view != null) Destroy(i.view.gameObject);
            items.Clear();
            foreach (FindSave f in d.finds)
            {
                int kind = Array.FindIndex(Book, b => b.id == f.id);
                if (f.taken || kind < 0 || kind >= models.Length) continue;
                Item item = new Item { save = f, kind = kind, phase = UnityEngine.Random.value * 6f };
                GameObject go = new GameObject("Find_" + f.id);
                item.view = go.transform;
                item.view.SetParent(transform, false);
                Vector3 p = nav.Ground(transform.position + new Vector3(f.x, 0f, f.z));
                // 비탈에 맞춰 살짝 기울여요
                Vector3 slope = new Vector3(nav.HeightAt(p + Vector3.left * 0.15f) - nav.HeightAt(p + Vector3.right * 0.15f), 0.3f, nav.HeightAt(p + Vector3.back * 0.15f) - nav.HeightAt(p + Vector3.forward * 0.15f));
                item.view.SetPositionAndRotation(p, Quaternion.FromToRotation(Vector3.up, slope.normalized) * Quaternion.Euler(0f, 180f + (f.x * 47f + f.z * 31f) % 50f, 0f));
                if (models[kind] != null) Instantiate(models[kind], item.view, false);
                item.glint = Glint(item.view);
                item.second = Glint(item.view);
                items.Add(item);
            }
        }

        private SpriteRenderer Glint(Transform parent)
        {
            SpriteRenderer s = new GameObject("Glint").AddComponent<SpriteRenderer>();
            s.transform.SetParent(parent, false);
            s.sprite = sparkle;
            return s;
        }

        // ---------- 반짝임 ----------

        private void LateUpdate()
        {
            foreach (Item i in items)
            {
                float far = Vector3.Distance(cam.transform.position, i.view.position);
                float show = Mathf.Clamp01((SpriteReach - far) / 6f) * Mathf.Clamp01((far - 1.2f) / 1.2f);
                float t = Time.time + i.phase;
                bool still = Accessibility.ReduceMotion;
                Twinkle(i.glint, i.view.position + new Vector3(0.05f, 0.20f, 0f), still ? 0.6f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.7f)), 3f), show, far);
                Twinkle(i.second, i.view.position + new Vector3(-0.08f, 0.11f, 0.04f), still ? 0f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 1.7f + 2.4f)), 3f) * 0.7f, show, far);
            }
        }

        private void Twinkle(SpriteRenderer s, Vector3 at, float k, float show, float far)
        {
            bool on = k * show > 0.02f;
            if (s.enabled != on) s.enabled = on;
            if (!on) return;
            s.transform.SetPositionAndRotation(at, cam.transform.rotation);
            float size = (0.10f + 0.14f * k) * (1f + far * 0.06f);          // 멀리서도 보이게 조금 커져요
            s.transform.localScale = Vector3.one * (size / Mathf.Max(0.01f, s.sprite.bounds.size.x));
            s.color = new Color(1f, 1f, 1f, k * show * 0.9f);
        }

        // ---------- 줍기 ----------

        private Item Nearest()
        {
            Item found = null;
            float best = PickDistance;
            foreach (Item i in items)
            {
                Vector3 to = i.view.position - mover.transform.position;
                to.y = 0f;
                if (to.magnitude < best) { best = to.magnitude; found = i; }
            }
            return found;
        }

        private void Update() { ui.ShowPick(!WalkRest.Resting && !actions.IsPlaying && !MeadowController.Instance.IsMoving && Nearest() != null); }

        /// <summary>반짝이는 물건을 눌렀으면 true</summary>
        public bool OnTap(Ray ray)
        {
            foreach (Item i in items)
            {
                if (!new Bounds(i.view.position + Vector3.up * 0.12f, new Vector3(0.75f, 0.5f, 0.75f)).IntersectRay(ray)) continue;
                Go(i);
                return true;
            }
            return false;
        }

        /// <summary>가까이 있는 물건을 주워요</summary>
        public void PickNear()
        {
            Item i = Nearest();
            if (i != null && !actions.IsPlaying) Go(i);
        }

        private void Go(Item i)
        {
            Vector3 p = i.view.position, away = mover.transform.position - p;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            Vector3 stand = nav.NearestFree(nav.Clamp(p + away.normalized * 0.40f));
            mover.WalkTo(stand, p, () => actions.Harvest(p, () => Take(i)));
        }

        private void Take(Item i)
        {
            if (i.save.taken) return;
            i.save.taken = true;
            items.Remove(i);
            Destroy(i.view.gameObject);

            FindInfo info = Book[i.kind];
            ProgressData d = ProgressStore.Data;
            bool first = !d.metFinds.Contains(info.id);
            if (first) d.metFinds.Add(info.id);
            string text = info.about;
            if (info.id == Seedbag)
            {
                List<PlantData> kinds = new List<PlantData>();
                foreach (PlantData p in plants.Types) if (p != null && !p.IsSpecial) kinds.Add(p);
                if (kinds.Count > 0)
                {
                    PlantData p = kinds[UnityEngine.Random.Range(0, kinds.Count)];
                    plants.Seeds.AddSeeds(p.id, 1);
                    text = p.displayName + " 씨앗이 하나 들어 있어요.\n정원의 빈 밭에 심을 수 있어요.";
                }
            }
            else if (info.id == Bottle)
            {
                do text = Letters[UnityEngine.Random.Range(0, Letters.Length)]; while (text == lastLetter);
                lastLetter = text;
            }
            ProgressStore.Save();
            AudioManager.Play(first ? SfxId.Discover : SfxId.Harvest);
            card.Show(IconOf(i.kind), info.name, text, first);
            if (Picked != null) Picked(info, first);
        }
    }
}
