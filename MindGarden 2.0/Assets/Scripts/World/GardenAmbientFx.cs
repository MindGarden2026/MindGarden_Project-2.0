using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 정원의 작은 움직임 (1.0과 같은 규칙)
    //  - 반딧불: 어두워지면 깜빡이며 떠다녀요. '반딧불 숲' 날씨와 되살린 연못 가까이에서는 두 배로 나와요.
    //  - 꽃가루: 낮에 햇빛 속에서 반짝여요. 비나 눈이 오거나 안개가 끼면 쉬어요.
    //  - 불빛 번짐: 켜진 등과 창문 둘레가 은은하게 번져요.
    // 그래픽 품질이 낮음이면 모두 꺼요. 밤낮이 바뀌면 부드럽게 나타나고 사라져요.
    public class GardenAmbientFx : MonoBehaviour
    {
        [SerializeField] private HomeController home;
        [SerializeField] private AvatarUI avatar;
        [SerializeField] private Transform player;
        [SerializeField] private Camera cam;
        [Tooltip("빛 알갱이 / 불빛 번짐 머티리얼 (MindGarden/Glow)")]
        [SerializeField] private Material moteMaterial;
        [SerializeField] private Material haloMaterial;
        [Tooltip("알갱이가 떠다니는 범위 (정원 가운데에서 미터)")]
        [SerializeField] private float radius = 6.8f;

        private class Mote
        {
            public Vector3 at, goal;
            public float speed, phase, size;
        }

        private static readonly Color FlyColor = new Color(1f, 0.95f, 0.55f);
        private static readonly Color DustColor = new Color(1f, 0.98f, 0.85f);
        private static readonly Color HaloColor = new Color(1f, 0.79f, 0.42f);

        private readonly List<Mote> flies = new List<Mote>();
        private readonly List<Mote> dust = new List<Mote>();
        private ParticleSystem motes, halos;
        private ParticleSystem.Particle[] buffer = new ParticleSystem.Particle[64];
        private float day, dark, forest;

        private void Awake()
        {
            motes = Make("Motes", moteMaterial);
            halos = Make("Halos", haloMaterial);
        }

        private void OnEnable()
        {
            GraphicsTier.Changed += Rebuild;
            Rebuild(GraphicsTier.Current);
        }

        private void OnDisable() { GraphicsTier.Changed -= Rebuild; }

        private void Rebuild(GraphicsTierLevel tier)
        {
            Fill(flies, tier == GraphicsTierLevel.High ? 40 : tier == GraphicsTierLevel.Medium ? 20 : 0, 0.07f, 0.13f);
            Fill(dust, tier == GraphicsTierLevel.High ? 16 : tier == GraphicsTierLevel.Medium ? 8 : 0, 0.03f, 0.06f);
        }

        private void Fill(List<Mote> list, int count, float small, float big)
        {
            if (list.Count > count) list.RemoveRange(count, list.Count - count);
            while (list.Count < count)
            {
                Mote m = new Mote { at = Anywhere(), speed = Random.Range(0.08f, 0.2f), phase = Random.value * 10f, size = Random.Range(small, big) };
                m.goal = Anywhere();
                list.Add(m);
            }
        }

        private Vector3 Anywhere()
        {
            Vector2 p = Random.insideUnitCircle * radius;
            return MeadowController.Middle(player) + new Vector3(p.x, Random.Range(0.35f, 1.5f), p.y);
        }

        // 스스로 뿌리지 않고, 자리와 색을 우리가 정해 주는 입자
        private ParticleSystem Make(string name, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.maxParticles = buffer.Length;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.maxParticleSize = 2f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        // DayLight가 빛을 정한 다음에 그려요
        private void LateUpdate()
        {
            float dt = Time.deltaTime, t = Time.time;
            float night = DayLight.Night;
            bool hidden = avatar != null && avatar.IsOpen;
            bool inside = home != null && home.Inside;
            float clear = GardenWeather.Falling ? 0f : 1f - Mathf.Clamp01(GardenWeather.Now.fog * 1.5f);
            day = Mathf.MoveTowards(day, (1f - Mathf.Clamp01(night * 2f)) * clear, dt * 0.5f);
            dark = Mathf.MoveTowards(dark, GardenWeather.Falling ? 0f : Mathf.Clamp01((night - 0.25f) * 2f), dt * 0.5f);
            forest = Mathf.MoveTowards(forest, GardenWeather.Id == EnvironmentId.FireflyForest || PondDream.Near ? 1f : 0f, dt * 0.5f);

            int n = 0;
            if (!hidden && !inside && !SeaTrip.Out)
            {
                float calm = Accessibility.ReduceMotion ? 0.4f : 1f;
                if (dark > 0.01f)
                    for (int i = 0; i < flies.Count; i++)
                    {
                        float shown = i < flies.Count / 2 ? 1f : forest;      // 뒤쪽 절반은 반딧불 숲과 연못에서만
                        if (shown < 0.01f) continue;
                        Mote m = flies[i];
                        Step(m, dt * calm);
                        float blink = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 1.7f * calm + m.phase));
                        Put(n++, m.at + Vector3.up * (Mathf.Sin(t * calm + m.phase) * 0.12f), m.size * 1.6f, FlyColor, dark * blink * shown);
                    }
                if (day > 0.01f)
                    foreach (Mote m in dust)
                    {
                        Step(m, dt * calm);
                        float blink = 0.2f + 0.5f * Mathf.Abs(Mathf.Sin(t * 1.2f * calm + m.phase));
                        Put(n++, m.at, m.size, DustColor, day * blink * 0.8f);
                    }
            }
            motes.SetParticles(buffer, n);

            // 불빛 번짐: 등보다 카메라 쪽으로 조금 당겨서, 유리에 가려지지 않게 해요
            n = 0;
            float power = DayLight.LampPower;
            if (!hidden && power > 0.01f && GraphicsTier.Current != GraphicsTierLevel.Low)
                foreach (Vector4 h in DayLight.Halos)
                {
                    if (n >= buffer.Length) break;
                    Vector3 p = h;
                    p += (cam.transform.position - p).normalized * Mathf.Max(0.22f, h.w * 0.2f);
                    Put(n++, p, h.w, HaloColor, 0.38f * power);
                }
            halos.SetParticles(buffer, n);
        }

        private void Put(int i, Vector3 at, float size, Color color, float alpha)
        {
            color.a = Mathf.Clamp01(alpha);
            buffer[i].position = at;
            buffer[i].startSize = size;
            buffer[i].startColor = color;
            buffer[i].startLifetime = 10f;
            buffer[i].remainingLifetime = 5f;
        }

        private void Step(Mote m, float dt)
        {
            // 정원과 초원을 오가거나 산책하며 멀어지면, 둘레에 다시 나타나요
            Vector3 middle = MeadowController.Middle(player);
            if (new Vector2(m.at.x - middle.x, m.at.z - middle.z).magnitude > radius * 1.3f)
            {
                m.at = Anywhere();
                m.goal = Anywhere();
            }
            Vector3 d = m.goal - m.at;
            if (d.magnitude < 0.3f)
            {
                // 다음 자리는 가까운 곳. 가끔은 내 캐릭터 둘레로 놀러 와요
                Vector2 c = Random.value < 0.35f && player != null && !home.Inside ? new Vector2(player.position.x, player.position.z) : new Vector2(m.at.x, m.at.z);
                Vector2 mid = new Vector2(middle.x, middle.z);
                c = mid + Vector2.ClampMagnitude(c - mid + Random.insideUnitCircle * 2.4f, radius);
                m.goal = new Vector3(c.x, middle.y + Random.Range(0.35f, 1.5f), c.y);
                d = m.goal - m.at;
            }
            m.at += d.normalized * (m.speed * dt);
        }
    }
}
