using System;
using UnityEngine;

namespace MindGarden
{
    // 산책 초원의 지도: 언덕 높이, 걸을 수 있는 자리, 풀이 나는 자리 (길 찾기는 WalkMap)
    //  - 값은 초원 모델과 같이 만든 파일(Assets/Art/Walk/MG_Walk_Map)에서 읽어요. 모델을 바꾸면 이 파일도 같이 바꿔야 해요.
    public class MeadowNav : WalkMap
    {
        [SerializeField] private TextAsset map;
        [Tooltip("걸을 수 있는 반지름 (미터)")]
        [SerializeField] private float walkRadius = 30f;

        private float[] heights = new float[0];
        private byte[] grass = new byte[0];
        private int side, grassSide;
        private float half = 32f;

        private Vector3 Origin { get { return transform.position; } }

        // ---------- 연못의 나무 데크 (PondDream). 자리와 높이는 데크 모델과 함께 정했어요 ----------

        public const float DeckTop = 0.07f;
        private const float StepTop = -0.05f;
        private bool[] plain = new bool[0];     // 아무것도 짓지 않았을 때의 막힌 자리
        private bool deck;
        private int tea, green, party, pier, diner = -1;

        /// <summary>데크가 생기면 그 위를 걸을 수 있게 해요</summary>
        public void SetDeck(bool on)
        {
            Load();
            if (deck == on) return;
            deck = on;
            Rebuild();
        }

        /// <summary>찻집의 단계에 맞춰 길을 막고 열어요. 바뀌었으면 true (풀도 다시 심어 주세요)</summary>
        public bool SetTea(int stage)
        {
            Load();
            if (tea == stage) return false;
            tea = stage;
            Rebuild();
            return true;
        }

        /// <summary>온실의 단계에 맞춰 길을 막고 열어요. 바뀌었으면 true (풀도 다시 심어 주세요)</summary>
        public bool SetGreen(int stage)
        {
            Load();
            if (green == stage) return false;
            green = stage;
            Rebuild();
            return true;
        }

        /// <summary>초원의 잔칫상에 맞춰 길을 막고 열어요 (0 없음, 1 상, 2 생일상). 바뀌었으면 true</summary>
        public bool SetParty(int kind)
        {
            Load();
            if (party == kind) return false;
            party = kind;
            Rebuild();
            return true;
        }

        /// <summary>선착장의 단계에 맞춰 길을 막고 열어요. 마루가 깔리면 바다 위를 걸을 수 있어요</summary>
        public void SetPier(int stage)
        {
            Load();
            if (pier == stage) return;
            pier = stage;
            Rebuild();
        }

        /// <summary>바닷가 식당의 단계에 맞춰 길을 막고 열어요 (-1 아직 아무것도 없음, 0 헌 배). 마루가 생기면 그 위를 걸을 수 있어요</summary>
        public void SetDiner(int stage)
        {
            Load();
            if (diner == stage) return;
            diner = stage;
            Rebuild();
        }

        private void Rebuild()
        {
            if (plain.Length == 0) plain = (bool[])block.Clone();
            for (int i = 0; i < block.Length; i++)
            {
                Vector3 c = Center(i) - Origin;
                bool shut = plain[i];
                if (deck && ((c.x > -6.7f && c.x < -3.8f && Mathf.Abs(c.z + 3.3f) < 0.44f) || (c.x > -7.9f && c.x < -6.45f && c.z > -4.28f && c.z < -2.32f))) shut = false;
                if (tea > 0) shut |= TeaShut(TeaHouse.Local(c.x, c.z));
                if (green > 0) shut |= GreenShut(GreenHouse.Local(c.x, c.z));
                if (party > 0) shut |= PartyShut(MeadowParty.Local(c.x, c.z));
                if (pier > 0) shut = PierShut(PierDream.Local(c.x, c.z), shut);
                if (diner >= 0) shut |= DinerShut(SeaDiner.Local(c.x, c.z));
                block[i] = shut;
            }
        }

        // ---------- 몽이네 찻집. 자리는 모델과 함께 정했어요 (TeaHouse의 u, v) ----------

        private static bool Near(Vector2 p, float u, float v, float r) { return (p.x - u) * (p.x - u) + (p.y - v) * (p.y - v) < r * r; }

        private bool TeaShut(Vector2 p)
        {
            float side = Mathf.Abs(p.x);
            if (tea < 3)
            {
                if (side < 1.75f && p.y > (tea == 2 ? -2.7f : -1.25f) && p.y < 1.25f) return true;        // 짓는 자리
                return (p.x > 1.7f && p.x < 3.4f && p.y > -2.45f && p.y < -1.5f) || (tea == 1 && Near(p, -2.1f, -1.75f, 0.7f));     // 나무 더미와 손수레
            }
            if (side < 1.5f && p.y > -1.08f && p.y < 1.1f) return true;                                   // 집
            if (side > 1.34f && side < 1.66f && p.y > -2.75f && p.y < -0.9f) return true;                 // 마루의 옆
            if (side < 1.66f && p.y > -2.75f && p.y < -2.42f && (p.x < -0.35f || p.x > 1.05f)) return true;      // 마루의 앞. 가운데로만 올라가요
            return Near(p, -0.62f, -1.72f, 0.46f) || Near(p, -1.10f, -1.84f, 0.24f) || Near(p, -0.13f, -1.84f, 0.24f) || Near(p, -0.66f, -1.24f, 0.24f)
                || Near(p, 0.98f, -1.95f, 0.38f) || Near(p, 0.98f, -1.52f, 0.24f) || Near(p, 1.72f, -2.25f, 0.34f);
        }

        private float TeaHeight(float x, float z)
        {
            if (tea < 3) return -9f;
            Vector2 p = TeaHouse.Local(x, z);
            if (Mathf.Abs(p.x) > 1.5f || p.y > 1f) return -9f;
            float floor = TeaHouse.At(0f, TeaHouse.Floor, 0f).y;
            if (p.y > -2.57f) return floor;
            return p.y > -2.86f && p.x > -0.10f && p.x < 0.80f ? floor - 0.06f : -9f;
        }

        // 찻집 둘레와 들어가는 길에는 풀이 나지 않아요
        private bool TeaBare(float x, float z)
        {
            if (tea < 1) return false;
            Vector2 p = TeaHouse.Local(x, z);
            if (p.y > 1.2f || p.y < -6.7f || Mathf.Abs(p.x) > 3.4f) return false;
            if (Mathf.Abs(p.x) < 1.62f && p.y > (tea == 1 ? -1.25f : -2.75f)) return true;
            if (tea < 3 && p.x > 1.6f && p.y > -2.5f && p.y < -1.5f) return true;
            return p.y < -1f && Mathf.Abs(p.x - 0.30f - 0.22f * Mathf.Sin(p.y * 1.3f)) < 0.36f;
        }

        // ---------- 유리 온실. 자리는 모델과 함께 정했어요 (GreenHouse의 u, v) ----------

        private bool GreenShut(Vector2 p)
        {
            float side = Mathf.Abs(p.x), depth = Mathf.Abs(p.y);
            if (green < 3)
            {
                if (side < 1.80f && depth < 1.60f) return true;      // 짓는 자리
                if (green == 1) return Near(p, -2.2f, -1.5f, 0.7f) || (p.x > 1.5f && p.x < 2.8f && p.y > -1.15f && p.y < -0.5f);      // 손수레와 벽돌 더미
                return (p.x > 1.5f && p.x < 2.8f && p.y > 0.1f && p.y < 0.75f) || (p.x > -2.5f && p.x < -1.7f && p.y > -1.65f && p.y < -0.65f) || Near(p, 1.05f, -1.85f, 0.35f);      // 벽돌, 유리, 사다리
            }
            if (side > 1.72f || depth > 1.95f) return false;
            if (side > 1.34f && depth < 1.50f) return true;             // 옆벽
            if (p.y > 0.27f) return p.y < 1.50f;                        // 꽃 심는 자리와 뒷벽
            if (p.y > -1.14f) return side > 0.74f;                      // 양쪽 선반
            return side > 0.40f && p.y > -1.90f;                        // 앞벽, 열린 문, 화분
        }

        private float GreenHeight(float x, float z)
        {
            if (green < 3) return -9f;
            Vector2 p = GreenHouse.Local(x, z);
            float floor = GreenHouse.At(0f, GreenHouse.Floor, 0f).y;
            if (Mathf.Abs(p.x) < 1.6f && Mathf.Abs(p.y) < 1.38f) return floor;
            return Mathf.Abs(p.x) < 0.48f && p.y > -1.75f && p.y < -1.3f ? floor - 0.035f : -9f;      // 문 앞 디딤돌
        }

        private bool GreenBare(float x, float z)
        {
            if (green < 1) return false;
            Vector2 p = GreenHouse.Local(x, z);
            float side = Mathf.Abs(p.x);
            if (p.y > 1.7f || p.y < -7.2f || side > 2.9f) return false;
            if (side < 1.74f && p.y > (green >= 3 ? -1.92f : -1.58f) && p.y < 1.56f) return true;
            if (green == 1 && p.x > 1.5f && p.y > -1.2f && p.y < -0.4f) return true;
            if (green == 2 && ((p.x > 1.5f && p.y > 0.05f && p.y < 0.8f) || (p.x < -1.7f && p.y > -1.7f && p.y < -0.6f))) return true;
            return p.y < -1f && Mathf.Abs(p.x - 0.16f * Mathf.Sin(p.y * 1.3f)) < 0.36f;
        }

        // ---------- 작은 선착장. 자리는 모델과 함께 정했어요 (PierDream의 u, v) ----------

        private const float PierStart = -2.95f, PierWide = 5.4f, PierEnd = 7.5f;

        private bool PierShut(Vector2 p, bool shut)
        {
            float side = Mathf.Abs(p.x);
            if (pier == 1)
                return shut || (side < 0.9f && p.y > -2.7f) || (p.x > -3.3f && p.x < -1.65f && p.y > -2.25f && p.y < -1.0f) || Near(p, -1.75f, -2.75f, 0.36f) || Near(p, 0.2f, -3.35f, 0.3f);      // 말뚝, 나무 더미, 연장통, 밧줄
            if (side < 0.45f && p.y > PierStart - 0.3f && p.y < PierWide + 0.4f) return false;              // 긴 마루
            if (side < 1.15f && p.y >= PierWide + 0.3f && p.y < PierEnd - 0.3f) return pier >= 3 && Near(p, 1.06f, 5.74f, 0.46f);      // 넓은 끝자리와 과일 상자
            if (side < 0.95f && p.y > -2.55f) return true;                                                  // 난간
            if (pier == 2)
            {
                for (int i = -2; i <= 2; i++) if (Near(p, -2.75f - 0.366f * i, -1.75f + 0.262f * i, 0.66f)) return true;      // 짓고 있는 배
                return shut || Near(p, -1.45f, -2.55f, 0.24f);
            }
            return shut || (Mathf.Abs(p.x + 1.45f) < 0.6f && Mathf.Abs(p.y + 2.35f) < 0.26f) || Near(p, 0.98f, -2.90f, 0.34f);      // 팻말과 꽃통
        }

        /// <summary>선착장 마루 위인지 (x, z는 초원 가운데에서 본 자리)</summary>
        private bool PierAt(float x, float z)
        {
            if (pier < 2) return false;
            Vector2 p = PierDream.Local(x, z);
            return p.y > PierStart && p.y < PierEnd && Mathf.Abs(p.x) < (p.y < PierWide ? 0.68f : 1.45f);
        }

        /// <summary>나무 마루 위인지 (발소리)</summary>
        public bool OnPier(Vector3 p) { return PierAt(p.x - Origin.x, p.z - Origin.z) || DinerHeight(p.x - Origin.x, p.z - Origin.z) > -5f; }

        // ---------- 바닷가 식당. 자리는 모델과 함께 정했어요 (SeaDiner의 u, v) ----------

        private bool DinerShut(Vector2 p)
        {
            if (diner == 0) return Near(p, 0.9f, 0.5f, 1.15f) || Near(p, 0.5f, 0.15f, 0.9f) || Near(p, 1.3f, 0.85f, 0.9f) || Near(p, 0f, -1.1f, 0.3f);      // 뒤집힌 헌 배와 팻말
            if (diner < 3)      // 짓는 자리, 나무 더미, 손수레
                return (p.x > -1.9f && p.x < 4.7f && Mathf.Abs(p.y) < 1.6f) || (p.x > 2.1f && p.x < 4.0f && p.y > -2.2f && p.y < -1.2f) || Near(p, -2.15f, -1.35f, 0.7f);
            if (Mathf.Abs(p.x) < 1.64f && p.y > -1.32f && p.y < 1.10f) return true;                       // 부엌
            if (p.x > 1.5f && p.x < 4.65f && p.y > -1.60f && p.y < -1.22f && (p.x < 2.82f || p.x > 3.68f)) return true;      // 마루의 앞. 디딤판으로만 올라가요
            if (p.x > 4.22f && p.x < 4.65f && Mathf.Abs(p.y) < 1.6f) return true;                         // 오른쪽 난간
            if (p.x > 1.5f && p.x < 4.65f && p.y > 1.12f && p.y < 1.6f) return true;                      // 바다 쪽 난간
            if (p.x > 2.60f && p.x < 4.10f && p.y > -0.08f && p.y < 1.2f) return true;                    // 긴 식탁과 의자
            return Near(p, 2.25f, -0.62f, 0.44f) || Near(p, 1.78f, -0.78f, 0.24f) || Near(p, 2.62f, -1.02f, 0.22f) || Near(p, 2.72f, -0.36f, 0.22f)      // 통 식탁과 걸상
                || Near(p, 1.95f, -1.95f, 0.34f) || Near(p, -1.95f, -0.72f, 0.36f) || Near(p, -1.72f, -1.15f, 0.28f);                                     // 차림표, 과일 상자, 화분
        }

        private float DinerHeight(float x, float z)
        {
            if (diner < 3) return -9f;
            Vector2 p = SeaDiner.Local(x, z);
            float floor = SeaDiner.At(0f, SeaDiner.Floor, 0f).y;
            if (p.x > -1.5f && p.x < 4.5f && p.y > -1.40f && p.y < 1.40f) return p.x < 1.5f && p.y < -0.95f ? -9f : floor;
            return p.x > 2.75f && p.x < 3.75f && p.y > -1.72f && p.y <= -1.40f ? floor - 0.075f : -9f;     // 디딤판
        }

        // ---------- 잔칫상. 자리는 모델과 함께 정했어요 (MeadowParty의 u, v) ----------

        private static bool PartyShut(Vector2 p)
        {
            float side = Mathf.Abs(p.x);
            if (side < 1.20f && Mathf.Abs(p.y) < 0.56f) return true;            // 상
            if (side < 1.32f && p.y >= 0.5f && p.y < 1.0f) return true;         // 그루터기
            return (Mathf.Abs(side - 1.55f) < 0.2f && Mathf.Abs(p.y - 1.25f) < 0.2f) || (Mathf.Abs(side - 1.75f) < 0.2f && Mathf.Abs(p.y + 1.35f) < 0.2f);     // 기둥
        }

        // 상 둘레의 풀은 짧게 깎아 둬요
        private float PartyGrass(float x, float z)
        {
            if (party == 0) return 1f;
            Vector2 p = MeadowParty.Local(x, z);
            float u = p.x / 1.9f, v = (p.y + 0.15f) / 1.6f;
            return u * u * u * u + v * v * v * v < 1f ? 0.36f : 1f;
        }

        /// <summary>이 자리가 데크 위인지</summary>
        public bool OnDeck(Vector3 p) { return deck && DeckAt(p.x - Origin.x, p.z - Origin.z) > -1f; }

        private static float DeckAt(float x, float z)
        {
            if (x > -8.07f && x < -6.35f) return z > -4.47f && z < -2.13f ? DeckTop : -9f;
            if (x >= -6.35f && x < -4.45f) return Mathf.Abs(z + 3.3f) < 0.62f ? DeckTop : -9f;
            return x >= -4.45f && x < -4.11f && Mathf.Abs(z + 3.3f) < 0.52f ? StepTop : -9f;
        }

        private const int Margin = 28;      // 넓히는 칸 수

        private void Awake() { Load(); }

        private void Load()
        {
            if (heights.Length > 0 || map == null) return;
            byte[] b = map.bytes;
            int at = 0;
            side = BitConverter.ToInt32(b, at);
            half = BitConverter.ToSingle(b, at + 4);
            at += 8;
            heights = new float[side * side];
            Buffer.BlockCopy(b, at, heights, 0, heights.Length * 4);
            at += heights.Length * 4;

            int cells = BitConverter.ToInt32(b, at);
            float size = BitConverter.ToSingle(b, at + 4);
            at += 8;
            // 선착장 끝까지 걸을 수 있게 둘레를 7미터씩 넓혀요. 넓힌 자리는 처음에 모두 막혀 있어요
            int wide = cells + Margin * 2;
            Init(wide, size, Origin - new Vector3(wide * size * 0.5f, 0f, wide * size * 0.5f));
            for (int i = 0; i < block.Length; i++)
            {
                int x = i % wide - Margin, z = i / wide - Margin, k = z * cells + x;
                block[i] = x < 0 || z < 0 || x >= cells || z >= cells || (b[at + (k >> 3)] & (1 << (k & 7))) != 0;
            }
            at += (cells * cells + 7) / 8;

            grassSide = BitConverter.ToInt32(b, at);
            at += 4;
            grass = new byte[grassSide * grassSide];
            Buffer.BlockCopy(b, at, grass, 0, grass.Length);
        }

        /// <summary>이 자리의 땅 높이 (월드). 땅 모델의 삼각형과 똑같이 계산해서 발이 뜨지 않아요.</summary>
        public override float HeightAt(Vector3 p)
        {
            if (heights.Length == 0) return Origin.y;
            float step = (side - 1) / (half * 2f);
            float u = Mathf.Clamp((p.x - Origin.x + half) * step, 0f, side - 1.001f), v = Mathf.Clamp((p.z - Origin.z + half) * step, 0f, side - 1.001f);
            int x = (int)u, z = (int)v, i = z * side + x;
            u -= x;
            v -= z;
            float a = heights[i], b = heights[i + 1], c = heights[i + side + 1], d = heights[i + side];
            float land = u >= v ? a + (b - a) * u + (c - b) * v : a + (c - d) * u + (d - a) * v;
            if (deck) land = Mathf.Max(land, DeckAt(p.x - Origin.x, p.z - Origin.z));
            if (tea >= 3) land = Mathf.Max(land, TeaHeight(p.x - Origin.x, p.z - Origin.z));
            if (green >= 3) land = Mathf.Max(land, GreenHeight(p.x - Origin.x, p.z - Origin.z));
            if (diner >= 3) land = Mathf.Max(land, DinerHeight(p.x - Origin.x, p.z - Origin.z));
            if (PierAt(p.x - Origin.x, p.z - Origin.z)) land = Mathf.Max(land, PierDream.Sea + PierDream.Top);
            return Origin.y + Mathf.Max(land, PierDream.Sea);      // 바다 위에서는 물 높이예요
        }

        /// <summary>이 자리에 풀이 자라는 정도 (0이면 길이나 물가). x, z는 초원 가운데에서 본 자리예요.</summary>
        public float GrassAt(float x, float z)
        {
            if (grass.Length == 0) return 0f;
            if (x > -7.6f && x < -3.9f && Mathf.Abs(z + 3.3f) < 0.95f) return 0f;      // 연못 데크로 가는 길
            if (TeaBare(x, z) || GreenBare(x, z)) return 0f;
            int gx = (int)((x + half) / (half * 2f) * grassSide), gz = (int)((z + half) / (half * 2f) * grassSide);
            if (gx < 0 || gz < 0 || gx >= grassSide || gz >= grassSide) return 0f;
            return grass[gz * grassSide + gx] / 255f * 1.2f * PartyGrass(x, z);
        }

        /// <summary>물가까지 남은 거리 (미터). 바다에 들어가면 음수예요. 초원 모델의 물가와 같은 식이에요.</summary>
        public float ToSea(Vector3 p)
        {
            float x = p.x - Origin.x;
            return 26.6f + 1.3f * Mathf.Sin(x * 0.10f + 0.8f) + 0.5f * Mathf.Sin(x * 0.27f + 2f) - (p.z - Origin.z);
        }

        /// <summary>모래사장 위인지</summary>
        public bool OnSand(Vector3 p) { return ToSea(p) < 7.8f && !OnPier(p); }

        public override Vector3 Clamp(Vector3 p)
        {
            Vector2 want = new Vector2(p.x - Origin.x, p.z - Origin.z), flat = Vector2.ClampMagnitude(want, walkRadius);
            if (pier >= 2 && flat != want)
            {
                // 초원의 둘레 밖이라도 선착장 위는 갈 수 있어요. 둘 중 가까운 쪽으로 옮겨요
                Vector2 q1 = PierDream.Local(want.x, want.y), q2 = q1;
                q1 = new Vector2(Mathf.Clamp(q1.x, -0.62f, 0.62f), Mathf.Clamp(q1.y, PierStart, PierWide + 0.2f));
                q2 = new Vector2(Mathf.Clamp(q2.x, -1.3f, 1.3f), Mathf.Clamp(q2.y, PierWide, PierEnd - 0.1f));
                foreach (Vector2 deckAt in new[] { q1, q2 })
                {
                    Vector2 on = deckAt + new Vector2(PierDream.X, PierDream.Z);
                    if ((on - want).sqrMagnitude < (flat - want).sqrMagnitude) flat = on;
                }
            }
            Vector3 q = new Vector3(Origin.x + flat.x, 0f, Origin.z + flat.y);
            q.y = HeightAt(q);
            return q;
        }
    }
}
