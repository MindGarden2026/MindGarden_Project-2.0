using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 방에 놓인 가구들
    //  - 방은 8x8칸, 한 칸은 50cm예요. 칸 (0, 0)은 왼쪽 뒤 모서리, 오른쪽이 +X, 앞쪽이 +Y예요.
    //  - turn은 90도씩 돌린 횟수예요. 0이면 앞을 보고, 1이면 오른쪽을 봐요 (왼쪽 벽에 붙이기 좋은 방향).
    //  - 놓을 수 있는지와 저장은 PlayerShop이 맡고, 여기서는 모델을 보여 줘요.
    public class RoomFurniture : MonoBehaviour
    {
        public const float CellSize = 0.5f;
        private const float Half = PlayerShop.RoomSize * CellSize * 0.5f;

        [SerializeField] private ShopKeeper keeper;
        [Tooltip("방 가운데 바닥")]
        [SerializeField] private Transform room;

        public class Piece
        {
            public PlacedFurniture entry;
            public ShopItem item;
            public Transform view;
            public Renderer[] parts;
        }

        private readonly List<Piece> pieces = new List<Piece>();
        private bool built;

        public event Action Changed;
        public PlayerShop Shop { get { return keeper.Shop; } }
        public ShopKeeper Keeper { get { return keeper; } }
        public IList<Piece> All { get { Build(); return pieces; } }

        // 방이 처음 켜지기 전에 한 번만 만들어요
        private void Build()
        {
            if (built) return;
            built = true;
            foreach (PlacedFurniture p in Shop.Data.roomPlaced) Create(p);
        }

        private Piece Create(PlacedFurniture entry)
        {
            ShopItem item = Shop.Catalog_Find(entry.id);
            if (item == null || item.model == null) return null;
            Piece piece = new Piece { entry = entry, item = item };
            piece.view = new GameObject("Furniture_" + entry.id).transform;
            piece.view.SetParent(room, false);
            Instantiate(item.model, piece.view, false);
            piece.parts = piece.view.GetComponentsInChildren<Renderer>();
            pieces.Add(piece);
            Put(piece);
            return piece;
        }

        private static void Put(Piece p)
        {
            p.view.localPosition = CenterOf(p.item, p.entry.gx, p.entry.gy, p.entry.turn);
            p.view.localRotation = Quaternion.Euler(0f, -90f * p.entry.turn, 0f);
        }

        // ---------- 자리 계산 (방 가운데 기준) ----------

        /// <summary>가구가 차지하는 자리의 가운데</summary>
        public static Vector3 CenterOf(ShopItem item, int gx, int gy, int turn)
        {
            Vector2Int f = PlayerShop.FootprintOf(item, turn);
            return new Vector3((gx + f.x * 0.5f) * CellSize - Half, 0f, Half - (gy + f.y * 0.5f) * CellSize);
        }

        /// <summary>누른 자리가 가구 가운데에 오도록 고른 칸</summary>
        public Vector2Int CellFor(ShopItem item, Vector3 world, int turn)
        {
            Vector3 p = world - room.position;
            Vector2Int f = PlayerShop.FootprintOf(item, turn);
            return new Vector2Int(
                Mathf.Clamp(Mathf.RoundToInt((p.x + Half) / CellSize - f.x * 0.5f), 0, PlayerShop.RoomSize - f.x),
                Mathf.Clamp(Mathf.RoundToInt((Half - p.z) / CellSize - f.y * 0.5f), 0, PlayerShop.RoomSize - f.y));
        }

        public Vector3 CellCenter(int gx, int gy)
        {
            return room.position + new Vector3((gx + 0.5f) * CellSize - Half, 0f, Half - (gy + 0.5f) * CellSize);
        }

        public bool InRoom(Vector3 world)
        {
            Vector3 p = world - room.position;
            return Mathf.Abs(p.x) <= Half && Mathf.Abs(p.z) <= Half;
        }

        /// <summary>돌아가야 하는 가구가 이 자리를 막는지 (margin: 몸 반지름)</summary>
        public bool Blocks(Vector3 world, float margin)
        {
            Vector3 p = world - room.position;
            foreach (Piece k in All)
            {
                if (k.item.flat) continue;
                Vector3 c = CenterOf(k.item, k.entry.gx, k.entry.gy, k.entry.turn);
                Vector2Int f = PlayerShop.FootprintOf(k.item, k.entry.turn);
                if (Mathf.Abs(p.x - c.x) < f.x * CellSize * 0.5f - 0.05f + margin && Mathf.Abs(p.z - c.z) < f.y * CellSize * 0.5f - 0.05f + margin) return true;
            }
            return false;
        }

        // ---------- 찾기 ----------

        /// <summary>화면에서 누른 가구 (러그는 빼고, 가장 앞의 것)</summary>
        public Piece Hit(Ray ray)
        {
            Piece found = null;
            float best = float.MaxValue, d;
            foreach (Piece p in All)
            {
                if (p.item.flat) continue;
                foreach (Renderer r in p.parts)
                    if (r.bounds.IntersectRay(ray, out d) && d < best) { best = d; found = p; }
            }
            return found;
        }

        /// <summary>이 자리에 깔린 러그</summary>
        public Piece FlatAt(Vector3 world)
        {
            Vector3 p = world - room.position;
            foreach (Piece k in All)
            {
                if (!k.item.flat) continue;
                Vector3 c = CenterOf(k.item, k.entry.gx, k.entry.gy, k.entry.turn);
                Vector2Int f = PlayerShop.FootprintOf(k.item, k.entry.turn);
                if (Mathf.Abs(p.x - c.x) <= f.x * CellSize * 0.5f && Mathf.Abs(p.z - c.z) <= f.y * CellSize * 0.5f) return k;
            }
            return null;
        }

        // ---------- 놓기 · 옮기기 · 창고에 넣기 ----------

        public Piece TryPlace(ShopItem item, int gx, int gy, int turn)
        {
            Build();
            PlacedFurniture e = Shop.PlaceInRoom(item, gx, gy, turn);
            if (e == null) return null;
            Piece p = Create(e);
            Done(p);
            return p;
        }

        public bool TryMove(Piece p, int gx, int gy, int turn)
        {
            if (p == null || !Shop.MoveInRoom(p.entry, gx, gy, turn)) return false;
            Put(p);
            Done(p);
            return true;
        }

        public void Stow(Piece p)
        {
            if (p == null || !Shop.StowFromRoom(p.entry)) return;
            pieces.Remove(p);
            Destroy(p.view.gameObject);
            Done(null);
        }

        private void Done(Piece p)
        {
            ProgressStore.Save();
            if (p != null) StartCoroutine(Pop(p.view));
            if (Changed != null) Changed();
        }

        private static IEnumerator Pop(Transform t)
        {
            const float time = 0.28f;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                if (t == null) yield break;
                float k = e / time, s = Mathf.Lerp(0.8f, 1f, k) + Mathf.Sin(k * Mathf.PI) * 0.08f;
                t.localScale = new Vector3(s, s, s);
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }
    }
}
