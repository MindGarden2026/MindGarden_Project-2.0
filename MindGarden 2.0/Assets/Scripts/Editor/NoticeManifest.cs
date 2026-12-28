using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEditor.Build;

namespace MindGarden.EditorTools
{
    // 휴대폰 알림에 필요한 것을 빌드할 때 넣어요.
    //  - 알림 권한 (안드로이드 13부터 물어봐요), 휴대폰을 껐다 켠 뒤 맡겨 둔 알림을 되살리는 권한
    //  - 시간이 되면 알림을 띄우는 곳 (MgNotifyReceiver.java)
    //  - 친구 소식을 받는 곳 (MgPushService.java). 알림을 켜기 전에는 구글에 알림 주소를 만들지 않아요
    //  - 화면 맨 위에 보이는 작은 발바닥 그림 (한 가지 색이어야 해요)
    public class NoticeManifest : IPostGenerateGradleAndroidProject
    {
        private const string Ns = "http://schemas.android.com/apk/res/android";
        private const string Push = "com.mindgarden2026.mg.MgPushService", AutoInit = "firebase_messaging_auto_init_enabled";
        private const string Receiver = "com.mindgarden2026.mg.MgNotifyReceiver";

        public int callbackOrder { get { return 102; } }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string art = Path.Combine(path, "src/main/res/drawable");
            Directory.CreateDirectory(art);
            File.WriteAllText(Path.Combine(art, "mg_notify.xml"),
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<vector xmlns:android=\"" + Ns + "\" android:width=\"24dp\" android:height=\"24dp\" android:viewportWidth=\"24\" android:viewportHeight=\"24\">\n"
                + "  <path android:fillColor=\"#FFFFFFFF\" android:pathData=\"" + Oval("12", "16.2", 5.4f, 4.3f) + Oval("4.6", "10.6", 1.9f, 2.4f) + Oval("9.2", "6.2", 2f, 2.7f) + Oval("14.8", "6.2", 2f, 2.7f) + Oval("19.4", "10.6", 1.9f, 2.4f) + "\" />\n</vector>\n");

            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            XmlDocument doc = new XmlDocument();
            doc.Load(file);
            XmlElement root = doc.DocumentElement, app = (XmlElement)doc.SelectSingleNode("/manifest/application");
            if (app == null) throw new BuildFailedException("[몽이네 정원] AndroidManifest에서 application을 찾지 못했어요.");

            foreach (string name in new[] { "android.permission.POST_NOTIFICATIONS", "android.permission.RECEIVE_BOOT_COMPLETED" })
                if (Find(root, "uses-permission", name) == null) root.InsertBefore(Make(doc, "uses-permission", name), app);
            if (Find(app, "receiver", Receiver) == null)
            {
                XmlElement r = Make(doc, "receiver", Receiver), filter = doc.CreateElement("intent-filter");
                Put(doc, r, "exported", "false");
                filter.AppendChild(Make(doc, "action", "android.intent.action.BOOT_COMPLETED"));
                filter.AppendChild(Make(doc, "action", "android.intent.action.MY_PACKAGE_REPLACED"));
                r.AppendChild(filter);
                app.AppendChild(r);
            }
            if (Find(app, "service", Push) == null)
            {
                XmlElement s = Make(doc, "service", Push), filter = doc.CreateElement("intent-filter");
                Put(doc, s, "exported", "false");
                filter.AppendChild(Make(doc, "action", "com.google.firebase.MESSAGING_EVENT"));
                s.AppendChild(filter);
                app.AppendChild(s);
            }
            if (Find(app, "meta-data", AutoInit) == null)
            {
                XmlElement m = Make(doc, "meta-data", AutoInit);
                Put(doc, m, "value", "false");
                app.AppendChild(m);
            }
            doc.Save(file);
        }

        private static string Oval(string cx, string cy, float rx, float ry)
        {
            System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture;
            string size = rx.ToString(c) + "," + ry.ToString(c) + " 0 1,0 ", wide = (rx * 2f).ToString(c);
            return "M" + (float.Parse(cx, c) - rx).ToString(c) + "," + cy + "a" + size + wide + ",0a" + size + "-" + wide + ",0z";
        }

        private static XmlElement Make(XmlDocument doc, string tag, string name)
        {
            XmlElement e = doc.CreateElement(tag);
            Put(doc, e, "name", name);
            return e;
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
