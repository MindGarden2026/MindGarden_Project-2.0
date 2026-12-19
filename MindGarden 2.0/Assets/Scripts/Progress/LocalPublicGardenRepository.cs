// =============================================================
// LocalPublicGardenRepository.cs
// 공개용 정원 정보를 기기 안 파일(public_garden.json)에 저장합니다.
// 서버가 생기기 전까지 "방문 기능"을 시험해 보는 용도예요.
// =============================================================
using System;
using System.IO;
using UnityEngine;

namespace MindGarden
{
    public class LocalPublicGardenRepository : IPublicGardenRepository
    {
        private const string FileName = "public_garden.json";
        private readonly string path;

        public string FilePath { get { return path; } }

        public LocalPublicGardenRepository(string folder = null)
        {
            if (string.IsNullOrEmpty(folder)) folder = Application.persistentDataPath;
            path = Path.Combine(folder, FileName);
        }

        public void Publish(PublicGardenData data)
        {
            if (data == null) return;
            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogError("[PublicGarden] 저장 실패: " + e.Message);
            }
        }

        public PublicGardenData Fetch(string ownerId)
        {
            if (!File.Exists(path)) return null;
            try
            {
                PublicGardenData d = JsonUtility.FromJson<PublicGardenData>(File.ReadAllText(path));
                if (d == null) return null;
                if (d.appearance == null) d.appearance = new System.Collections.Generic.List<PublicAppearanceEntry>();
                if (d.furniture == null) d.furniture = new System.Collections.Generic.List<PublicFurnitureEntry>();
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PublicGarden] 읽기 실패: " + e.Message);
                return null;
            }
        }
    }
}
