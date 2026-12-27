using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 밭에서 다 키워 정원으로 옮겨 심은 나무들.
    //  - 1m 칸 하나에 한 그루. 밭과 나무는 같은 칸에 놓을 수 없어요.
    //  - [정원 가꾸기]에서 나무를 눌러 다른 칸으로 옮기거나 없앨 수 있어요.
    public class GardenTrees : MonoBehaviour
    {
        [SerializeField] private GardenPlots plots;
        [SerializeField] private GardenPlants plants;
        [Tooltip("정원에 심으면 밭에 있을 때보다 이만큼 커져요")]
        [SerializeField] private float gardenScale = 1.35f;

        public class Tree
        {
            public TreeSave save;
            public Transform view;
            public Vector2Int Cell { get { return new Vector2Int(save.gx, save.gy); } }
        }

        private readonly List<Tree> trees = new List<Tree>();

        public event Action Changed;
        public IList<Tree> All { get { return trees; } }

        private void Awake()
        {
            // 밭을 불러오기 전에 나무 자리를 먼저 알려 줘요
            foreach (TreeSave s in ProgressStore.Data.trees)
                if (s != null) trees.Add(new Tree { save = s });
        }

        private void OnEnable()
        {
            if (plots != null) plots.Occupied = HasTree;
        }

        private void OnDisable()
        {
            if (plots != null) plots.Occupied = null;
        }

        private void Start()
        {
            foreach (Tree t in trees) CreateView(t, false);
            Raise();
        }

        private bool HasTree(Vector2Int cell) { return At(cell) != null; }

        public Tree At(Vector2Int cell)
        {
            foreach (Tree t in trees) if (t.Cell == cell) return t;
            return null;
        }

        /// <summary>화면에서 나무를 눌렀는지 (잎까지 포함해서)</summary>
        public Tree Hit(Ray ray)
        {
            Tree found = null;
            float best = float.MaxValue;
            foreach (Tree t in trees)
            {
                const float height = 1.9f;
                Bounds b = new Bounds(GardenPlots.CellCenter(t.Cell) + Vector3.up * height * 0.5f, new Vector3(0.8f, height, 0.8f));
                float d;
                if (b.IntersectRay(ray, out d) && d < best) { best = d; found = t; }
            }
            return found;
        }

        /// <summary>나무를 심어요. 저장은 부른 쪽에서 해요.</summary>
        public bool TryPlace(PlantData plant, Vector2Int cell)
        {
            if (plant == null || !plots.CanPlace(cell)) return false;
            Tree t = new Tree { save = new TreeSave { plantId = plant.id, gx = cell.x, gy = cell.y } };
            ProgressStore.Data.trees.Add(t.save);
            trees.Add(t);
            CreateView(t, true);
            Raise();
            return true;
        }

        public bool TryMove(Tree tree, Vector2Int cell)
        {
            if (tree == null || !plots.CanPlace(cell)) return false;
            GrassMask.RemoveArea(AreaOf(tree.Cell));
            tree.save.gx = cell.x;
            tree.save.gy = cell.y;
            GrassMask.AddArea(AreaOf(cell));
            if (tree.view != null)
            {
                tree.view.position = GardenPlots.CellCenter(cell);
                StartCoroutine(Pop(tree.view));
            }
            AudioManager.Play(SfxId.TreePlant);
            ProgressStore.Save();
            Raise();
            return true;
        }

        /// <summary>나무를 없애요. 되돌릴 수 없으니 먼저 꼭 물어봐 주세요.</summary>
        public bool TryRemove(Tree tree)
        {
            if (tree == null || !trees.Remove(tree)) return false;
            GrassMask.RemoveArea(AreaOf(tree.Cell));
            ProgressStore.Data.trees.Remove(tree.save);
            if (tree.view != null) Destroy(tree.view.gameObject);
            AudioManager.Play(SfxId.Uproot);
            ProgressStore.Save();
            Raise();
            return true;
        }

        public PlantData PlantOf(Tree tree) { return tree != null ? plants.TypeOf(tree.save.plantId) : null; }

        private void CreateView(Tree t, bool pop)
        {
            t.view = Show(t.save.plantId, t.Cell, transform);
            GrassMask.AddArea(AreaOf(t.Cell));
            if (pop) StartCoroutine(Pop(t.view));
        }

        /// <summary>다 자란 나무의 모습만 세워요 (저장하지 않아요. 친구 정원의 나무도 이걸로 보여 줘요)</summary>
        public Transform Show(string plantId, Vector2Int cell, Transform parent)
        {
            PlantData plant = plants.TypeOf(plantId);
            GameObject model = plant != null ? plant.GetModel(PlantData.StageCount - 1) : null;
            Transform v = new GameObject("Tree_" + plantId).transform;
            v.SetParent(parent, false);
            v.position = GardenPlots.CellCenter(cell);
            v.rotation = Quaternion.Euler(0f, (cell.x * 73 + cell.y * 151) % 360, 0f);     // 나무마다 다른 방향
            if (model != null) Instantiate(model, v, false).transform.localScale *= gardenScale;
            return v;
        }

        /// <summary>밑동 둘레에만 풀을 비워요</summary>
        public static Rect AreaOf(Vector2Int c) { return new Rect(c.x + 0.34f, c.y + 0.34f, 0.32f, 0.32f); }

        private static IEnumerator Pop(Transform t)
        {
            const float time = 0.5f;
            for (float e = 0f; e < time; e += Time.deltaTime)
            {
                if (t == null) yield break;
                float k = e / time;
                float s = Mathf.Lerp(0.5f, 1f, 1f - Mathf.Pow(1f - k, 3f)) + Mathf.Sin(k * 3.14159f) * 0.08f;
                t.localScale = new Vector3(s, s, s);
                yield return null;
            }
            if (t != null) t.localScale = Vector3.one;
        }

        private void Raise()
        {
            if (Changed != null) Changed();
        }
    }
}
