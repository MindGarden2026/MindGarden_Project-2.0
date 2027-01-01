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
        private readonly System.Collections.Generic.List<int> opened = new System.Collections.Generic.List<int>();
        private bool deck;

        /// <summary>데크가 생기면 그 위를 걸을 수 있게 해요</summary>
        public void SetDeck(bool on)
        {
            Load();
            if (deck == on) return;
            deck = on;
            foreach (int i in opened) block[i] = true;
            opened.Clear();
            if (!on) return;
            for (int i = 0; i < block.Length; i++)
            {
                Vector3 c = Center(i) - Origin;
                bool walk = (c.x > -6.7f && c.x < -3.8f && Mathf.Abs(c.z + 3.3f) < 0.44f) || (c.x > -7.9f && c.x < -6.45f && c.z > -4.28f && c.z < -2.32f);
                if (!walk || !block[i]) continue;
                block[i] = false;
                opened.Add(i);
            }
        }

        /// <summary>이 자리가 데크 위인지</summary>
        public bool OnDeck(Vector3 p) { return deck && DeckAt(p.x - Origin.x, p.z - Origin.z) > -1f; }

        private static float DeckAt(float x, float z)
        {
            if (x > -8.07f && x < -6.35f) return z > -4.47f && z < -2.13f ? DeckTop : -9f;
            if (x >= -6.35f && x < -4.45f) return Mathf.Abs(z + 3.3f) < 0.62f ? DeckTop : -9f;
            return x >= -4.45f && x < -4.11f && Mathf.Abs(z + 3.3f) < 0.52f ? StepTop : -9f;
        }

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
            Init(cells, size, Origin - new Vector3(cells * size * 0.5f, 0f, cells * size * 0.5f));
            for (int i = 0; i < block.Length; i++) block[i] = (b[at + (i >> 3)] & (1 << (i & 7))) != 0;
            at += (block.Length + 7) / 8;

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
            return Origin.y + land;
        }

        /// <summary>이 자리에 풀이 자라는 정도 (0이면 길이나 물가). x, z는 초원 가운데에서 본 자리예요.</summary>
        public float GrassAt(float x, float z)
        {
            if (grass.Length == 0) return 0f;
            if (x > -7.6f && x < -3.9f && Mathf.Abs(z + 3.3f) < 0.95f) return 0f;      // 연못 데크로 가는 길
            int gx = (int)((x + half) / (half * 2f) * grassSide), gz = (int)((z + half) / (half * 2f) * grassSide);
            if (gx < 0 || gz < 0 || gx >= grassSide || gz >= grassSide) return 0f;
            return grass[gz * grassSide + gx] / 255f * 1.2f;
        }

        /// <summary>물가까지 남은 거리 (미터). 바다에 들어가면 음수예요. 초원 모델의 물가와 같은 식이에요.</summary>
        public float ToSea(Vector3 p)
        {
            float x = p.x - Origin.x;
            return 26.6f + 1.3f * Mathf.Sin(x * 0.10f + 0.8f) + 0.5f * Mathf.Sin(x * 0.27f + 2f) - (p.z - Origin.z);
        }

        /// <summary>모래사장 위인지</summary>
        public bool OnSand(Vector3 p) { return ToSea(p) < 7.8f; }

        public override Vector3 Clamp(Vector3 p)
        {
            Vector2 flat = Vector2.ClampMagnitude(new Vector2(p.x - Origin.x, p.z - Origin.z), walkRadius);
            Vector3 q = new Vector3(Origin.x + flat.x, 0f, Origin.z + flat.y);
            q.y = HeightAt(q);
            return q;
        }
    }
}
