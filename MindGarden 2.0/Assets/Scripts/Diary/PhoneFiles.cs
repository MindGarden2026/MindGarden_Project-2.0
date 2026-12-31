using System;
using System.IO;
using UnityEngine;

namespace MindGarden
{
    // 휴대폰의 사진 고르기 창과 파일 창을 열어요. 안드로이드 쪽은 Assets/Plugins/Android/MgFiles.java 예요.
    //  - 권한을 묻지 않아요. 고른 것 하나만 읽을 수 있어요.
    //  - 사진은 크기를 줄여서 가져와요. 찍은 곳 같은 정보는 이때 빠져요.
    //  - Unity 편집기에서는 컴퓨터의 파일 창이 열려요.
    public class PhoneFiles : MonoBehaviour
    {
        public enum Answer { Done, Cancelled, Failed }

        public const int PhotoSide = 1200;
        private const string Java = "com.mindgarden2026.mg.MgFiles";

        private static PhoneFiles me;
        private Action<Answer> waiting;

        private static PhoneFiles Me
        {
            get
            {
                if (me == null) me = new GameObject("PhoneFiles").AddComponent<PhoneFiles>();
                return me;
            }
        }

        public static string Temp(string name) { return Path.Combine(Application.temporaryCachePath, name); }

        public static void Forget(string path)
        {
            try { if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path); }
            catch (Exception e) { Debug.LogWarning("[몽이네 정원] 임시 파일을 지우지 못했어요: " + e.Message); }
        }

        /// <summary>사진첩에서 하나를 골라 path에 작은 jpg로 담아요</summary>
        public static void PickPhoto(string path, Action<Answer> done)
        {
#if UNITY_EDITOR
            string file = UnityEditor.EditorUtility.OpenFilePanel("사진 고르기", "", "jpg,jpeg,png");
            done(string.IsNullOrEmpty(file) ? Answer.Cancelled : Shrink(file, path, PhotoSide) ? Answer.Done : Answer.Failed);
#else
            Ask("photo", path, "", done);
#endif
        }

        /// <summary>파일 하나를 골라 path로 가져와요</summary>
        public static void OpenFile(string path, Action<Answer> done)
        {
#if UNITY_EDITOR
            string file = UnityEditor.EditorUtility.OpenFilePanel("백업 파일 고르기", "", DiaryBackup.Extension.Substring(1));
            if (!string.IsNullOrEmpty(file)) File.Copy(file, path, true);
            done(string.IsNullOrEmpty(file) ? Answer.Cancelled : Answer.Done);
#else
            Ask("open", path, "", done);
#endif
        }

        /// <summary>path의 파일을 이용자가 고른 곳에 저장해요</summary>
        public static void SaveFile(string path, string name, Action<Answer> done)
        {
#if UNITY_EDITOR
            string file = UnityEditor.EditorUtility.SaveFilePanel("백업 파일 저장", "", name, DiaryBackup.Extension.Substring(1));
            if (!string.IsNullOrEmpty(file)) File.Copy(path, file, true);
            done(string.IsNullOrEmpty(file) ? Answer.Cancelled : Answer.Done);
#else
            Ask("save", path, name, done);
#endif
        }

        /// <summary>게임에서 찍어 앨범에 저장한 사진들 (새것부터). Read로 읽어요</summary>
        public static string[] MyPhotos(int most)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass java = new AndroidJavaClass(Java))
                    return (java.CallStatic<string>("mine", most) ?? "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[몽이네 정원] 앨범을 읽지 못했어요: " + e.Message);
                return new string[0];
            }
#else
            string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "Photos");
            if (!Directory.Exists(folder)) return new string[0];
            string[] all = Directory.GetFiles(folder, "MongiGarden_*.jpg");
            Array.Sort(all, (a, b) => string.CompareOrdinal(b, a));
            if (all.Length > most) Array.Resize(ref all, most);
            return all;
#endif
        }

        /// <summary>MyPhotos의 사진 하나를 긴 쪽이 side보다 작은 jpg로 읽어요. 읽지 못하면 null</summary>
        public static byte[] Read(string photo, int side)
        {
            string path = Temp("mg_read.jpg");
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using (AndroidJavaClass java = new AndroidJavaClass(Java))
                {
                    string problem = java.CallStatic<string>("read", photo, path, side);
                    if (!string.IsNullOrEmpty(problem)) { Debug.LogWarning("[몽이네 정원] 사진을 읽지 못했어요: " + problem); return null; }
                }
#else
                if (!Shrink(photo, path, side)) return null;
#endif
                return File.ReadAllBytes(path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[몽이네 정원] 사진을 읽지 못했어요: " + e.Message);
                return null;
            }
            finally { Forget(path); }
        }

        private static bool Shrink(string from, string to, int side)
        {
            byte[] jpg = File.Exists(from) ? Shrink(File.ReadAllBytes(from), side) : null;
            if (jpg == null) return false;
            File.WriteAllBytes(to, jpg);
            return true;
        }

        /// <summary>그림 파일을 긴 쪽이 side보다 크지 않은 jpg로 바꿔요</summary>
        public static byte[] Shrink(byte[] file, int side)
        {
            Texture2D big = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!big.LoadImage(file)) { Destroy(big); return null; }
            Texture2D small = Copy(big, side, false);
            byte[] jpg = small.EncodeToJPG(88);
            Destroy(big);
            Destroy(small);
            return jpg;
        }

        /// <summary>긴 쪽이 side보다 크지 않은 새 그림으로 옮겨요. done이면 더 읽지 않을 그림이라 메모리를 아껴요</summary>
        public static Texture2D Copy(Texture2D big, int side, bool done = true)
        {
            float k = Mathf.Min(1f, side / (float)Mathf.Max(big.width, big.height));
            int w = Mathf.Max(1, Mathf.RoundToInt(big.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(big.height * k));
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), before = RenderTexture.active;
            big.filterMode = FilterMode.Bilinear;
            Graphics.Blit(big, rt);
            RenderTexture.active = rt;
            Texture2D small = new Texture2D(w, h, TextureFormat.RGB24, false);
            small.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
            small.Apply(false, done);
            small.wrapMode = TextureWrapMode.Clamp;
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            return small;
        }

        private static void Ask(string what, string path, string name, Action<Answer> done)
        {
            Me.waiting = done;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass java = new AndroidJavaClass(Java)) java.CallStatic("ask", what, path, name, PhotoSide, Me.name, "OnAnswer");
                return;
            }
            catch (Exception e) { Debug.LogWarning("[몽이네 정원] 창을 열지 못했어요: " + e.Message); }
#endif
            Me.OnAnswer("bad");
        }

        // MgFiles.java가 불러요
        private void OnAnswer(string answer)
        {
            Action<Answer> done = waiting;
            waiting = null;
            if (answer != "ok" && answer != "no") Debug.LogWarning("[몽이네 정원] 파일 창: " + answer);
            if (done != null) done(answer == "ok" ? Answer.Done : answer == "no" ? Answer.Cancelled : Answer.Failed);
        }
    }
}
