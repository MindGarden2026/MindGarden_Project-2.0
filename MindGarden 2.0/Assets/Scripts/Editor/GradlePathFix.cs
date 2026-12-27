#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace MindGarden
{
    // 휴대폰 빌드 때 Firebase 파일의 주소에서 빈칸을 %20으로 바꿔요.
    //  - 프로젝트 폴더 이름에 빈칸이 있으면 "Cannot convert URI ... to a file" 오류로 빌드가 멈춰요.
    //  - settingsTemplate.gradle에도 같은 수정이 있지만, Android Resolver가 그 줄을 다시 쓰면 사라져서 빌드할 때마다 확인해요.
    public class GradlePathFix : IPostGenerateGradleAndroidProject
    {
        private const string Fix = ".replace(\" \", \"%20\")";

        public int callbackOrder { get { return 100; } }

        // path: 만들어진 Gradle 프로젝트의 unityLibrary 폴더. 설정 파일은 그 위 폴더에 있어요
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "..", "settings.gradle");
            if (!File.Exists(file)) return;
            string[] lines = File.ReadAllLines(file);
            bool changed = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (!lines[i].Contains("def unityProjectPath") || lines[i].Contains("%20")) continue;
                lines[i] = lines[i].TrimEnd() + Fix;
                changed = true;
            }
            if (!changed) return;
            File.WriteAllLines(file, lines);
            Debug.Log("[빌드] Firebase 파일 주소의 빈칸을 바꿨어요.");
        }
    }
}
#endif
