using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 몽이의 꿈: 어디까지 왔는지와 담은 재료
    //  - 담은 재료는 사라지지 않고, 기한도 없어요. 하다가 다른 꿈으로 옮겨도 그대로예요.
    //  - 재료를 모두 담으면 초원의 그 자리에서 [함께 돌보기]를 눌러 한 단계씩 바꿔요 (PondDream).
    public static class MongiDreams
    {
        /// <summary>재료를 담았거나 한 단계가 끝났을 때</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Changed = null; }

        /// <summary>수첩을 찾았는지</summary>
        public static bool Found { get { return ProgressStore.Data.dreamFound; } }

        /// <summary>몽이가 수첩을 찾아 둔 때인지 (튜토리얼을 마치고 식물을 세 가지쯤 심어 본 뒤)</summary>
        public static bool Waiting
        {
            get
            {
                ProgressData d = ProgressStore.Data;
                return !d.dreamFound && d.tutorialState == 2 && d.metPlants != null && d.metPlants.Count >= 3;
            }
        }

        public static void SetFound()
        {
            ProgressStore.Data.dreamFound = true;
            Save();
        }

        public static DreamSave Of(string id)
        {
            ProgressData d = ProgressStore.Data;
            if (d.dreams == null) d.dreams = new List<DreamSave>();
            DreamSave s = d.dreams.Find(x => x != null && x.id == id);
            if (s == null) d.dreams.Add(s = new DreamSave { id = id });
            return s;
        }

        public static bool Done(DreamInfo i) { return i.steps.Length > 0 && Of(i.id).stage >= i.steps.Length; }
        /// <summary>한 번이라도 담았거나 단계를 마쳤는지</summary>
        public static bool Started(DreamInfo i)
        {
            DreamSave s = Of(i.id);
            return s.stage > 0 || s.sun + s.flower + s.crop > 0;
        }
        /// <summary>지금 단계. 다 이뤘으면 null</summary>
        public static DreamStep Step(DreamInfo i) { return Done(i) || i.steps.Length == 0 ? null : i.steps[Of(i.id).stage]; }
        /// <summary>지금 단계의 재료를 모두 담았는지</summary>
        public static bool Full(DreamInfo i)
        {
            DreamStep p = Step(i);
            DreamSave s = Of(i.id);
            return p != null && s.sun >= p.sun && s.flower >= p.flower && s.crop >= p.crop;
        }

        /// <summary>햇살을 most까지 담아요. 담은 수를 돌려줘요</summary>
        public static int GiveSun(DreamInfo i, int most)
        {
            DreamStep p = Step(i);
            if (p == null) return 0;
            DreamSave s = Of(i.id);
            int n = Mathf.Min(most, Mathf.Min(p.sun - s.sun, Sunshine.Amount));
            if (n <= 0 || !Sunshine.TrySpend(n)) return 0;
            s.sun += n;
            Save();
            return n;
        }

        /// <summary>거둔 꽃이나 채소·열매를 하나 담아요</summary>
        public static bool GiveItem(DreamInfo i, PlantData plant, Inventory from)
        {
            DreamStep p = Step(i);
            if (p == null) return false;
            DreamSave s = Of(i.id);
            bool flower = plant.kind == PlantKind.Flower;
            if (flower ? s.flower >= p.flower : s.crop >= p.crop) return false;
            if (!from.TrySpendItem(plant.harvestItemId, 1)) return false;
            if (flower) s.flower++; else s.crop++;
            Save();
            return true;
        }

        /// <summary>한 단계를 마쳐요</summary>
        public static void Advance(DreamInfo i)
        {
            if (!Full(i)) return;
            DreamSave s = Of(i.id);
            s.stage++;
            s.sun = s.flower = s.crop = 0;
            if (Done(i)) s.day = DateTime.Now.ToString("yyyy-MM-dd");
            Save();
        }

        public static void Tell() { if (Changed != null) Changed(); }

        private static void Save()
        {
            ProgressStore.Save();
            Tell();
        }

        // ---------- 기념사진 (이 기기에만 있어요) ----------

        /// <summary>완성한 날의 기념사진. 화면이 가려진 동안 한 번만 찍어서 이 기기에 남겨요</summary>
        /// <param name="size">크게 찍기 (앨범에도 저장할 사진은 2)</param>
        /// <param name="give">찍은 사진과, 수첩에 잘 남았는지를 알려 줘요</param>
        public static IEnumerator Snap(Camera cam, string id, int size = 1, Action<byte[], bool> give = null)
        {
            RenderTexture rt = new RenderTexture(924 * size, 628 * size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            yield return new WaitForEndOfFrame();
            cam.targetTexture = null;
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
            t.Apply(false);
            RenderTexture.active = before;
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            byte[] jpg = t.EncodeToJPG(90);
            bool kept = false;
            try
            {
                System.IO.File.WriteAllBytes(PhotoPath(id), jpg);
                kept = true;
            }
            catch (Exception e) { Debug.LogWarning("[몽이의 꿈] 기념사진을 남기지 못했어요: " + e.Message); }
            UnityEngine.Object.Destroy(t);
            if (give != null) give(jpg, kept);
        }

        public static string PhotoPath(string id) { return System.IO.Path.Combine(Application.persistentDataPath, "dream_" + id + ".jpg"); }
    }
}
