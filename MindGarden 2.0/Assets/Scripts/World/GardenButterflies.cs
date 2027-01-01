using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 낮에 정원을 날아다니는 나비 (1.0과 같은 규칙: 낮에만, 품질 보통 3마리·높음 6마리, 낮음은 없음)
    //  - 밭에서 자라는 식물을 찾아가 잠깐 앉아 쉬고, 없으면 풀밭 위를 떠다녀요.
    //  - 화면 밖에만 머물지 않게, 멀어지면 내 캐릭터 둘레로 돌아와요.
    //  - 해가 지거나 비·눈이 오면 작아지며 사라지고, 다시 맑은 낮이 되면 나와요.
    // 색을 더하려면 Models 목록에 프리팹을 더 넣으세요. (날개 조각 이름은 WingR, WingL)
    public class GardenButterflies : MonoBehaviour
    {
        [SerializeField] private GameObject[] models = new GameObject[0];
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenPlants plants;
        [SerializeField] private HomeController home;
        [SerializeField] private AvatarUI avatar;
        [SerializeField] private float size = 0.8f;
        [Tooltip("날아다니는 범위 (정원 가운데에서 미터)")]
        [SerializeField] private float radius = 6.4f;

        private class Fly
        {
            public Transform root, right, left;
            public Quaternion rightBase, leftBase;
            public Vector3 at, goal;
            public float speed, phase, scale, rest, flap;
            public GardenPlots.Plot plot;       // 앉으려는 밭
        }

        private readonly List<Fly> flies = new List<Fly>();
        private float day = 1f;
        private Transform player;

        private void OnEnable()
        {
            PlayerMover3D mover = FindAnyObjectByType<PlayerMover3D>();
            if (mover != null) player = mover.transform;
            GraphicsTier.Changed += Rebuild;
            Rebuild(GraphicsTier.Current);
        }

        private void OnDisable() { GraphicsTier.Changed -= Rebuild; }

        private void Rebuild(GraphicsTierLevel tier)
        {
            int count = models.Length == 0 || tier == GraphicsTierLevel.Low ? 0 : tier == GraphicsTierLevel.High ? 6 : 3;
            while (flies.Count > count)
            {
                Destroy(flies[flies.Count - 1].root.gameObject);
                flies.RemoveAt(flies.Count - 1);
            }
            while (flies.Count < count) flies.Add(Create(flies.Count));
        }

        private Fly Create(int index)
        {
            Fly f = new Fly { speed = Random.Range(0.5f, 0.9f), phase = Random.value * 10f, scale = Random.Range(0.85f, 1.1f) };
            f.root = Instantiate(models[index % models.Length], transform, false).transform;
            foreach (Transform t in f.root.GetComponentsInChildren<Transform>())
            {
                if (t.name == "WingR") f.right = t;
                if (t.name == "WingL") f.left = t;
            }
            if (f.right != null) f.rightBase = f.right.localRotation;
            if (f.left != null) f.leftBase = f.left.localRotation;
            f.at = Wander(player != null ? player.position : Vector3.zero, 3f);
            f.goal = Wander(f.at, 2.5f);
            return f;
        }

        private Vector3 Wander(Vector3 from, float range)
        {
            Vector3 middle = MeadowController.Middle(player);       // 산책 중에는 내 캐릭터 둘레를 날아요
            Vector2 p = Vector2.ClampMagnitude(new Vector2(from.x - middle.x, from.z - middle.z) + Random.insideUnitCircle * range, radius);
            return middle + new Vector3(p.x, Random.Range(0.6f, 1.3f), p.y);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime, t = Time.time;
            bool away = (home != null && home.Inside) || (avatar != null && avatar.IsOpen);
            day = Mathf.MoveTowards(day, GardenWeather.Falling ? 0f : 1f - Mathf.Clamp01(DayLight.Night * 2f), dt * 0.5f);
            bool show = !away && day > 0.01f && !SeaTrip.Out;      // 먼 바다까지는 따라오지 않아요
            foreach (Fly f in flies)
            {
                if (f.root.gameObject.activeSelf != show) f.root.gameObject.SetActive(show);
                if (show) Move(f, dt, t);
            }
        }

        private void Move(Fly f, float dt, float t)
        {
            float calm = Accessibility.ReduceMotion ? 0.5f : 1f;
            Vector3 middle = MeadowController.Middle(player);
            if (new Vector2(f.at.x - middle.x, f.at.z - middle.z).magnitude > radius * 1.4f)      // 정원과 초원을 오갔어요
            {
                f.rest = 0f;
                f.plot = null;
                f.at = Wander(player != null ? player.position : middle, 3f);
                f.goal = Wander(f.at, 2.5f);
            }
            Vector3 look = f.root.forward;
            bool resting = f.rest > 0f;
            float bob = 0f;
            if (resting)
            {
                // 앉아서 날개를 천천히 폈다 접어요. 앉아 있던 식물을 거두면 바로 날아가요
                f.rest -= dt;
                if (f.rest <= 0f || (f.plot != null && (VisitController.Active || !plots.HasPlant(f.plot)))) Leave(f);
            }
            else
            {
                Vector3 d = f.goal - f.at;
                if (d.magnitude < 0.08f) Arrive(f);
                else
                {
                    Vector3 v = d.normalized * (f.speed * calm * Mathf.Clamp(d.magnitude * 2f, 0.35f, 1f));
                    // 집에 가까워지면 지붕 위로 넘어가요
                    if (home != null && home.House.Blocks(f.at, 0.5f) && f.at.y < 2.7f) v = new Vector3(v.x * 0.3f, f.speed * calm, v.z * 0.3f);
                    f.at += v * dt;
                    look = new Vector3(v.x, 0f, v.z);
                    bob = Mathf.Sin(t * 2f * calm + f.phase) * 0.06f * Mathf.Clamp01(d.magnitude * 2f);
                }
            }

            f.root.position = f.at + Vector3.up * bob;
            if (look.sqrMagnitude > 0.0001f)
            {
                Quaternion want = Quaternion.LookRotation(look.normalized, Vector3.up) * Quaternion.Euler(resting ? -8f : -18f, 0f, 0f);
                f.root.rotation = Quaternion.Slerp(f.root.rotation, want, 1f - Mathf.Exp(-4f * dt));
            }
            f.root.localScale = Vector3.one * (size * f.scale * Mathf.SmoothStep(0f, 1f, day));

            f.flap += dt * calm * (resting ? 1.8f : 14f);
            float angle = resting ? 45f + 30f * Mathf.Sin(f.flap + f.phase) : 18f + 48f * Mathf.Sin(f.flap + f.phase);
            if (f.right != null) f.right.localRotation = Quaternion.AngleAxis(angle, Vector3.forward) * f.rightBase;
            if (f.left != null) f.left.localRotation = Quaternion.AngleAxis(-angle, Vector3.forward) * f.leftBase;
        }

        private void Arrive(Fly f)
        {
            if (f.plot != null && !VisitController.Active && plots.HasPlant(f.plot))
            {
                f.rest = Random.Range(3f, 7f);
                return;
            }
            Leave(f);
        }

        // 다음에 갈 곳: 셋 중 한 번은 식물, 나머지는 가까운 풀밭 위
        private void Leave(Fly f)
        {
            f.rest = 0f;
            f.plot = null;
            Vector3 from = f.at;
            if (player != null && !home.Inside && (new Vector2(f.at.x - player.position.x, f.at.z - player.position.z).magnitude > 3.5f || Random.value < 0.3f)) from = player.position;
            f.goal = Wander(from, 2.6f);
            if (MeadowController.Active || VisitController.Active || plots.All.Count == 0 || Random.value > 0.35f) return;
            GardenPlots.Plot p = plots.All[Random.Range(0, plots.All.Count)];
            if (!plots.HasPlant(p)) return;
            foreach (Fly other in flies) if (other != f && other.plot == p) return;      // 이미 다른 나비가 가는 곳
            float top = plants.HeightAt(p);
            if (top < 0.3f) return;     // 씨앗과 새싹은 아직 앉기에 작아요
            Vector3 c = GardenPlots.CellCenter(p.cell);
            f.plot = p;
            f.goal = new Vector3(c.x, top + 0.02f, c.z);
        }
    }
}
