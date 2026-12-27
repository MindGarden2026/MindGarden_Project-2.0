package com.mindgarden2026.mg;

import android.app.Activity;
import android.os.Build;
import android.window.OnBackInvokedCallback;

import com.unity3d.player.UnityPlayer;

// 휴대폰의 뒤로 가기를 Unity에 알려 줘요. Unity 쪽은 Assets/Scripts/UI/BackKey.cs 예요.
public final class MgBack {
    private MgBack() {}

    private static boolean listening;

    // 안드로이드 13부터의 방식. 그 전 휴대폰은 Unity가 Esc로 알려 줘요
    public static void listen(final String target, final String method) {
        final Activity activity = UnityPlayer.currentActivity;
        if (Build.VERSION.SDK_INT < 33 || activity == null || listening) return;
        listening = true;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() { Api33.register(activity, target, method); }
        });
    }

    // 게임을 끄지 않고 홈 화면으로 보내요
    public static void leave() {
        final Activity activity = UnityPlayer.currentActivity;
        if (activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override
            public void run() { activity.moveTaskToBack(true); }
        });
    }

    private static final class Api33 {
        static void register(Activity activity, final String target, final String method) {
            // 1: 기본(0)보다 먼저 받아요. 자판이나 구글 계정 창처럼 위에 뜬 것은 그 창이 먼저 닫혀요
            activity.getOnBackInvokedDispatcher().registerOnBackInvokedCallback(1, new OnBackInvokedCallback() {
                @Override
                public void onBackInvoked() { UnityPlayer.UnitySendMessage(target, method, ""); }
            });
        }
    }
}
