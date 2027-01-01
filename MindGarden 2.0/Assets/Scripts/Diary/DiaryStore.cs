using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MindGarden
{
    // 꾸민 일기와 사진을 이 휴대폰에만 저장해요. 마음 기록과 같은 열쇠로 잠가요.
    //  - diary.mge: 꾸민 쪽과 그날의 정원, 나중의 나에게 쓴 편지 / diary_photos: 사진 한 장이 파일 하나
    //  - 서버와 구글 백업에는 들어가지 않아요 (KeepEmotionsOnDevice). 휴대폰을 바꿀 때는 백업 파일을 만들어요.
    //  - 열쇠가 잠깐 열리지 않으면(Ready가 false) 읽지도 쓰지도 않아요. 파일은 그대로 있어요.
    public static class DiaryStore
    {
        private const string FileName = "diary.mge", PhotoFolder = "diary_photos", PhotoEnd = ".mgp";
        private const int KeepTextures = 6;

        private static DiaryLog log;
        private static bool clean;          // 파일을 온전히 읽었는지. 아니면 쓰지 않는 사진도 지우지 않아요
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> minis = new Dictionary<string, Texture2D>();     // 모아 볼 때 쓰는 작은 사진

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            log = null;
            clean = false;
            Changed = null;
            textures.Clear();
            minis.Clear();
        }

        public static bool Ready { get { return !EmotionRecords.Store.Waiting; } }
        private static string FilePath { get { return Path.Combine(Application.persistentDataPath, FileName); } }
        private static string Folder { get { return Path.Combine(Application.persistentDataPath, PhotoFolder); } }
        private static string PhotoPath(string id) { return Path.Combine(Folder, id + PhotoEnd); }

        /// <summary>사진 이름은 숫자와 a~f 32글자예요. 백업에서 온 이상한 이름을 걸러요</summary>
        public static bool IsPhotoId(string id)
        {
            if (id == null || id.Length != 32) return false;
            foreach (char c in id) if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            return true;
        }

        // ---------- 읽고 쓰기 ----------

        private static DiaryLog Log
        {
            get
            {
                if (log == null) Load();
                return log;
            }
        }

        private static void Load()
        {
            log = new DiaryLog();
            clean = false;
            if (!Ready) return;
            string file = FilePath, spare = file + ".bak";
            if (!File.Exists(file) && !File.Exists(spare)) { clean = true; return; }
            DiaryLog read = Read(file);
            clean = read != null;
            if (read == null) read = Read(spare);
            if (read != null) { log = read; Sweep(); return; }
            Debug.LogWarning("[일기 꾸미기] 파일을 읽지 못했어요. 이름을 바꿔 두고 새로 시작해요.");
            try
            {
                string stamp = ".corrupt_" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (File.Exists(file)) File.Move(file, file + stamp);
                if (File.Exists(spare)) File.Move(spare, file + stamp + ".bak");
            }
            catch (Exception e) { Debug.LogWarning("[일기 꾸미기] " + e.Message); }
        }

        private static DiaryLog Read(string path)
        {
            try
            {
                byte[] plain;
                if (!File.Exists(path) || !EmotionRecords.Store.Unseal(File.ReadAllBytes(path), out plain)) return null;
                DiaryLog d = JsonUtility.FromJson<DiaryLog>(Encoding.UTF8.GetString(plain));
                if (d == null) return null;
                Fix(d);
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[일기 꾸미기] 읽지 못했어요: " + e.Message);
                return null;
            }
        }

        private static bool Save()
        {
            if (!Ready) return false;
            string file = FilePath;
            try
            {
                File.WriteAllBytes(file + ".tmp", EmotionRecords.Store.Seal(Encoding.UTF8.GetBytes(JsonUtility.ToJson(Log))));
                if (File.Exists(file))
                {
                    File.Copy(file, file + ".bak", true);
                    File.Delete(file);
                }
                File.Move(file + ".tmp", file);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[일기 꾸미기] 저장하지 못했어요: " + e.Message);
                return false;
            }
        }

        // 파일이나 백업에서 온 값을 다듬어요
        internal static void Fix(DiaryLog d)
        {
            if (d.pages == null) d.pages = new List<DiaryPage>();
            if (d.notes == null) d.notes = new List<DiaryNote>();
            if (d.drafts == null) d.drafts = new List<DiaryDraft>();
            Letters.Fix(d);
            d.drafts.RemoveAll(w => w == null || string.IsNullOrEmpty(w.day));
            foreach (DiaryDraft w in d.drafts) { w.text = Short(w.text, EncryptedEmotionStore.MaxMemoLength); w.ask = Short(w.ask, 60); }
            d.pages.RemoveAll(p => p == null || string.IsNullOrEmpty(p.day) || p.day.Length != 10);
            d.notes.RemoveAll(n => n == null || string.IsNullOrEmpty(n.day) || n.day.Length != 10);
            foreach (DiaryNote n in d.notes)
            {
                n.weather = Short(n.weather, 30);
                if (n.reaped == null) n.reaped = new List<string>();
                if (n.reaped.Count > 5) n.reaped.RemoveRange(5, n.reaped.Count - 5);
                for (int i = 0; i < n.reaped.Count; i++) n.reaped[i] = Short(n.reaped[i], 20);
            }
            foreach (DiaryPage p in d.pages)
            {
                if (p.items == null) p.items = new List<DiaryItem>();
                int photos = 0;
                p.items.RemoveAll(i => i == null || i.kind < 0 || i.kind > DiaryItem.Memo || string.IsNullOrEmpty(i.id)
                    || (i.kind == DiaryItem.Photo && (!IsPhotoId(i.id) || ++photos > DiaryPage.MaxPhotos)));
                if (p.items.Count > DiaryPage.MaxItems) p.items.RemoveRange(DiaryPage.MaxItems, p.items.Count - DiaryPage.MaxItems);
                if (p.strokes == null) p.strokes = new List<DiaryStroke>();
                int ink = 0;
                p.strokes.RemoveAll(s => s == null || s.points == null || s.points.Count < 2 || s.points.Count % 2 != 0 || s.pen < 0 || s.pen > DiaryStroke.Marker || (ink += s.points.Count) > DiaryPage.MaxInk * 2);
                foreach (DiaryStroke s in p.strokes) s.width = Within(s.width, 2f, 90f, 10f);
                p.textTop = Within(p.textTop, 200f, 1040f, DiaryPage.TextTop);
                foreach (DiaryItem i in p.items)
                {
                    i.x = Within(i.x, 0f, DiaryPage.Width, DiaryPage.Width * 0.5f);
                    i.y = Within(i.y, 0f, DiaryPage.Height, DiaryPage.Height * 0.5f);
                    i.size = Within(i.size, 40f, DiaryPage.Width, 200f);
                    i.angle = Within(i.angle, -720f, 720f, 0f);
                    i.aspect = Within(i.aspect, 0.3f, 3f, 1f);
                    i.font = Within(i.font, 18f, 90f, 36f);
                    i.text = Short(i.text, EncryptedEmotionStore.MaxMemoLength);
                }
            }
        }

        private static string Short(string s, int most) { return string.IsNullOrEmpty(s) ? "" : s.Length > most ? s.Substring(0, most) : s; }
        private static float Within(float v, float min, float max, float other) { return float.IsNaN(v) || float.IsInfinity(v) ? other : Mathf.Clamp(v, min, max); }

        // ---------- 꾸민 쪽 ----------

        public static bool HasAny { get { return Log.pages.Count > 0 || Log.letters.Count > 0; } }
        public static DiaryLog All { get { return Log; } }

        public static DiaryPage PageOf(DateTime day)
        {
            string key = DiaryPage.Key(day);
            return Log.pages.Find(p => p.day == key);
        }

        /// <summary>그날의 쪽을 바꿔요. page가 null이면 지워요. 저장하지 못하면 false</summary>
        public static bool SetPage(DateTime day, DiaryPage page)
        {
            if (!Ready) return false;
            string key = DiaryPage.Key(day);
            Log.pages.RemoveAll(p => p.day == key);
            if (page != null)
            {
                DiaryPage copy = page.Clone();
                copy.day = key;
                Log.pages.Add(copy);
            }
            bool ok = Save();
            if (Changed != null) Changed();
            return ok;
        }

        /// <summary>백업에서 온 쪽을 더해요. 이미 꾸민 날은 그대로 둬요. 더한 쪽 수를 돌려줘요</summary>
        public static int Merge(DiaryLog other)
        {
            if (other == null || !Ready) return 0;
            Fix(other);
            int added = 0;
            foreach (DiaryPage p in other.pages)
                if (!Log.pages.Exists(q => q.day == p.day)) { Log.pages.Add(p); added++; }
            foreach (DiaryNote n in other.notes)
                if (!Log.notes.Exists(q => q.day == n.day)) Log.notes.Add(n);
            added += Letters.Merge(Log.letters, other.letters);
            Save();
            if (Changed != null) Changed();
            Letters.Tell();
            return added;
        }

        /// <summary>꾸민 쪽과 사진을 모두 지워요 (마음 기록 지우기)</summary>
        public static void Clear()
        {
            log = new DiaryLog();
            clean = Ready;
            DropTextures();
            try
            {
                string root = Application.persistentDataPath;
                foreach (string f in Directory.GetFiles(root, FileName + "*")) File.Delete(f);
                if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            }
            catch (Exception e) { Debug.LogWarning("[일기 꾸미기] 지우지 못한 파일이 있어요: " + e.Message); }
            if (Changed != null) Changed();
            Letters.Tell();
        }

        // ---------- 쓰다 만 일기 ----------

        public static DiaryDraft DraftOf(DateTime day)
        {
            string key = DiaryPage.Key(day);
            return Log.drafts.Find(w => w.day == key);
        }

        /// <summary>쓰던 글을 남겨 두거나(draft), 다 쓴 뒤에 치워요(null)</summary>
        public static void SetDraft(DateTime day, DiaryDraft draft)
        {
            if (!Ready || (draft == null && DraftOf(day) == null)) return;
            string key = DiaryPage.Key(day);
            Log.drafts.RemoveAll(w => w.day == key);
            if (draft != null) { draft.day = key; Log.drafts.Add(draft); }
            Save();
        }

        // ---------- 그날의 정원 ----------

        public static DiaryNote NoteOf(DateTime day, bool make)
        {
            string key = DiaryPage.Key(day);
            DiaryNote n = Log.notes.Find(q => q.day == key);
            if (n == null && make) Log.notes.Add(n = new DiaryNote { day = key });
            return n;
        }

        public static void SaveNotes() { Save(); }

        /// <summary>편지를 바꾼 뒤에 (Letters). 저장하지 못하면 false</summary>
        public static bool SaveLetters() { return Save(); }

        /// <summary>"맑음, 3도  ·  튤립을 거뒀어요" 같은 한 줄. 적을 것이 없으면 빈 글</summary>
        public static string LineOf(DateTime day)
        {
            DiaryNote n = NoteOf(day, false);
            if (n == null) return "";
            string did = "";
            if (n.reaped.Count == 1) did = n.flower && n.count > 1 ? n.reaped[0] + " " + n.count + "송이를 거뒀어요" : KoreanJosa.Fill("{name:을를} 거뒀어요", n.reaped[0]);
            else if (n.reaped.Count == 2) did = KoreanJosa.Fill("{name:과와} ", n.reaped[0]) + KoreanJosa.Fill("{name:을를} 거뒀어요", n.reaped[1]);
            else if (n.reaped.Count > 2) did = KoreanJosa.Fill("{name:과와} ", n.reaped[0]) + n.reaped[1] + " 등을 거뒀어요";
            else if (n.sea) did = "바다까지 걸었어요";
            else if (n.walked) did = "산책을 다녀왔어요";
            string sky = n.weather ?? "";
            return sky.Length > 0 && did.Length > 0 ? sky + "  ·  " + did : sky + did;
        }

        // ---------- 사진 ----------

        /// <summary>사진을 잠가서 저장하고 이름을 돌려줘요. 저장하지 못하면 null</summary>
        public static string AddPhoto(byte[] jpg)
        {
            if (!Ready || jpg == null || jpg.Length == 0) return null;
            string id = Guid.NewGuid().ToString("N");
            try { WriteSealed(id, EmotionRecords.Store.Seal(jpg)); return id; }
            catch (Exception e)
            {
                Debug.LogWarning("[일기 꾸미기] 사진을 저장하지 못했어요: " + e.Message);
                return null;
            }
        }

        private static void WriteSealed(string id, byte[] box)
        {
            Directory.CreateDirectory(Folder);
            string path = PhotoPath(id);
            File.WriteAllBytes(path + ".tmp", box);
            if (File.Exists(path)) File.Delete(path);
            File.Move(path + ".tmp", path);
        }

        /// <summary>백업이 사진을 넣고 꺼낼 때 써요. 다른 스레드에서 부를 수 있게 폴더를 미리 받아 둬요</summary>
        internal class Vault
        {
            private readonly string folder = Folder;
            private readonly IEmotionStore box = EmotionRecords.Store;

            public byte[] Read(string id)
            {
                string path = Path.Combine(folder, id + PhotoEnd);
                byte[] jpg;
                return File.Exists(path) && box.Unseal(File.ReadAllBytes(path), out jpg) ? jpg : null;
            }

            public void Write(string id, byte[] jpg)
            {
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, id + PhotoEnd);
                if (File.Exists(path)) return;
                File.WriteAllBytes(path + ".tmp", box.Seal(jpg));
                File.Move(path + ".tmp", path);
            }
        }

        /// <summary>사진 그림. 읽지 못하면 null</summary>
        public static Texture2D Photo(string id)
        {
            Texture2D t;
            if (textures.TryGetValue(id, out t) && t != null) return t;
            if (!Ready || !IsPhotoId(id)) return null;
            try
            {
                byte[] jpg = new Vault().Read(id);
                if (jpg == null) return null;
                t = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!t.LoadImage(jpg, true)) { UnityEngine.Object.Destroy(t); return null; }
                t.wrapMode = TextureWrapMode.Clamp;
                textures[id] = t;
                return t;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[일기 꾸미기] 사진을 열지 못했어요: " + e.Message);
                return null;
            }
        }

        /// <summary>이 쪽의 사진만 남기고 메모리에서 내려요</summary>
        public static void KeepOnly(DiaryPage page)
        {
            if (textures.Count <= KeepTextures) return;
            List<string> gone = new List<string>();
            foreach (string id in textures.Keys) if (page == null || !page.items.Exists(i => i.id == id)) gone.Add(id);
            foreach (string id in gone) { UnityEngine.Object.Destroy(textures[id]); textures.Remove(id); }
        }

        public static void DropTextures()
        {
            foreach (Texture2D t in textures.Values) if (t != null) UnityEngine.Object.Destroy(t);
            textures.Clear();
            foreach (Texture2D t in minis.Values) if (t != null) UnityEngine.Object.Destroy(t);
            minis.Clear();
        }

        /// <summary>긴 쪽이 300을 넘지 않는 작은 사진. 여러 날을 한꺼번에 볼 때 메모리를 아껴요</summary>
        public static Texture2D SmallPhoto(string id)
        {
            Texture2D t;
            if (minis.TryGetValue(id, out t) && t != null) return t;
            bool had = textures.ContainsKey(id);
            Texture2D big = Photo(id);
            if (big == null) return null;
            minis[id] = t = PhoneFiles.Copy(big, 300);
            if (!had) { textures.Remove(id); UnityEngine.Object.Destroy(big); }
            return t;
        }

        public static void DropSmall(DiaryPage page)
        {
            foreach (DiaryItem i in page.items)
            {
                Texture2D t;
                if (i.kind != DiaryItem.Photo || !minis.TryGetValue(i.id, out t)) continue;
                if (t != null) UnityEngine.Object.Destroy(t);
                minis.Remove(i.id);
            }
        }

        /// <summary>어느 쪽에도 붙어 있지 않은 사진 파일을 지워요</summary>
        public static void Sweep()
        {
            if (!clean || !Ready || !Directory.Exists(Folder)) return;
            HashSet<string> used = new HashSet<string>();
            foreach (DiaryPage p in log.pages) foreach (DiaryItem i in p.items) if (i.kind == DiaryItem.Photo) used.Add(i.id);
            try
            {
                foreach (string f in Directory.GetFiles(Folder))
                    if (!f.EndsWith(PhotoEnd, StringComparison.Ordinal) || !used.Contains(Path.GetFileNameWithoutExtension(f))) File.Delete(f);
            }
            catch (Exception e) { Debug.LogWarning("[일기 꾸미기] 쓰지 않는 사진을 지우지 못했어요: " + e.Message); }
        }
    }
}
