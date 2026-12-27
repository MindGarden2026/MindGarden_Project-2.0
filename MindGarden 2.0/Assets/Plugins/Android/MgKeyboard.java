package com.mindgarden2026.mg;

import android.app.Activity;
import android.graphics.Rect;
import android.os.Build;
import android.view.View;
import android.view.WindowInsets;

import com.unity3d.player.UnityPlayer;

// 휴대폰 자판이 화면 아래를 얼마나 가리는지 재요. Unity 쪽은 Assets/Scripts/UI/KeyboardArea.cs 예요.
public final class MgKeyboard {
    private MgKeyboard() {}

    private static volatile float last;
    private static volatile boolean asking;

    // 마지막으로 잰 값(화면 높이의 0~1)을 바로 돌려주고, 다음 값은 화면 스레드에서 재 둬요
    public static float share() {
        final Activity activity = UnityPlayer.currentActivity;
        if (activity == null) return 0f;
        if (!asking) {
            asking = true;
            activity.runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    try { last = measure(activity.getWindow().getDecorView()); }
                    catch (RuntimeException e) { last = 0f; }
                    finally { asking = false; }
                }
            });
        }
        return last;
    }

    private static float measure(View root) {
        int height = root.getHeight();
        if (height <= 0) return 0f;
        if (Build.VERSION.SDK_INT >= 30) {
            int ime = Api30.bottom(root);
            if (ime > 0) return (float) ime / height;
        }
        Rect seen = new Rect();
        root.getWindowVisibleDisplayFrame(seen);
        float hidden = (float) (height - seen.bottom) / height;
        return hidden > 0.15f ? hidden : 0f;        // 아래 홈 바만큼 작은 값은 자판이 아니에요
    }

    private static final class Api30 {
        static int bottom(View root) {
            WindowInsets insets = root.getRootWindowInsets();
            return insets == null ? 0 : insets.getInsets(WindowInsets.Type.ime()).bottom;
        }
    }
}
