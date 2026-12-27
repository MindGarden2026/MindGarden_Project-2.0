using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace MindGarden
{
    // 메뉴 MindGarden > 구글 로그인 점검
    //  - Firebase에 등록할 서명 지문(SHA-1, SHA-256)을 보여 주고 복사해 줘요.
    //  - google-services.json을 새로 받았는지 확인해 줘요. 파일의 내용은 화면이나 Console에 적지 않아요.
    public class GoogleLoginCheck : EditorWindow
    {
        private string sha1 = "", sha256 = "", problem = "", source = "";
        private bool web, android;

        [MenuItem("MindGarden/구글 로그인 점검", false, 60)]
        private static void Open()
        {
            GoogleLoginCheck w = GetWindow<GoogleLoginCheck>(true, "구글 로그인 점검");
            w.minSize = new Vector2(620f, 330f);
            w.Look();
        }

        private void OnGUI()
        {
            GUIStyle wrap = new GUIStyle(EditorStyles.label) { wordWrap = true };
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("1. 서명 지문 (Firebase에 등록할 값)", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(source, wrap);
            if (problem.Length > 0) EditorGUILayout.HelpBox(problem, MessageType.Warning);
            Row("SHA-1", sha1);
            Row("SHA-256", sha256);
            EditorGUILayout.Space(12f);
            EditorGUILayout.LabelField("2. google-services.json", EditorStyles.boldLabel);
            EditorGUILayout.LabelField((web ? "✔ " : "✘ ") + "구글 로그인 정보가 들어 있어요 (웹 클라이언트)", wrap);
            EditorGUILayout.LabelField((android ? "✔ " : "✘ ") + "이 PC의 SHA-1이 앱에 등록돼 있어요", wrap);
            if (!web || !android) EditorGUILayout.HelpBox("Firebase에서 구글 로그인을 켜고 SHA-1을 등록한 뒤, google-services.json을 다시 받아 Assets 폴더의 파일과 바꿔 주세요.", MessageType.Info);
            else EditorGUILayout.HelpBox("준비가 끝났어요. 휴대폰에 빌드해서 [구글 계정 연결]을 눌러 보세요.", MessageType.Info);
            EditorGUILayout.Space(6f);
            if (GUILayout.Button("다시 확인", GUILayout.Height(30f))) Look();
        }

        private static void Row(string name, string value)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(name, GUILayout.Width(70f));
            EditorGUILayout.SelectableLabel(value, EditorStyles.textField, GUILayout.Height(20f));
            EditorGUI.BeginDisabledGroup(string.IsNullOrEmpty(value));
            if (GUILayout.Button("복사", GUILayout.Width(60f))) EditorGUIUtility.systemCopyBuffer = value;
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();
        }

        private void Look()
        {
            sha1 = sha256 = problem = "";
            try { ReadKey(); }
            catch (Exception e) { problem = "서명 지문을 읽지 못했어요: " + e.Message; }
            ReadJson();
            Repaint();
        }

        private void ReadKey()
        {
            bool own = PlayerSettings.Android.useCustomKeystore;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string store = own ? PlayerSettings.Android.keystoreName : Path.Combine(home, ".android", "debug.keystore");
            string alias = own ? PlayerSettings.Android.keyaliasName : "androiddebugkey";
            string pass = own ? PlayerSettings.Android.keystorePass : "android";
            source = own ? "직접 만든 출시용 서명" : "이 PC의 시험용 서명 (debug.keystore)";
            if (!File.Exists(store)) { problem = "서명 파일이 없어요. 휴대폰 빌드를 한 번 하면 만들어져요.\n" + store; return; }
            if (string.IsNullOrEmpty(pass)) { problem = "Player Settings > Publishing Settings에 서명 비밀번호를 먼저 적어 주세요."; return; }

            string tool = KeyTool();
            if (tool == null) { problem = "Unity의 JDK에서 keytool을 찾지 못했어요. Preferences > External Tools의 JDK를 확인해 주세요."; return; }
            ProcessStartInfo info = new ProcessStartInfo(tool, "-J-Duser.language=en -list -v -keystore \"" + store + "\" -storepass:env MG_STORE_PASS" + (own ? " -alias \"" + alias + "\"" : ""))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            info.EnvironmentVariables["MG_STORE_PASS"] = pass;       // 비밀번호가 명령줄에 남지 않게
            string said = "";
            using (Process p = Process.Start(info))
            {
                p.ErrorDataReceived += (s, e) => { };
                p.BeginErrorReadLine();
                string text = p.StandardOutput.ReadToEnd();
                p.WaitForExit(15000);
                foreach (string l in text.Split('\n')) if (l.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0) { said = "\n" + l.Trim(); break; }
                sha1 = Regex.Match(text, "SHA1:\\s*([0-9A-F:]{59})").Groups[1].Value;
                sha256 = Regex.Match(text, "SHA256:\\s*([0-9A-F:]{95})").Groups[1].Value;
            }
            if (sha1.Length == 0) problem = "서명 지문을 찾지 못했어요. 서명 파일의 별칭과 비밀번호를 확인해 주세요." + said + "\n" + store;
        }

        private static string KeyTool()
        {
            string exe = Application.platform == RuntimePlatform.WindowsEditor ? "keytool.exe" : "keytool";
            string jdk = null;
#if UNITY_ANDROID
            jdk = UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath;
#endif
            foreach (string root in new[] { jdk, Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines/AndroidPlayer/OpenJDK"), Environment.GetEnvironmentVariable("JAVA_HOME") })
            {
                if (string.IsNullOrEmpty(root)) continue;
                string file = Path.Combine(root, "bin", exe);
                if (File.Exists(file)) return file;
            }
            return null;
        }

        [Serializable] private class Json { public Client[] client; }
        [Serializable] private class Client { public Info client_info; public OAuth[] oauth_client; }
        [Serializable] private class Info { public Package android_client_info; }
        [Serializable] private class Package { public string package_name; public string certificate_hash; }
        [Serializable] private class OAuth { public string client_id; public int client_type; public Package android_info; }

        private void ReadJson()
        {
            web = android = false;
            string file = Path.Combine(Application.dataPath, "google-services.json");
            if (!File.Exists(file)) return;
            Json j = JsonUtility.FromJson<Json>(File.ReadAllText(file));
            string app = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android), mine = sha1.Replace(":", "").ToLowerInvariant();
            if (j == null || j.client == null) return;
            foreach (Client c in j.client)
            {
                if (c.client_info == null || c.client_info.android_client_info == null || c.client_info.android_client_info.package_name != app || c.oauth_client == null) continue;
                foreach (OAuth o in c.oauth_client)
                {
                    if (o.client_type == 3) web = true;
                    if (o.client_type == 1 && o.android_info != null && mine.Length > 0 && (o.android_info.certificate_hash ?? "").ToLowerInvariant() == mine) android = true;
                }
            }
        }
    }
}
