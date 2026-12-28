package com.mindgarden2026.mg;

import android.app.Activity;
import android.app.KeyguardManager;
import android.content.DialogInterface;
import android.hardware.biometrics.BiometricManager;
import android.hardware.biometrics.BiometricPrompt;
import android.os.Build;
import android.os.CancellationSignal;

import com.unity3d.player.UnityPlayer;

// 휴대폰의 지문·얼굴과 화면 잠금으로 확인해요. Unity 쪽은 Assets/Scripts/Lock/PhoneLock.cs 예요.
// 지문이나 얼굴 정보는 안드로이드만 다뤄요. 여기서는 맞았는지만 들어요.
public final class MgLock {
    private MgLock() {}

    private static CancellationSignal asking;

    // 등록해 둔 지문이나 얼굴이 있는지 (안드로이드 10부터)
    @SuppressWarnings("deprecation")
    public static boolean hasBio() {
        Activity a = UnityPlayer.currentActivity;
        if (a == null || Build.VERSION.SDK_INT < 29) return false;
        BiometricManager m = a.getSystemService(BiometricManager.class);
        if (m == null) return false;
        int can = Build.VERSION.SDK_INT >= 30 ? m.canAuthenticate(BiometricManager.Authenticators.BIOMETRIC_WEAK) : m.canAuthenticate();
        return can == BiometricManager.BIOMETRIC_SUCCESS;
    }

    // 화면 잠금(비밀번호, 패턴)이 걸려 있는지 (안드로이드 10부터)
    public static boolean hasKey() {
        Activity a = UnityPlayer.currentActivity;
        if (a == null || Build.VERSION.SDK_INT < 29) return false;
        KeyguardManager k = a.getSystemService(KeyguardManager.class);
        return k != null && k.isDeviceSecure();
    }

    public static void ask(final boolean key, final String title, final String text, final String target, final String method) {
        final Activity a = UnityPlayer.currentActivity;
        if (a == null || Build.VERSION.SDK_INT < 29) return;
        a.runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try { show(a, key, title, text, target, method); }
                catch (RuntimeException e) { android.util.Log.w("MindGarden", "lock", e); tell(target, method, key, false); }
            }
        });
    }

    @SuppressWarnings("deprecation")
    private static void show(Activity a, final boolean key, String title, String text, final String target, final String method) {
        if (asking != null) asking.cancel();
        final CancellationSignal mine = new CancellationSignal();
        asking = mine;
        BiometricPrompt.Builder b = new BiometricPrompt.Builder(a).setTitle(title).setSubtitle(text);
        if (key) {
            if (Build.VERSION.SDK_INT >= 30) b.setAllowedAuthenticators(BiometricManager.Authenticators.DEVICE_CREDENTIAL);
            else b.setDeviceCredentialAllowed(true);
        } else {
            if (Build.VERSION.SDK_INT >= 30) b.setAllowedAuthenticators(BiometricManager.Authenticators.BIOMETRIC_WEAK);
            b.setConfirmationRequired(false);
            b.setNegativeButton("비밀번호로 열기", a.getMainExecutor(), new DialogInterface.OnClickListener() {
                @Override
                public void onClick(DialogInterface d, int which) { tell(target, method, key, false); }
            });
        }
        b.build().authenticate(mine, a.getMainExecutor(), new BiometricPrompt.AuthenticationCallback() {
            @Override
            public void onAuthenticationSucceeded(BiometricPrompt.AuthenticationResult r) { if (asking == mine) tell(target, method, key, true); }

            @Override
            public void onAuthenticationError(int code, CharSequence why) { if (asking == mine) tell(target, method, key, false); }
        });
    }

    private static void tell(String target, String method, boolean key, boolean ok) {
        UnityPlayer.UnitySendMessage(target, method, (key ? "key:" : "bio:") + (ok ? "ok" : "no"));
    }

    // 최근 앱 목록에 일기나 정원이 보이지 않게 (안드로이드 13부터)
    public static void hideRecents(final boolean hide) {
        final Activity a = UnityPlayer.currentActivity;
        if (a == null || Build.VERSION.SDK_INT < 33) return;
        a.runOnUiThread(new Runnable() {
            @Override
            public void run() { a.setRecentsScreenshotEnabled(!hide); }
        });
    }
}
