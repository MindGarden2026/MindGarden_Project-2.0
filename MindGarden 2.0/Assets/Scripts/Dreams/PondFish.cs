using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 연못의 물고기
    //  - 물가를 치우면 두 마리, 데크가 생기면 네 마리, 다 되살리면 일곱 마리가 천천히 헤엄쳐요.
    //  - 데크에 가만히 앉아 있으면 한 마리씩 다가와요. 낚지 않고 바라보기만 해요. 처음 만난 물고기는 도감 [발견]에 남아요.
    //  - 시간과 날씨에 따라 나오는 물고기가 달라요 (DreamBook.Out). 놓쳐도 다음에 또 나와요.
    public class PondFish : MonoBehaviour
    {
        private class Swimmer
        {
            public int kind;
            public Transform root, tail;
            public Quaternion tailBase;
            public Vector2 at, goal;
            public float yaw, speed, phase, depth, size, beat;
        }

        [SerializeField] private DreamUI ui;
        [Tooltip("DreamBook.Fish와 같은 순서의 모델과 도감 그림")]
        [SerializeField] private GameObject[] models = new GameObject[0];
        [SerializeField] private Sprite[] icons = new Sprite[0];

        private static readonly Vector2 Front = new Vector2(-8.95f, -3.3f);      // 앉은 자리 바로 앞의 물
        private const float FirstWait = 9f, Linger = 16f;

        private readonly List<Swimmer> school = new List<Swimmer>();
        private Swimmer guest;
        private bool met;
        private float wait = FirstWait, stay;
        private int stage, lastKind = -1;

        public Sprite IconOf(int kind) { return kind >= 0 && kind < icons.Length ? icons[kind] : null; }

        public void SetStage(int s)
        {
            stage = s;
            Fill();
        }

        private void OnEnable() { GraphicsTier.Changed += OnTier; }

        private void OnDisable()
        {
            GraphicsTier.Changed -= OnTier;
            if (guest != null) Destroy(guest.root.gameObject);
            guest = null;
            wait = FirstWait;
        }

        private void OnTier(GraphicsTierLevel tier) { Fill(); }

        // 늘 헤엄치는 물고기들. 지금 시간에 나오는 종류로 채워요
        private void Fill()
        {
            foreach (Swimmer s in school) Destroy(s.root.gameObject);
            school.Clear();
            int count = stage <= 0 ? 0 : stage == 1 ? 2 : stage == 2 ? 4 : 7;
            if (GraphicsTier.Current == GraphicsTierLevel.Low) count = Mathf.Min(count, 3);
            List<int> kinds = Now();
            for (int i = 0; i < count; i++) school.Add(Make(i < 2 ? 1 - i : kinds[Random.Range(0, kinds.Count)], Anywhere()));
        }

        private List<int> Now()
        {
            List<int> list = new List<int>();
            for (int i = 0; i < DreamBook.Fish.Length; i++)
                if (DreamBook.Out(DreamBook.Fish[i]) && (stage >= 3 || DreamBook.Fish[i].when == FishWhen.Always)) list.Add(i);
            return list;
        }

        private Swimmer Make(int kind, Vector2 at)
        {
            Swimmer s = new Swimmer { kind = kind, at = at, goal = Anywhere(), yaw = Random.value * 360f, speed = Random.Range(0.16f, 0.30f), phase = Random.value * 10f, depth = Random.Range(0.07f, 0.13f), size = Random.Range(1.15f, 1.4f), beat = 1f };
            s.root = Instantiate(models[kind], transform, false).transform;
            foreach (Transform t in s.root.GetComponentsInChildren<Transform>()) if (t.name.StartsWith("Tail", System.StringComparison.Ordinal)) s.tail = t;
            if (s.tail != null) s.tailBase = s.tail.localRotation;
            Place(s);
            return s;
        }

        private static Vector2 Anywhere()
        {
            Vector2 r = Random.insideUnitCircle * 0.74f;
            return new Vector2(PondDream.Middle.x + r.x * PondDream.Half.x, PondDream.Middle.z + r.y * PondDream.Half.y);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            foreach (Swimmer s in school)
            {
                if ((s.goal - s.at).magnitude < 0.25f) s.goal = Anywhere();
                Swim(s, dt);
            }
            Guests(dt);
        }

        // ---------- 다가오는 물고기 ----------

        private void Guests(float dt)
        {
            bool seated = PondDream.Seated && !DreamStory.Running;
            if (guest == null)
            {
                if (!seated) { wait = Mathf.Max(wait, 5f); return; }
                wait -= dt;
                if (wait <= 0f) Call(-1);
                return;
            }
            if (!met)
            {
                guest.goal = Front;
                if ((guest.at - Front).magnitude < 0.28f)
                {
                    met = true;
                    stay = Linger;
                    if (seated) Meet(guest.kind);
                }
            }
            else
            {
                stay -= dt;
                if (stay > 0f && seated)
                {
                    // 바로 앞에서 작게 맴돌아요
                    if ((guest.goal - guest.at).magnitude < 0.12f) guest.goal = Front + new Vector2(Random.Range(-0.5f, 0.10f), Random.Range(-0.42f, 0.42f));
                }
                else if (stay > -100f)
                {
                    stay = -200f;
                    guest.goal = new Vector2(-10.9f, Random.value < 0.5f ? -2.2f : -4.2f);
                }
                else if ((guest.goal - guest.at).magnitude < 0.3f)
                {
                    Destroy(guest.root.gameObject);
                    guest = null;
                    wait = Random.Range(22f, 40f);
                    return;
                }
            }
            Swim(guest, dt);
        }

        /// <summary>한 마리를 불러요. kind가 -1이면 지금 나오는 것 가운데 하나 (아직 못 만난 물고기가 조금 더 자주)</summary>
        public void Call(int kind)
        {
            if (guest != null) Destroy(guest.root.gameObject);
            if (kind < 0)
            {
                List<int> bag = new List<int>();
                foreach (int i in Now())
                {
                    if (i == lastKind) continue;
                    int times = ProgressStore.Data.metFish.Contains(DreamBook.Fish[i].id) ? 1 : 3;
                    for (int k = 0; k < times; k++) bag.Add(i);
                }
                kind = bag.Count > 0 ? bag[Random.Range(0, bag.Count)] : 0;
            }
            lastKind = kind;
            met = false;
            guest = Make(kind, new Vector2(-10.7f, -3.3f + Random.Range(-0.9f, 0.9f)));
            guest.goal = Front;
            guest.yaw = 90f;
            guest.speed = 0.34f;
            guest.depth = 0.06f;
            guest.size = 1.5f;
        }

        private void Meet(int kind)
        {
            FishInfo f = DreamBook.Fish[kind];
            List<string> list = ProgressStore.Data.metFish;
            bool first = !list.Contains(f.id);
            if (first)
            {
                list.Add(f.id);
                ProgressStore.Save();
                AudioManager.Play(SfxId.Discover);
            }
            ui.ShowFish(IconOf(kind), f.name, first);
        }

        // ---------- 헤엄 ----------

        private void Swim(Swimmer s, float dt)
        {
            Vector2 to = s.goal - s.at;
            float want = Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg, off = Mathf.DeltaAngle(s.yaw, want);
            float calm = Accessibility.ReduceMotion ? 0.5f : 1f;
            s.yaw += Mathf.Clamp(off, -1f, 1f) * Mathf.Min(Mathf.Abs(off), 75f * dt * calm);
            float push = s.speed * calm * Mathf.Lerp(1f, 0.35f, Mathf.Abs(off) / 120f) * Mathf.Clamp(to.magnitude * 1.6f, 0.3f, 1f);
            float a = s.yaw * Mathf.Deg2Rad;
            s.at += new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (push * dt);
            s.beat += dt * (3.2f + push * 22f) * calm;
            Place(s);
        }

        private void Place(Swimmer s)
        {
            float wag = Mathf.Sin(s.beat + s.phase);
            s.root.localPosition = new Vector3(s.at.x, PondDream.Middle.y - s.depth - 0.012f * Mathf.Sin(s.beat * 0.23f + s.phase), s.at.y);
            s.root.localRotation = Quaternion.Euler(0f, s.yaw - wag * 4f, 0f);
            s.root.localScale = Vector3.one * s.size;
            if (s.tail != null) s.tail.localRotation = Quaternion.AngleAxis(wag * 20f, Vector3.up) * s.tailBase;
        }
    }
}
