using UnityEngine;

namespace MindGarden
{
    // 놀러 간 친구 정원의 걸어 다닐 수 있는 자리. 섬과 바위는 내 정원과 같고, 집, 나무, 가구는 친구 것이에요.
    public class VisitNav : WalkMap
    {
        private GardenNav ground;

        /// <summary>섬의 고정 장애물에서 시작해요. 그다음 Add로 친구의 것을 더해요.</summary>
        public void Begin(GardenNav garden)
        {
            ground = garden;
            Init(GardenNav.N, GardenNav.Cell, new Vector3(-GardenNav.Half, 0f, -GardenNav.Half));
            garden.Solid.CopyTo(block, 0);
        }

        public float Body { get { return ground.BodyRadius; } }

        /// <summary>이 조건에 맞는 자리를 막아요</summary>
        public void Add(System.Func<Vector3, bool> blocked)
        {
            for (int i = 0; i < block.Length; i++)
                if (!block[i] && blocked(Center(i))) block[i] = true;
        }

        public void AddRound(Vector3 at, float radius)
        {
            float r = radius + Body;
            Add(p => (p - at).sqrMagnitude < r * r);
        }

        public override Vector3 Clamp(Vector3 p) { return ground.Clamp(p); }
    }
}
