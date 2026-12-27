using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 풀이 나지 않는 자리.
    //  - 고정 자리(돌길·바위·나무 밑동·벤치): 장면을 만들 때 10cm 칸 지도로 구워 둬요.
    //  - 바뀌는 자리(밭): 밭을 놓고 옮길 때마다 GardenPlots가 알려 줘요.
    [ExecuteAlways]
    public class GrassMask : MonoBehaviour
    {
        public const int Resolution = 160;      // 16m를 10cm 칸으로
        public const float CellsPerMeter = 10f;
        public const float HalfSize = 8f;

        [SerializeField, HideInInspector] private byte[] baked = new byte[0];

        private static GrassMask instance;
        private readonly List<Rect> areas = new List<Rect>();

        /// <summary>풀 없는 자리가 바뀌었어요. (바뀐 범위, x = 월드 X, y = 월드 Z)</summary>
        public static event Action<Rect> Changed;

        private void OnEnable()
        {
            instance = this;
            Notify(new Rect(-HalfSize, -HalfSize, HalfSize * 2f, HalfSize * 2f));
        }

        private void OnDisable()
        {
            areas.Clear();
            if (instance == this) instance = null;
        }

        /// <summary>이 자리에 풀을 심으면 안 되는지 (월드 좌표)</summary>
        public static bool Blocked(float x, float z)
        {
            GrassMask m = instance;
            if (m == null) return false;

            Vector2 p = new Vector2(x, z);
            for (int i = 0; i < m.areas.Count; i++)
                if (m.areas[i].Contains(p)) return true;

            if (m.baked == null || m.baked.Length * 8 < Resolution * Resolution) return false;
            int ix = Mathf.FloorToInt((x + HalfSize) * CellsPerMeter);
            int iz = Mathf.FloorToInt((z + HalfSize) * CellsPerMeter);
            if (ix < 0 || iz < 0 || ix >= Resolution || iz >= Resolution) return false;
            int k = iz * Resolution + ix;
            return (m.baked[k >> 3] & (1 << (k & 7))) != 0;
        }

        public static void AddArea(Rect r)
        {
            if (instance == null) return;
            instance.areas.Add(r);
            Notify(r);
        }

        public static void RemoveArea(Rect r)
        {
            if (instance == null) return;
            if (instance.areas.Remove(r)) Notify(r);
        }

        /// <summary>풀 없는 자리를 통째로 바꾸고, 원래 있던 것을 돌려줘요 (친구 정원에 다녀올 때)</summary>
        public static List<Rect> Swap(List<Rect> with)
        {
            List<Rect> old = new List<Rect>();
            if (instance == null) return old;
            old.AddRange(instance.areas);
            instance.areas.Clear();
            if (with != null) instance.areas.AddRange(with);
            Notify(new Rect(-HalfSize, -HalfSize, HalfSize * 2f, HalfSize * 2f));
            return old;
        }

        private static void Notify(Rect r)
        {
            if (Changed != null) Changed(r);
        }
    }
}
