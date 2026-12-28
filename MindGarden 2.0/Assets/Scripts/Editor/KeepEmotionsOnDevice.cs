using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace MindGarden.EditorTools
{
    // 안드로이드는 앱 파일을 사용자의 구글 계정에 자동으로 백업해요.
    // "이 기기에만" 저장하기로 한 것(기분 기록, 몽이가 부르는 이름, 친구 메모, 잠금 비밀번호)이 함께 올라가지 않게,
    // 정원 파일(progress.json) 하나만 백업하도록 정해요. 여기 적지 않은 파일과 설정은 모두 백업에서 빠져요.
    public class KeepEmotionsOnDevice : IPostGenerateGradleAndroidProject
    {
        private const string Ns = "http://schemas.android.com/apk/res/android";
        private const string Garden = "progress.json";

        public int callbackOrder { get { return 100; } }

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string only = "";
            foreach (string domain in new[] { "external", "file" }) only += "    <include domain=\"" + domain + "\" path=\"" + Garden + "\" />\n";

            string xml = Path.Combine(path, "src/main/res/xml");
            Directory.CreateDirectory(xml);
            const string head = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n";
            // 안드로이드 11까지
            File.WriteAllText(Path.Combine(xml, "mg_backup_rules.xml"),
                head + "<full-backup-content>\n" + only + "</full-backup-content>\n");
            // 안드로이드 12부터
            File.WriteAllText(Path.Combine(xml, "mg_data_extraction_rules.xml"),
                head + "<data-extraction-rules>\n  <cloud-backup>\n" + only + "  </cloud-backup>\n  <device-transfer>\n" +
                only + "  </device-transfer>\n</data-extraction-rules>\n");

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
