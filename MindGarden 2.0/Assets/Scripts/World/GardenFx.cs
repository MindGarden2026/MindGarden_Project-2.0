using UnityEngine;

namespace MindGarden
{
    // 물방울과 반짝이. 작은 동그라미를 뿌려요.
    public class GardenFx : MonoBehaviour
    {
        [Tooltip("동그라미 머티리얼 (MG_Dot)")]
        [SerializeField] private Material dotMaterial;

        private ParticleSystem drops, sparkles;

        private void Awake()
        {
            drops = Make("Drops", 1f, false);
            sparkles = Make("Sparkles", -0.06f, true);
        }

        private ParticleSystem Make(string name, float gravity, bool shrink)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;       // 스스로 뿌리지는 않고, 부를 때만 나와요 (아래 emission 꺼짐)
            main.maxParticles = 200;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            if (shrink)
            {
                ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            }
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = dotMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        /// <summary>물방울 (from에서 to 쪽으로 떨어져요)</summary>
        public void Water(Vector3 from, Vector3 to, int count)
        {
            // 0.45초 뒤 도착하도록 처음 속도를 정해요
            const float time = 0.45f;
            Vector3 v = (to - from) / time - Physics.gravity * (time * 0.5f);
            for (int i = 0; i < count; i++)
            {
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
                p.position = from + Random.insideUnitSphere * 0.025f;
                p.velocity = v + Random.insideUnitSphere * 0.32f;
                p.startSize = Random.Range(0.022f, 0.042f);
                p.startLifetime = time * Random.Range(0.85f, 1f);
                p.startColor = new Color(0.62f, 0.9f, 1f, 0.9f);
                drops.Emit(p, 1);
            }
        }

        /// <summary>반짝이 (pos 둘레에서 위로 퍼져요)</summary>
        public void Sparkle(Vector3 pos, int count, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 d = Random.insideUnitSphere;
                ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
                p.position = pos + d * 0.22f;
                p.velocity = new Vector3(d.x * 0.6f, Random.Range(0.35f, 0.95f), d.z * 0.6f);
                p.startSize = Random.Range(0.03f, 0.075f);
                p.startLifetime = Random.Range(0.6f, 1.1f);
                p.startColor = color;
                sparkles.Emit(p, 1);
            }
        }
    }
}
