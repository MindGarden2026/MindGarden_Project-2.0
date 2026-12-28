using System;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using UnityEngine;

namespace MindGarden
{
    public enum LinkAnswer { Linked, UsedElsewhere, Cancelled, NoAccount, NotReady, Offline, Failed }

    // 구글 계정 연결
    //  - 처음에는 이름 없는 번호(익명)로 쓰다가, 원할 때 그 번호에 구글 계정을 붙여요. 번호가 그대로라 친구도 그대로예요.
    //  - 이미 다른 번호에 붙은 구글 계정이면 UsedElsewhere. 그 번호로 옮겨 갈지는 화면에서 물어본 뒤 SwitchAsync를 불러요.
    //  - 구글에서 받는 것은 로그인 확인표예요. 그 안의 메일 주소, 이름, 프로필 사진 주소는 Firebase 계정에 함께 저장되고, 게임은 메일 주소만 보여 줘요.
    //  - 에디터에는 구글 계정 창이 없어서, 익명 번호를 연결된 것으로 치고 정원 저장만 시험해요.
    public static class AccountService
    {
        private const string Google = "google.com", EditorKey = "account_editor";
        private const int TimeoutMs = 20000;
        private static string pendingToken;

        /// <summary>마지막으로 실패한 까닭의 번호. 문의받을 때 알아보려고 안내 창에 작게 적어요 (개인 정보는 없어요)</summary>
        public static string Trouble { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { pendingToken = null; Trouble = ""; }

        private static FirebaseUser User { get { return ServerSession.IsReady ? FirebaseAuth.DefaultInstance.CurrentUser : null; } }

        /// <summary>구글 계정이 붙어 있는지. 로그인이 끝난 뒤에만 정확해요</summary>
        public static bool Linked
        {
            get
            {
                FirebaseUser user = User;
                if (user == null) return false;
#if UNITY_EDITOR
                if (PlayerPrefs.GetInt(EditorKey, 0) == 1) return true;
#endif
                foreach (IUserInfo p in user.ProviderData) if (p.ProviderId == Google) return true;
                return false;
            }
        }

        public static string Email
        {
            get
            {
                FirebaseUser user = User;
                if (user == null) return "";
                foreach (IUserInfo p in user.ProviderData) if (p.ProviderId == Google && !string.IsNullOrEmpty(p.Email)) return p.Email;
                return Application.isEditor ? "에디터 시험용 계정" : "";
            }
        }

        public static async Task<LinkAnswer> LinkAsync()
        {
            pendingToken = null;
            Trouble = "";
            if (await ServerSession.SignInAsync() == null) return LinkAnswer.Offline;
            if (Linked) return LinkAnswer.Linked;
#if UNITY_EDITOR
            PlayerPrefs.SetInt(EditorKey, 1);
            PlayerPrefs.Save();
            return LinkAnswer.Linked;
#else
            GoogleSignIn.Result google = await GoogleSignIn.AskAsync();
            if (google.answer != GoogleAnswer.Token)
            {
                if (google.answer == GoogleAnswer.Failed) Trouble = "G" + google.token;
                return Convert(google.answer);
            }
            try
            {
                await Answer(User.LinkWithCredentialAsync(GoogleAuthProvider.GetCredential(google.token, null)));
                return LinkAnswer.Linked;
            }
            catch (Exception e)
            {
                AuthError code = CodeOf(e);
                if (code == AuthError.CredentialAlreadyInUse || code == AuthError.EmailAlreadyInUse || code == AuthError.AccountExistsWithDifferentCredentials)
                {
                    pendingToken = google.token;
                    return LinkAnswer.UsedElsewhere;
                }
                Debug.LogWarning("[계정] 연결하지 못했어요: " + code + " " + e.Message);
                Trouble = e is TimeoutException ? "T" : "F" + (int)code;
                return code == AuthError.NetworkRequestFailed || e is TimeoutException ? LinkAnswer.Offline : LinkAnswer.Failed;
            }
#endif
        }

        // 연결할 때의 오류(FirebaseAccountLinkException)는 FirebaseException이 아니라서 따로 봐야 해요.
        // 이미 쓰던 구글 계정으로 다시 연결할 때 이 오류가 와요.
        private static AuthError CodeOf(Exception e)
        {
            FirebaseAccountLinkException link = e as FirebaseAccountLinkException;
            if (link != null) return (AuthError)link.ErrorCode;
            FirebaseException other = e as FirebaseException;
            return other != null ? (AuthError)other.ErrorCode : AuthError.Failure;
        }

        /// <summary>이미 쓰던 구글 계정의 번호로 옮겨 가요. 이 휴대폰에서 쓰던 번호와 친구 정보는 지워요.</summary>
        public static async Task<bool> SwitchAsync()
        {
            string token = pendingToken;
            pendingToken = null;
            if (token == null) return false;
            try
            {
                if (!await FriendServer.Instance.EraseAsync()) return false;
                await Answer(FirebaseAuth.DefaultInstance.SignInWithCredentialAsync(GoogleAuthProvider.GetCredential(token, null)));
                return Linked;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[계정] 옮겨 가지 못했어요: " + e.Message);
                return false;
            }
        }

        /// <summary>구글 계정만 떼어요. 번호는 그대로라 친구는 남아 있어요</summary>
        public static async Task<bool> UnlinkAsync()
        {
            try
            {
#if UNITY_EDITOR
                PlayerPrefs.DeleteKey(EditorKey);
                await Task.Yield();
#else
                await Answer(User.UnlinkAsync(Google));
#endif
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[계정] 연결을 끊지 못했어요: " + e.Message);
                return false;
            }
        }

        /// <summary>계정과 서버에 있는 것을 모두 지워요. 지우기 전에 본인인지 구글로 한 번 더 확인해요.</summary>
        public static async Task<LinkAnswer> DeleteAsync()
        {
            Trouble = "";
            if (await ServerSession.SignInAsync() == null) return LinkAnswer.Offline;
#if UNITY_EDITOR
            PlayerPrefs.DeleteKey(EditorKey);
#else
            if (Linked)
            {
                GoogleSignIn.Result google = await GoogleSignIn.AskAsync();
                if (google.answer != GoogleAnswer.Token) return Convert(google.answer);
                try { await Answer(User.ReauthenticateAsync(GoogleAuthProvider.GetCredential(google.token, null))); }
                catch (Exception e)
                {
                    Debug.LogWarning("[계정] 본인 확인이 되지 않았어요: " + e.Message);
                    return LinkAnswer.UsedElsewhere;        // 연결한 계정과 다른 계정을 골랐어요
                }
            }
#endif
            return await FriendServer.Instance.EraseAsync() ? LinkAnswer.Linked : LinkAnswer.Failed;
        }

        private static LinkAnswer Convert(GoogleAnswer a)
        {
            if (a == GoogleAnswer.Cancelled) return LinkAnswer.Cancelled;
            if (a == GoogleAnswer.NoAccount) return LinkAnswer.NoAccount;
            return a == GoogleAnswer.NotReady ? LinkAnswer.NotReady : LinkAnswer.Failed;
        }

        private static async Task Answer(Task task)
        {
            if (await Task.WhenAny(task, Task.Delay(TimeoutMs)) != task) throw new TimeoutException("서버의 답이 없어요");
            await task;
        }
    }
}
