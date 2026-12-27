#if UNITY_ANDROID
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor.Android;
using UnityEngine;

namespace MindGarden
{
    // 휴대폰에 보이는 앱 이름을 정해요.
    //  - Player Settings의 Product Name을 바꾸면 에디터의 저장 폴더도 바뀌어서, 지금까지 가꾼 정원과 마음 기록이 사라진 것처럼 보여요.
    //    그래서 그 이름은 그대로 두고, 빌드할 때 휴대폰 이름만 바꿔 적어요.
    public class AndroidAppName : IPostGenerateGradleAndroidProject
    {
        public const string Name = "몽이네 정원";

        public int callbackOrder { get { return 110; } }

        // path: 만들어진 Gradle 프로젝트의 unityLibrary 폴더
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            int changed = 0;
            foreach (string module in new[] { "launcher", "unityLibrary" })
            {
                string res = Path.Combine(path, "..", module, "src", "main", "res");
                if (!Directory.Exists(res)) continue;
                foreach (string file in Directory.GetFiles(res, "strings.xml", SearchOption.AllDirectories))
                {
                    string before = File.ReadAllText(file);
                    string after = Regex.Replace(before, "(<string name=\"app_name\"[^>]*>)[^<]*(</string>)", "$1" + Name + "$2");
                    if (after == before) continue;
                    File.WriteAllText(file, after, new UTF8Encoding(false));
                    changed++;
                }
            }
            if (changed > 0) Debug.Log("[빌드] 앱 이름을 " + Name + "으로 적었어요.");
            else Debug.LogWarning("[빌드] 앱 이름을 적을 곳을 찾지 못했어요. 휴대폰에서 앱 이름을 확인해 주세요.");
        }
    }
}
#endif
