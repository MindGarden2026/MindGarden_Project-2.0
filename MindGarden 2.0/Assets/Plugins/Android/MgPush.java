package com.mindgarden2026.mg;

import android.app.Activity;
import android.content.Context;
import android.content.SharedPreferences;

import com.google.android.gms.tasks.OnCompleteListener;
import com.google.android.gms.tasks.Task;
import com.google.firebase.FirebaseApp;
import com.google.firebase.messaging.FirebaseMessaging;
import com.unity3d.player.UnityPlayer;

// 친구 소식을 받을 이 휴대폰의 알림 주소를 받고 지워요. Unity 쪽은 Assets/Scripts/Notice/PushMail.cs 예요.
// 새 방식(FID)은 아직 알림이 가지 않는다는 보고가 있어서 예전 방식(토큰)을 써요. 나중에 바꿀 때는 server/push/worker.js도 같이 바꿔 주세요.
@SuppressWarnings("deprecation")
public final class MgPush {
    private MgPush() {}

    private static final String STORE = "mg_push", ON = "on", LAST = "last";

    static SharedPreferences store(Context c) { return c.getSharedPreferences(STORE, Context.MODE_PRIVATE); }

    // 받을지 (꺼 두었거나 쉬어 가기 중이면 와도 띄우지 않아요)
    public static void setOn(boolean on) {
        Activity a = UnityPlayer.currentActivity;
        if (a != null) store(a).edit().putBoolean(ON, on).apply();
    }

    // 주소를 받아서 Unity에 알려 줘요. fresh면 예전 주소를 버리고 새로 받아요. 못 받으면 빈 글자
    public static void fetch(boolean fresh, final String target, final String method) {
        final Activity a = UnityPlayer.currentActivity;
        if (a == null) return;
        if (!fresh) { get(a, target, method); return; }
        messaging(a).deleteToken().addOnCompleteListener(new OnCompleteListener<Void>() {
            @Override
            public void onComplete(Task<Void> t) { get(a, target, method); }
        });
    }

    private static void get(Context c, final String target, final String method) {
        messaging(c).getToken().addOnCompleteListener(new OnCompleteListener<String>() {
            @Override
            public void onComplete(Task<String> t) {
                String token = t.isSuccessful() ? t.getResult() : null;
                if (token == null) android.util.Log.w("MindGarden", "push token", t.getException());
                UnityPlayer.UnitySendMessage(target, method, token == null ? "" : token);
            }
        });
    }

    public static void forget() {
        Activity a = UnityPlayer.currentActivity;
        if (a != null) messaging(a).deleteToken();
    }

    private static FirebaseMessaging messaging(Context c) {
        if (FirebaseApp.getApps(c).isEmpty()) FirebaseApp.initializeApp(c);
        return FirebaseMessaging.getInstance();
    }

    // 게임에 들어왔어요. 다음 소식은 바로 알려 줘도 돼요
    static void opened(Context c) { store(c).edit().remove(LAST).apply(); }

    static boolean isOn(Context c) { return store(c).getBoolean(ON, false); }

    // 게임에 들어오지 않은 동안에는 한 시간에 한 번만 알려요
    static boolean tooSoon(Context c) {
        long now = System.currentTimeMillis(), last = store(c).getLong(LAST, 0L);
        if (now >= last && now - last < 60L * 60L * 1000L) return true;
        store(c).edit().putLong(LAST, now).apply();
        return false;
    }
}
