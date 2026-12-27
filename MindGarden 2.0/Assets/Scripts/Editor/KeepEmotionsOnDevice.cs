using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace MindGarden.EditorTools
{
    // 안드로이드는 앱 파일을 사용자의 구글 계정에 자동으로 백업해요.
    // 기분 기록은 "이 기기에만" 저장하기로 했으니, 빌드할 때 그 파일들만 자동 백업에서 빼요.
    // (정원 진행 상황은 그대로 백업돼요)
    public class KeepEmotionsOnDevice : IPostGenerateGradleAndroidProject
    {
        private const string Ns = "http://schemas.android.com/apk/res/android";
        private static readonly string[] Files = { "emotions.mge", "emotions.mge.bak", "emotions.mge.tmp", "mg.key", "mg.key2", "mg.key2.tmp",
            "emotions.side.mge", "emotions.side.mge.bak", "emotions.side.mge.tmp", "mg.side.key" };

        public int callbackOrder { get { return 100; } }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string excludes = "";
            foreach (string domain in new[] { "external", "file" })
                foreach (string f in Files)
                    excludes += "    <exclude domain=\"" + domain + "\" path=\"" + f + "\" />\n";

            string xml = Path.Combine(path, "src/main/res/xml");
            Directory.CreateDirectory(xml);
            const string head = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n";
            // 안드로이드 11까지
            File.WriteAllText(Path.Combine(xml, "mg_backup_rules.xml"),
                head + "<full-backup-content>\n" + excludes + "</full-backup-content>\n");
            // 안드로이드 12부터
            File.WriteAllText(Path.Combine(xml, "mg_data_extraction_rules.xml"),
                head + "<data-extraction-rules>\n  <cloud-backup>\n" + excludes + "  </cloud-backup>\n  <device-transfer>\n" +
                excludes + "  </device-transfer>\n</data-extraction-rules>\n");

            string manifest = Path.Combine(path, "src/main/AndroidManifest.xml");
            XmlDocument doc = new XmlDocument();
            doc.Load(manifest);
            XmlElement app = (XmlElement)doc.SelectSingleNode("/manifest/application");
            if (app == null) throw new UnityEditor.Build.BuildFailedException("[마음 정원] AndroidManifest에서 application을 찾지 못했어요.");
            Put(doc, app, "fullBackupContent", "@xml/mg_backup_rules");
            Put(doc, app, "dataExtractionRules", "@xml/mg_data_extraction_rules");
            doc.Save(manifest);
        }

        private static void Put(XmlDocument doc, XmlElement e, string name, string value)
        {
            XmlAttribute a = doc.CreateAttribute("android", name, Ns);
            a.Value = value;
            e.SetAttributeNode(a);
        }
    }
}
