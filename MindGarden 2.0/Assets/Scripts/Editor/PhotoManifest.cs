using System.IO;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;

namespace MindGarden.EditorTools
{
    // 사진 찍기와 앱 잠금에 필요한 것을 빌드할 때 AndroidManifest에 넣어요.
    //  - 안드로이드 9까지만 쓰는 저장 권한 (10부터는 권한 없이 앨범에 저장돼요)
    //  - 지문이나 얼굴로 잠금을 여는 권한 (따로 물어보지 않아요)
    //  - [보내기]로 고른 앱에만 그 사진 한 장을 보여 주는 창구 (MgPhotoProvider.java)
    public class PhotoManifest : IPostGenerateGradleAndroidProject
    {
        private const string Ns = "http://schemas.android.com/apk/res/android";
        private const string Bio = "android.permission.USE_BIOMETRIC";
        private const string Write = "android.permission.WRITE_EXTERNAL_STORAGE", Provider = "com.mindgarden2026.mg.MgPhotoProvider";

        public int callbackOrder { get { return 101; } }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            XmlDocument doc = new XmlDocument();
            doc.Load(file);
            XmlElement root = doc.DocumentElement, app = (XmlElement)doc.SelectSingleNode("/manifest/application");
            if (app == null) throw new BuildFailedException("[몽이네 정원] AndroidManifest에서 application을 찾지 못했어요.");

            if (Find(root, "uses-permission", Write) == null)
            {
                XmlElement p = doc.CreateElement("uses-permission");
                Put(doc, p, "name", Write);
                Put(doc, p, "maxSdkVersion", "28");
                root.InsertBefore(p, app);
            }
            if (Find(root, "uses-permission", Bio) == null)
            {
                XmlElement p = doc.CreateElement("uses-permission");
                Put(doc, p, "name", Bio);
                root.InsertBefore(p, app);
            }
            if (Find(app, "provider", Provider) == null)
            {
                XmlElement p = doc.CreateElement("provider");
                Put(doc, p, "name", Provider);
                Put(doc, p, "authorities", PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android) + ".photos");
                Put(doc, p, "exported", "false");
                Put(doc, p, "grantUriPermissions", "true");
                app.AppendChild(p);
            }
            doc.Save(file);
        }

        private static XmlElement Find(XmlElement parent, string tag, string name)
        {
            foreach (XmlNode n in parent.ChildNodes)
            {
                XmlElement e = n as XmlElement;
                if (e != null && e.Name == tag && e.GetAttribute("name", Ns) == name) return e;
            }
            return null;
        }

        private static void Put(XmlDocument doc, XmlElement e, string name, string value)
        {
            XmlAttribute a = doc.CreateAttribute("android", name, Ns);
            a.Value = value;
            e.SetAttributeNode(a);
        }
    }
}
