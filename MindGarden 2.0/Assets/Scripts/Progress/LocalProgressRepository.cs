// =============================================================
// LocalProgressRepository.cs
// 진행 상황을 기기 안의 파일(progress.json)로 저장합니다.
//
// 저장은 "임시 파일에 먼저 쓰고 → 교체" 방식이라, 저장 도중 앱이 꺼져도
// 파일이 반쯤 깨지는 일을 줄여 줍니다. 직전 백업(.bak)도 남깁니다.
// =============================================================
using System;
using System.IO;
using UnityEngine;

namespace MindGarden
{
    public class LocalProgressRepository : IProgressRepository
    {
        private const string FileName = "progress.json";
        private readonly string path;
        private readonly string backupPath;

        /// <param name="folder">저장 폴더. 비워 두면 앱 전용 폴더(persistentDataPath)를 씁니다.</param>
        public LocalProgressRepository(string folder = null)
        {
            if (string.IsNullOrEmpty(folder))
                folder = Application.persistentDataPath;

            path = Path.Combine(folder, FileName);
            backupPath = path + ".bak";
        }

        public ProgressData Load()
        {
            if (TryRead(path, out ProgressData data) || TryRead(backupPath, out data))
                return data;

            KeepBroken();
            return new ProgressData(); // 첫 실행이거나 읽을 수 없으면 빈 상태로 시작
        }

        // 두 파일이 있는데도 모두 읽지 못하면, 새 정원이 덮어쓰기 전에 따로 남겨 둬요 (나중에 되살려 볼 수 있게)
        private void KeepBroken()
        {
            foreach (string file in new[] { path, backupPath })
            {
                try { if (File.Exists(file)) File.Copy(file, file + ".broken", true); }
                catch (Exception e) { Debug.LogWarning("[ProgressRepo] 깨진 파일을 남겨 두지 못했어요: " + e.Message); }
            }
        }

        public void Save(ProgressData data)
        {
            if (data == null) return;

            try
            {
                string json = JsonUtility.ToJson(data);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, json);              // 1) 임시 파일에 먼저 씀

                if (File.Exists(path))
                {
                    File.Copy(path, backupPath, true);      // 2) 기존 파일을 백업으로 복사
                    File.Delete(path);
                }
                File.Move(tmp, path);                       // 3) 임시 파일을 본 파일로 교체
            }
            catch (Exception e)
            {
                Debug.LogError("[ProgressRepo] 저장 실패: " + e.Message);
            }
        }

        private static bool TryRead(string filePath, out ProgressData data)
        {
            data = null;
            if (!File.Exists(filePath)) return false;

            try
            {
                string json = File.ReadAllText(filePath);
                ProgressData parsed = JsonUtility.FromJson<ProgressData>(json);
                if (parsed == null) return false;
                if (parsed.plots == null) parsed.plots = new System.Collections.Generic.List<PlotSave>();
                if (parsed.trees == null) parsed.trees = new System.Collections.Generic.List<TreeSave>();   // 예전 저장 파일 대응
                if (parsed.inventory == null) parsed.inventory = new InventoryData();   // 예전 저장 파일 대응
                if (parsed.takenGifts == null) parsed.takenGifts = new System.Collections.Generic.List<string>();
                if (parsed.shop == null) parsed.shop = new ShopData();

                data = parsed;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[ProgressRepo] 읽기 실패 (" + Path.GetFileName(filePath) + "): " + e.Message);
                return false;
            }
        }
    }
}
