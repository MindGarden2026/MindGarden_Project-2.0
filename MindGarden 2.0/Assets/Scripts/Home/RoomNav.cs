using UnityEngine;

namespace MindGarden
{
    // 집 안의 걸어 다닐 수 있는 자리: 벽과 가구를 돌아가요 (길 찾기는 WalkMap).
    public class RoomNav : WalkMap
    {
        private const int N = 40;               // 4m를 10cm 칸으로
        private const float CellSize = 0.1f;

        [Tooltip("방 가운데 바닥")]
        [SerializeField] private Transform room;
        [Tooltip("벽까지의 반너비 (미터)")]
        [SerializeField] private float half = 2f;
        [SerializeField] private float bodyRadius = 0.17f;
        [Tooltip("돌아가야 하는 가구 (방 가운데 기준 X, Z, 반너비 X, 반너비 Z)")]
        [SerializeField] private Vector4[] furniture = new Vector4[0];

        private Vector3 Origin { get { return room.position; } }

        private void Awake()
        {
            Init(N, CellSize, Origin - new Vector3(half, 0f, half));
            for (int i = 0; i < block.Length; i++)
            {
                Vector3 p = Center(i) - Origin;
                bool b = Mathf.Abs(p.x) > half - bodyRadius || Mathf.Abs(p.z) > half - bodyRadius;
                foreach (Vector4 f in furniture)
                    b |= Mathf.Abs(p.x - f.x) < f.z + bodyRadius && Mathf.Abs(p.z - f.y) < f.w + bodyRadius;
                block[i] = b;
            }
        }

        public override Vector3 Clamp(Vector3 p)
        {
            float reach = half - bodyRadius;
            Vector3 c = Origin;
            return new Vector3(Mathf.Clamp(p.x, c.x - reach, c.x + reach), 0f, Mathf.Clamp(p.z, c.z - reach, c.z + reach));
        }
    }
}
