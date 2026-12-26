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
        [SerializeField] private RoomFurniture furniture;

        private Vector3 Origin { get { return room.position; } }

        private void Awake()
        {
            Init(N, CellSize, Origin - new Vector3(half, 0f, half));
            Rebuild();
        }

        private void OnEnable() { if (furniture != null) furniture.Changed += Rebuild; }
        private void OnDisable() { if (furniture != null) furniture.Changed -= Rebuild; }

        private void Rebuild()
        {
            for (int i = 0; i < block.Length; i++)
            {
                Vector3 p = Center(i) - Origin;
                bool b = Mathf.Abs(p.x) > half - bodyRadius || Mathf.Abs(p.z) > half - bodyRadius;
                block[i] = b || (furniture != null && furniture.Blocks(Center(i), bodyRadius));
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
