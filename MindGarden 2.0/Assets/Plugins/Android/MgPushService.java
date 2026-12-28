package com.mindgarden2026.mg;

import android.app.ActivityManager;

import com.google.firebase.messaging.FirebaseMessagingService;
import com.google.firebase.messaging.RemoteMessage;
import com.unity3d.player.UnityPlayer;

// 친구가 인사나 선물을 남겼다는 소식이 오면 안드로이드가 불러 줘요. (NoticeManifest.cs가 빌드할 때 등록해요)
//  - 누가, 무엇을 남겼는지는 소식에 들어 있지 않아요.
//  - 게임을 하는 중이면 알림 대신 우편함만 새로 봐요. 밤에 온 것은 아침 8시에 알려요.
public final class MgPushService extends FirebaseMessagingService {
    private static final String TITLE = "우편함에 새 소식이 있어요", TEXT = "친구가 다녀갔어요. 편할 때 열어 봐요.";

    @Override
    public void onMessageReceived(RemoteMessage message) {
        try {
            if (!"mail".equals(message.getData().get("kind")) || !MgPush.isOn(this)) return;
            if (playing()) { UnityPlayer.UnitySendMessage("GardenNotices", "OnPushMail", ""); return; }
            long morning = MgNotifyReceiver.morning();
            if (morning > 0L) { MgNotify.put(this, MgNotify.MAIL, morning, TITLE, TEXT); return; }
            if (!MgPush.tooSoon(this)) MgNotify.show(this, MgNotify.MAIL, TITLE, TEXT);
        } catch (RuntimeException e) {
            android.util.Log.w("MindGarden", "push", e);
        }
    }

    private static boolean playing() {
        if (UnityPlayer.currentActivity == null) return false;
        ActivityManager.RunningAppProcessInfo me = new ActivityManager.RunningAppProcessInfo();
        ActivityManager.getMyMemoryState(me);
        return me.importance == ActivityManager.RunningAppProcessInfo.IMPORTANCE_FOREGROUND;
    }
}
