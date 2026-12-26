using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 내리는 것들: 비, 소나기, 땅에 퍼지는 빗방울, 눈, 꽃잎
    //  - 내 캐릭터 둘레에만 내려서 적은 수로도 가득해 보여요.
    //  - 집 안이나 옷방에서는 멈춰요. 꽃잎은 밤이 되면 쉬어요.
    //  - 그래픽 품질이 낮으면 적게, 움직임 줄이기를 켜면 더 적고 느리게 내려요.
    public class WeatherFx : MonoBehaviour
    {
        [SerializeField] private HomeController home;
        [SerializeField] private AvatarUI avatar;
        [SerializeField] private Transform player;
        [SerializeField] private Material rainMaterial, splashMaterial, snowMaterial, petalMaterial;

        private const float Area = 14f;         // 내리는 범위 (미터)

        private class Fall
        {
            public ParticleSystem system;
            public EnvironmentId when;
            public float rate;                  // '보통' 품질에서 1초에 나오는 수
            public bool dayOnly;
            public bool on;
        }

        private readonly List<Fall> falls = new List<Fall>();
        private Transform sky, ground;
        private bool hidden, instant = true;

        private void Awake()
        {
            sky = Holder("Sky");
            ground = Holder("Ground");

            Rain(EnvironmentId.RainyEvening, 260f, 12f, 0.52f, 0.016f, 15f, 5f, 0.42f);
            Rain(EnvironmentId.Shower, 520f, 16f, 0.40f, 0.019f, 18f, 9f, 0.48f);
            Splash(EnvironmentId.RainyEvening, 70f);
            Splash(EnvironmentId.Shower, 140f);
            Snow();
            Petals();
        }

        private void OnEnable()
        {
            GardenWeather.Changed += OnWeather;
            GraphicsTier.Changed += OnTier;
            Accessibility.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            GardenWeather.Changed -= OnWeather;
            GraphicsTier.Changed -= OnTier;
            Accessibility.Changed -= Refresh;
        }

        private void OnWeather(EnvironmentId id, bool now)
        {
            instant |= now;
            Refresh();
        }

        private void OnTier(GraphicsTierLevel tier) { Refresh(); }

        // ---------- 만들기 ----------

        private Transform Holder(string name)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        private ParticleSystem Make(string name, Transform parent, Material material, EnvironmentId when, float rate, float lifetime, Vector3 box, bool dayOnly = false)
        {
            GameObject go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = lifetime;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(rate * lifetime * 2f) + 20;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(true);
            falls.Add(new Fall { system = ps, when = when, rate = rate, dayOnly = dayOnly });
            return ps;
        }

        private void Rain(EnvironmentId when, float rate, float speed, float lifetime, float size, float length, float tilt, float alpha)
        {
            ParticleSystem ps = Make("Rain_" + when, sky, rainMaterial, when, rate, lifetime, new Vector3(Area, Area, 0.4f));
            ps.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, tilt, 0f);      // 아래로, 바람에 살짝 기울게
            ParticleSystem.MainModule main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.9f, speed * 1.1f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.3f);
            main.startColor = new Color(0.86f, 0.92f, 1f, alpha);
            ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = length;
            r.velocityScale = 0f;
        }

        private void Splash(EnvironmentId when, float rate)
        {
            ParticleSystem ps = Make("Splash_" + when, ground, splashMaterial, when, rate, 0.45f, new Vector3(Area * 0.8f, 0.01f, Area * 0.8f));
            ParticleSystem.MainModule main = ps.main;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            main.startColor = new Color(0.9f, 0.95f, 1f, 0.5f);
            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.15f, 1f, 1f));
            Fade(ps, 0f, 1f, 0f);
            ps.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        private void Snow()
        {
            ParticleSystem ps = Make("Snow", sky, snowMaterial, EnvironmentId.Snow, 42f, 7.5f, new Vector3(Area, Area, 1f));
            ps.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ParticleSystem.MainModule main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
            main.startColor = new Color(1f, 1f, 1f, 0.95f);
            Drift(ps, 0.35f, 0.35f);
            Fade(ps, 0f, 1f, 0f);
        }

        private void Petals()
        {
            ParticleSystem ps = Make("Petals", sky, petalMaterial, EnvironmentId.FlowerDay, 9f, 9f, new Vector3(Area, Area, 1f), true);
            ps.transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 14f, 0f);
            ParticleSystem.MainModule main = ps.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.13f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.74f, 0.83f), new Color(1f, 0.90f, 0.93f));
            ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);
            Drift(ps, 0.55f, 0.4f);
            Fade(ps, 0f, 1f, 0f);
        }

        // 살랑살랑 흔들리며 내려오게
        private static void Drift(ParticleSystem ps, float strength, float frequency)
        {
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = frequency;
            noise.quality = ParticleSystemNoiseQuality.Low;
        }

        private static void Fade(ParticleSystem ps, float a, float b, float c)
        {
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(a, 0f), new GradientAlphaKey(b, 0.12f), new GradientAlphaKey(b, 0.8f), new GradientAlphaKey(c, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(g);
        }

        // ---------- 켜고 끄기 ----------

        private void LateUpdate()
        {
            Vector3 p = player.position;
            sky.position = new Vector3(p.x, p.y + 6f, p.z);
            ground.position = new Vector3(p.x, p.y + 0.05f, p.z);

            bool hide = (home != null && home.Inside) || (avatar != null && avatar.IsOpen);
            if (hide != hidden)
            {
                hidden = hide;
                instant = true;
                Refresh();
            }
            bool night = DayLight.Night > 0.6f;
            foreach (Fall f in falls)
                if (f.dayOnly && f.on == night && f.when == GardenWeather.Id && !hidden) { Refresh(); break; }
        }

        private void Refresh()
        {
            float amount = GraphicsTier.Current == GraphicsTierLevel.Low ? 0.45f : GraphicsTier.Current == GraphicsTierLevel.High ? 1.7f : 1f;
            bool calm = Accessibility.ReduceMotion;
            foreach (Fall f in falls)
            {
                bool want = !hidden && f.when == GardenWeather.Id && !(f.dayOnly && DayLight.Night > 0.6f);
                ParticleSystem.EmissionModule emission = f.system.emission;
                emission.rateOverTime = f.rate * amount * (calm ? 0.35f : 1f);
                ParticleSystem.MainModule main = f.system.main;
                main.simulationSpeed = calm ? 0.6f : 1f;
                if (want && !f.on)
                {
                    // 켤 때나 집에서 나올 때는 이미 내리고 있던 것처럼
                    if (instant) f.system.Simulate(main.startLifetime.constantMax, true, true);
                    f.system.Play();
                }
                else if (!want && f.on)
                    f.system.Stop(true, hidden ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
                f.on = want;
            }
            instant = false;
        }
    }
}
