using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 놀러 간 친구 정원의 걸어 다닐 수 있는 자리. 섬과 바위는 내 정원과 같고, 집, 나무, 가구는 친구 것이에요.
    //  - 내 정원과 같은 규칙이에요: 꽃 화단은 밟고 지나가고, 나무는 밑동만 돌아가요.
    public class VisitNav : WalkMap
    {
        private readonly List<Rect> beds = new List<Rect>();
        private GardenNav ground;

        /// <summary>섬의 고정 장애물에서 시작해요. 그다음 Add로 친구의 것을 더해요.</summary>
        public void Begin(GardenNav garden)
        {
            ground = garden;
            beds.Clear();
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

        /// <summary>밟고 지나가는 꽃 화단</summary>
        public void AddBed(Rect bed) { beds.Add(bed); }

        public override float HeightAt(Vector3 p)
        {
            float top = 0f;
            for (int i = 0; i < beds.Count; i++) top = Mathf.Max(top, GardenNav.Rise(GardenNav.FromBed(beds[i], p)));
            return top;
        }

        public override bool CanRest(Vector3 p)
        {
            if (!IsFree(p)) return false;
            for (int i = 0; i < beds.Count; i++) if (GardenNav.FromBed(beds[i], p) < 0.5f + Body) return false;
            return true;
        }

        /// <summary>범위는 내 정원과 같아요. 땅 높이는 여기 것을 써요 (감춰 둔 내 밭의 높이만큼 떠오르지 않게)</summary>
        public override Vector3 Clamp(Vector3 p) { return Ground(ground.Clamp(p)); }
    }
}
