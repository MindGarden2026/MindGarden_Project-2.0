using System;
using UnityEngine;

namespace MindGarden
{
    public enum VaultResult
    {
        Ok,
        Lost,       // 금고 열쇠가 없어졌거나 상자가 맞지 않아요. 다시 해도 열리지 않아요
        Busy        // 지금은 열 수 없어요. 나중에는 열릴 수 있어요
    }

    // 작은 비밀(암호 키)을 넣어 잠그는 금고
    public interface IKeyVault
    {
        bool Available { get; }
        VaultResult Seal(byte[] secret, out byte[] box);
        VaultResult Open(byte[] box, out byte[] secret);
    }

    // 안드로이드 Keystore. 잠그는 열쇠는 휴대폰의 보안 영역에 있어서 앱도 꺼내 볼 수 없어요.
    // 파일을 다른 곳으로 복사해도 이 휴대폰이 아니면 열리지 않아요. 자바 쪽은 Assets/Plugins/Android/MgVault.java 예요.
    public class PhoneKeyVault : IKeyVault
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        public bool Available { get { return true; } }
        public VaultResult Seal(byte[] secret, out byte[] box) { return Call("seal", secret, out box); }
        public VaultResult Open(byte[] box, out byte[] secret) { return Call("open", box, out secret); }

        private static VaultResult Call(string method, byte[] data, out byte[] result)
        {
            result = null;
            try
            {
                using (AndroidJavaClass vault = new AndroidJavaClass("com.mindgarden2026.mg.MgVault"))
                {
                    string answer = vault.CallStatic<string>(method, Convert.ToBase64String(data)) ?? "";
                    if (answer.StartsWith("ok:"))
                    {
                        result = Convert.FromBase64String(answer.Substring(3));
                        return VaultResult.Ok;
                    }
                    Debug.LogWarning("[마음 기록] 금고 " + method + ": " + answer);
                    return answer.StartsWith("lost") ? VaultResult.Lost : VaultResult.Busy;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[마음 기록] 금고를 부르지 못했어요: " + e.Message);
                return VaultResult.Busy;
            }
        }
#else
        public bool Available { get { return false; } }     // 에디터에서는 예전처럼 키 파일을 써요
        public VaultResult Seal(byte[] secret, out byte[] box) { box = null; return VaultResult.Busy; }
        public VaultResult Open(byte[] box, out byte[] secret) { secret = null; return VaultResult.Busy; }
#endif
    }
}
