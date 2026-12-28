using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MindGarden
{
    // 찍은 사진을 휴대폰 앨범에 저장하고 다른 앱으로 보내요. 서버에는 올리지 않아요.
    //  - 안드로이드 쪽은 Assets/Plugins/Android/MgPhoto.java 예요. 앨범의 "몽이네 정원" 폴더에 들어가요.
    //  - 안드로이드 9까지는 처음 저장할 때 권한을 물어봐요. 10부터는 묻지 않아요.
    //  - Unity 편집기에서는 프로젝트의 Logs/Photos 폴더에 저장해요.
    public static class PhotoStore
    {
        public enum Result { Done, NoPermission, Failed }

        public static string NewName() { return "MongiGarden_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".jpg"; }

        /// <summary>앨범에 저장해요 (코루틴). 끝나면 done을 불러요</summary>
        public static IEnumerator Save(byte[] jpg, string name, Action<Result> done)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (NeedsPermission())
            {
                // 답은 다른 스레드에서 올 수 있어서, 표시만 해 두고 여기서 이어 가요
                int answer = 0;
                UnityEngine.Android.PermissionCallbacks ask = new UnityEngine.Android.PermissionCallbacks();
                ask.PermissionGranted += p => answer = 1;
                ask.PermissionDenied += p => answer = 2;
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.ExternalStorageWrite, ask);
                float back = 0f;
                while (answer == 0 && back < 3f)        // 답 없이 게임으로 돌아온 지 3초가 지나면 그만 기다려요
                {
                    yield return null;
                    back = Application.isFocused ? back + Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
                }
                if (NeedsPermission()) { done(Result.NoPermission); yield break; }
            }
            done(ToAlbum(jpg, name));
#else
            Result result = Result.Done;
            try
            {
                string folder = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Logs", "Photos");
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name), jpg);
                Debug.Log("[몽이네 정원] 사진을 저장했어요: Logs/Photos/" + name);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[몽이네 정원] 사진을 저장하지 못했어요: " + e.Message);
                result = Result.Failed;
            }
            done(result);
            yield break;
#endif
        }

        /// <summary>다른 앱으로 보내기 창을 열어요. 열지 못하면 false</summary>
        public static bool Share(byte[] jpg, string name)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            string file = null;
            try
            {
                file = Temp(jpg, name);
                using (AndroidJavaClass java = new AndroidJavaClass("com.mindgarden2026.mg.MgPhoto"))
                {
                    string problem = java.CallStatic<string>("share", file, name, "사진 보내기");
                    if (string.IsNullOrEmpty(problem)) return true;
                    Debug.LogWarning("[몽이네 정원] 사진을 보내지 못했어요: " + problem);
                }
            }
            catch (Exception e) { Debug.LogWarning("[몽이네 정원] 사진을 보내지 못했어요: " + e.Message); }
            finally { Forget(file); }
            return false;
#else
            Debug.Log("[몽이네 정원] 보내기는 휴대폰에서만 열려요.");
            return false;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool NeedsPermission()
        {
            try
            {
                using (AndroidJavaClass java = new AndroidJavaClass("com.mindgarden2026.mg.MgPhoto")) return java.CallStatic<bool>("needsPermission");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[몽이네 정원] 사진 권한을 확인하지 못했어요: " + e.Message);
                return false;
            }
        }

        private static Result ToAlbum(byte[] jpg, string name)
        {
            string file = null;
            try
            {
                file = Temp(jpg, name);
                using (AndroidJavaClass java = new AndroidJavaClass("com.mindgarden2026.mg.MgPhoto"))
                {
                    string problem = java.CallStatic<string>("save", file, name);
                    if (string.IsNullOrEmpty(problem)) return Result.Done;
                    Debug.LogWarning("[몽이네 정원] 사진을 저장하지 못했어요: " + problem);
                }
            }
            catch (Exception e) { Debug.LogWarning("[몽이네 정원] 사진을 저장하지 못했어요: " + e.Message); }
            finally { Forget(file); }
            return Result.Failed;
        }

        private static string Temp(byte[] jpg, string name)
        {
            string file = Path.Combine(Application.temporaryCachePath, name);
            File.WriteAllBytes(file, jpg);
            return file;
        }

        private static void Forget(string file)
        {
            try { if (file != null && File.Exists(file)) File.Delete(file); }
            catch (IOException) { }
        }
#endif
    }
}
