using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MindGarden.EditorTools
{
    // 이용 기록을 모으는 기능을 꺼요. 개인정보 처리방침에 "분석 도구와 광고 식별자를 쓰지 않아요"라고 적은 것을 지켜요.
    //  - Firebase Analytics: 직접 쓰지 않지만 Firebase에 딸려 와요. 켜지지 않게 하고, 광고 식별자 권한도 빼요.
    //  - Unity 진단과 기기 통계: 새 프로젝트에 기본으로 켜져 있어요. 프로젝트 설정에서 꺼요.
    //  - 빌드 창(Build Profiles)의 Diagnostics도 Disabled인지 봐 주세요. 프로필에서 따로 켜면 그쪽이 먼저예요.
    public class NoTracking : IPostGenerateGradleAndroidProject, IPreprocessBuildWithReport
    {
        private const string Android = "http://schemas.android.com/apk/res/android", Tools = "http://schemas.android.com/tools";

        private static readonly string[] Unused =
        {
            "com.google.android.gms.permission.AD_ID",
            "android.permission.ACCESS_ADSERVICES_AD_ID",
            "android.permission.ACCESS_ADSERVICES_ATTRIBUTION",
            "com.google.android.finsky.permission.BIND_GET_INSTALL_REFERRER_SERVICE",
            "android.permission.READ_EXTERNAL_STORAGE",      // 사진은 저장만 해요
        };

        public int callbackOrder { get { return 103; } }

        // ---------- 안드로이드 ----------

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            XmlDocument doc = new XmlDocument();
            doc.Load(file);
            XmlElement root = doc.DocumentElement;
            XmlElement app = (XmlElement)doc.SelectSingleNode("/manifest/application");
            if (app == null) throw new BuildFailedException("[몽이네 정원] AndroidManifest에서 application을 찾지 못했어요.");
            root.SetAttribute("xmlns:tools", Tools);
            foreach (string name in Unused)
            {
                XmlElement e = Find(root, "uses-permission", name);
                if (e == null)
                {
                    e = doc.CreateElement("uses-permission");
                    Put(doc, e, "android", "name", Android, name);
                    root.InsertBefore(e, app);
                }
                Put(doc, e, "tools", "node", Tools, "remove");
            }
            Meta(doc, app, "firebase_analytics_collection_deactivated", "true");
            Meta(doc, app, "google_analytics_adid_collection_enabled", "false");
            Meta(doc, app, "google_analytics_ssaid_collection_enabled", "false");
            doc.Save(file);
        }

        private static void Meta(XmlDocument doc, XmlElement app, string name, string value)
        {
            XmlElement e = Find(app, "meta-data", name);
            if (e == null)
            {
                e = doc.CreateElement("meta-data");
                Put(doc, e, "android", "name", Android, name);
                app.AppendChild(e);
            }
            Put(doc, e, "android", "value", Android, value);
        }

        private static XmlElement Find(XmlElement parent, string tag, string name)
        {
            foreach (XmlNode n in parent.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e != null && e.Name == tag && e.GetAttribute("name", Android) == name) return e;
            }
            return null;
        }

        private static void Put(XmlDocument doc, XmlElement e, string prefix, string name, string space, string value)
        {
            XmlAttribute a = doc.CreateAttribute(prefix, name, space);
            a.Value = value;
            e.SetAttributeNode(a);
        }

        // ---------- Unity 프로젝트 설정 ----------

        public void OnPreprocessBuild(BuildReport report) { TurnOff(); }

        [InitializeOnLoadMethod]
        private static void OnLoad()
        {
            EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) TurnOff(); };
        }

        private static void TurnOff()
        {
            bool a = Off("ProjectSettings/UnityConnectSettings.asset", "InsightsSettings.m_EngineDiagnosticsEnabled");
            bool b = Off("ProjectSettings/ProjectSettings.asset", "submitAnalytics");
            if (!a && !b) return;
            AssetDatabase.SaveAssets();
            Debug.Log("[몽이네 정원] Unity 진단과 기기 통계 보내기를 껐어요.");
        }

        // 켜져 있던 것을 껐으면 true
        private static bool Off(string file, string name)
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(file);
            if (all.Length == 0 || all[0] == null) return false;
            SerializedObject o = new SerializedObject(all[0]);
            SerializedProperty p = o.FindProperty(name);
            if (p == null)
            {
                Debug.LogWarning("[몽이네 정원] " + name + " 설정을 찾지 못했어요. 프로젝트 설정에서 직접 꺼 주세요.");
                return false;
            }
            bool on = p.propertyType == SerializedPropertyType.Boolean ? p.boolValue : p.intValue != 0;
            if (!on) return false;
            if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = false; else p.intValue = 0;
            o.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
